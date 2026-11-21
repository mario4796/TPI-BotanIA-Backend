using System.Globalization;
using BotanIA.Application.Climate;
using BotanIA.Application.Guidance.DTOs;
using BotanIA.Application.Guidance.Interfaces;
using BotanIA.Application.Interfaces;
using BotanIA.Application.Locations;
using BotanIA.Application.Notifications.DTOs;
using BotanIA.Application.Notifications.Interfaces;
using BotanIA.Domain.Constants;
using BotanIA.Domain.Entities;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BotanIA.Application.Guidance.Services;

public sealed class OutbreakEvaluationService : IOutbreakEvaluationService
{
    private readonly IOutbreakRepository _outbreakRepository;
    private readonly ILocationRepository _locationRepository;
    private readonly INotificationRepository _notificationRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly INotificationDispatcher? _dispatcher;
    private readonly IWeatherService? _weatherService;
    private readonly OutbreakOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<OutbreakEvaluationService>? _logger;

    public OutbreakEvaluationService(
        IOutbreakRepository outbreakRepository,
        ILocationRepository locationRepository,
        INotificationRepository notificationRepository,
        IUnitOfWork unitOfWork,
        INotificationDispatcher? dispatcher = null,
        IWeatherService? weatherService = null,
        IOptions<OutbreakOptions>? options = null,
        TimeProvider? timeProvider = null,
        ILogger<OutbreakEvaluationService>? logger = null)
    {
        _outbreakRepository = outbreakRepository;
        _locationRepository = locationRepository;
        _notificationRepository = notificationRepository;
        _unitOfWork = unitOfWork;
        _dispatcher = dispatcher;
        _weatherService = weatherService;
        _options = options?.Value ?? new OutbreakOptions();
        _timeProvider = timeProvider ?? TimeProvider.System;
        _logger = logger;
    }

    public async Task<InfectionOutbreak?> EvaluateAfterDiagnosisAsync(
        Plant plant,
        Species? species,
        HealthAssessment assessment,
        CancellationToken cancellationToken = default)
    {
        if (!PlantConditionCatalog.TryGet(assessment.ConditionCode, out var condition)
            || !condition.IsOutbreakEligible)
        {
            return null;
        }

        var minConfidence = Math.Clamp(_options.MinConfidence, 0m, 1m);
        if (!assessment.Confidence.HasValue || assessment.Confidence.Value < minConfidence)
        {
            return null;
        }

        if (plant.LocationId == Guid.Empty)
        {
            return null;
        }

        var location = await _locationRepository.GetByIdAndOwnerAsync(
            plant.LocationId,
            plant.OwnerUserId,
            cancellationToken);
        if (location is null
            || string.IsNullOrWhiteSpace(location.LocalityGeorefId)
            || string.IsNullOrWhiteSpace(location.City))
        {
            return null;
        }

        var now = _timeProvider.GetUtcNow();
        var windowDays = Math.Max(1, _options.WindowDays);
        var minDistinctUsers = Math.Max(1, _options.MinDistinctUsers);
        var expirationDays = Math.Max(1, _options.ExpirationDays);
        var windowStart = now.AddDays(-windowDays);

        var recentCases = await _outbreakRepository.ListRecentCasesByLocalityAndConditionAsync(
            location.LocalityGeorefId,
            condition.Code,
            windowStart,
            minConfidence,
            cancellationToken);

        var distinctUsersCount = recentCases
            .Select(c => c.OwnerUserId)
            .Distinct()
            .Count();

        if (distinctUsersCount < minDistinctUsers)
        {
            return null;
        }

        var casesCount = recentCases.Count;
        var lastCaseAt = recentCases.Max(c => c.AssessedAt);
        var primarySpeciesName = ResolvePrimarySpeciesName(recentCases, species);
        var caseScientificNames = recentCases
            .Select(c => NormalizeName(c.SpeciesScientificName))
            .Where(name => name is not null)
            .Select(name => name!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var caseCommonNames = recentCases
            .Select(c => NormalizeName(c.SpeciesCommonName))
            .Where(name => name is not null)
            .Select(name => name!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var weatherContext = await TryBuildWeatherContextAsync(location.Id, cancellationToken);

        var outbreak = await _outbreakRepository.GetActiveByLocalityAndConditionAsync(
            location.LocalityGeorefId,
            condition.Code,
            cancellationToken);

        if (outbreak is not null && outbreak.ExpiresAt <= now)
        {
            outbreak.Status = "expired";
            outbreak.UpdatedAt = now;
            outbreak = null;
        }

        var expiresAt = lastCaseAt > now
            ? lastCaseAt.AddDays(expirationDays)
            : now.AddDays(expirationDays);

        if (outbreak is null)
        {
            outbreak = new InfectionOutbreak
            {
                Id = Guid.NewGuid(),
                LocalityGeorefId = location.LocalityGeorefId,
                ProvinceGeorefId = location.ProvinceGeorefId,
                LocalityName = location.City,
                ProvinceName = location.Province,
                ConditionCode = condition.Code,
                AffectedUsersCount = distinctUsersCount,
                CasesCount = casesCount,
                PrimarySpeciesName = primarySpeciesName,
                WeatherContext = weatherContext,
                Status = "active",
                WindowStart = windowStart,
                DetectedAt = now,
                LastCaseAt = lastCaseAt,
                ExpiresAt = expiresAt,
                CreatedAt = now,
                UpdatedAt = now
            };
            await _outbreakRepository.AddOutbreakAsync(outbreak, cancellationToken);
        }
        else
        {
            outbreak.AffectedUsersCount = Math.Max(outbreak.AffectedUsersCount, distinctUsersCount);
            outbreak.CasesCount = Math.Max(outbreak.CasesCount, casesCount);
            if (!string.IsNullOrWhiteSpace(primarySpeciesName))
            {
                outbreak.PrimarySpeciesName = primarySpeciesName;
            }

            if (!string.IsNullOrWhiteSpace(weatherContext))
            {
                outbreak.WeatherContext = weatherContext;
            }

            outbreak.LastCaseAt = lastCaseAt > outbreak.LastCaseAt ? lastCaseAt : outbreak.LastCaseAt;
            outbreak.ExpiresAt = expiresAt > outbreak.ExpiresAt ? expiresAt : outbreak.ExpiresAt;
            outbreak.UpdatedAt = now;
        }

        var alreadyNotifiedUsers = await _outbreakRepository.ListNotifiedUserIdsForOutbreakAsync(
            outbreak.Id,
            cancellationToken);

        var plantCandidates = await _outbreakRepository.ListActivePlantCandidatesByLocalityAsync(
            location.LocalityGeorefId,
            cancellationToken);

        var dispatchItems = new List<NotificationDispatchItem>();

        foreach (var userGroup in plantCandidates.GroupBy(p => p.UserId))
        {
            var recipientUserId = userGroup.Key;
            if (alreadyNotifiedUsers.Contains(recipientUserId))
            {
                continue;
            }

            var isTriggeringUser = recipientUserId == plant.OwnerUserId;
            var susceptiblePlants = userGroup
                .Select(candidate => new
                {
                    Candidate = candidate,
                    ExactSpeciesMatch = IsExactSpeciesMatch(candidate, caseScientificNames, caseCommonNames),
                    IsTriggeringPlant = isTriggeringUser && candidate.PlantId == plant.Id
                })
                .Where(item => item.IsTriggeringPlant
                    || PlantConditionCatalog.AffectsPlant(
                        condition,
                        item.Candidate.SpeciesCategory,
                        item.Candidate.Environment,
                        item.ExactSpeciesMatch))
                .OrderByDescending(item => item.IsTriggeringPlant)
                .ThenByDescending(item => item.ExactSpeciesMatch)
                .ThenBy(item => EnvironmentPriority(item.Candidate.Environment))
                .ThenBy(item => item.Candidate.PlantName, StringComparer.OrdinalIgnoreCase)
                .ToArray();

            if (susceptiblePlants.Length == 0)
            {
                continue;
            }

            var primaryTarget = susceptiblePlants[0];
            var otherPlantsCount = susceptiblePlants.Length - 1;
            var (title, body) = BuildNotificationCopy(
                condition,
                location.City,
                outbreak.AffectedUsersCount,
                outbreak.PrimarySpeciesName,
                outbreak.WeatherContext,
                primaryTarget.Candidate.PlantName,
                otherPlantsCount,
                isTriggeringUser,
                primaryTarget.ExactSpeciesMatch);

            var notification = new Notification
            {
                Id = Guid.NewGuid(),
                UserId = recipientUserId,
                Title = title,
                Body = body,
                Kind = "plant",
                TargetId = primaryTarget.Candidate.PlantId,
                Icon = "warning",
                ActionLabel = "Revisar planta",
                SourceType = "outbreak",
                SourceId = outbreak.Id,
                Priority = "normal",
                CreatedAt = now
            };

            await _notificationRepository.AddAsync(notification, cancellationToken);
            dispatchItems.Add(new NotificationDispatchItem(notification));
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        if (_dispatcher is not null && dispatchItems.Count > 0)
        {
            try
            {
                await _dispatcher.DispatchBatchAsync(dispatchItems, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger?.LogWarning(
                    ex,
                    "El foco {OutbreakId} se guardó correctamente pero falló el despacho inmediato por Push/Telegram.",
                    outbreak.Id);
            }
        }

        return outbreak;
    }

    private async Task<string?> TryBuildWeatherContextAsync(
        Guid locationId,
        CancellationToken cancellationToken)
    {
        if (_weatherService is null || locationId == Guid.Empty)
        {
            return null;
        }

        try
        {
            var weather = await _weatherService.GetByLocationIdAsync(locationId, cancellationToken);
            if (weather?.Current is null)
            {
                return null;
            }

            var temp = Math.Round(weather.Current.TemperatureCelsius, 0)
                .ToString("0", CultureInfo.InvariantCulture);
            var humidity = weather.Current.HumidityPercent;
            var description = weather.Current.Description?.Trim();

            var parts = new List<string> { $"{temp} °C", $"{humidity} % humedad" };
            if (!string.IsNullOrWhiteSpace(description))
            {
                parts.Add(description);
            }

            if (weather.Current.RainLastHourMm > 0)
            {
                parts.Add("lluvia reciente");
            }

            var summary = string.Join(", ", parts);
            return summary.Length <= 240 ? summary : summary[..240].TrimEnd();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger?.LogDebug(ex, "No se pudo obtener contexto climático para el foco de la ubicación {LocationId}.", locationId);
            return null;
        }
    }

    private static (string Title, string Body) BuildNotificationCopy(
        PlantConditionDefinition condition,
        string localityName,
        int affectedUsersCount,
        string? primarySpeciesName,
        string? weatherContext,
        string targetPlantName,
        int otherPlantsCount,
        bool isTriggeringUser,
        bool exactSpeciesMatch)
    {
        var firstTip = condition.PreventiveTips.FirstOrDefault()
            ?? "Revisá el envés de las hojas y ventilá bien el sector.";
        var weatherClause = string.IsNullOrWhiteSpace(weatherContext)
            ? string.Empty
            : $" Clima actual: {weatherContext}.";
        var otherPlantsInline = otherPlantsCount switch
        {
            <= 0 => string.Empty,
            1 => " y 1 planta compatible más",
            _ => $" y {otherPlantsCount} plantas compatibles más"
        };

        if (isTriggeringUser)
        {
            var title = $"Posible foco de {condition.DisplayName} en {localityName}";
            var body =
                $"El diagnóstico de tu {targetPlantName} coincide con otros casos anónimos recientes en {localityName} ({affectedUsersCount} jardines)."
                + (otherPlantsCount > 0 ? $" También conviene revisar {otherPlantsCount} {(otherPlantsCount == 1 ? "planta compatible más" : "plantas compatibles más")}." : string.Empty)
                + weatherClause
                + $" Recaudo sugerido: {firstTip}";
            return (title, body);
        }

        if (exactSpeciesMatch)
        {
            var speciesClause = string.IsNullOrWhiteSpace(primarySpeciesName)
                ? string.Empty
                : $" (incluyendo {primarySpeciesName})";
            var title = $"Alerta preventiva de {condition.DisplayName} en {localityName}";
            var body =
                $"Se registraron casos anónimos recientes de {condition.DisplayName} en {localityName}{speciesClause}."
                + $" Conviene revisar tu {targetPlantName}{otherPlantsInline}."
                + weatherClause
                + $" Recaudo sugerido: {firstTip}";
            return (title, body);
        }

        var genericTitle = $"Aviso preventivo de {condition.DisplayName} en {localityName}";
        var genericBody =
            $"Se detectaron casos anónimos recientes de {condition.DisplayName} en jardines de {localityName}."
            + $" Te conviene revisar tu {targetPlantName}{otherPlantsInline}."
            + weatherClause
            + $" Recaudo sugerido: {firstTip}";
        return (genericTitle, genericBody);
    }

    private static bool IsExactSpeciesMatch(
        OutbreakRecipientPlantCandidate candidate,
        HashSet<string> caseScientificNames,
        HashSet<string> caseCommonNames)
    {
        var sci = NormalizeName(candidate.SpeciesScientificName);
        if (sci is not null && caseScientificNames.Contains(sci))
        {
            return true;
        }

        var common = NormalizeName(candidate.SpeciesCommonName);
        return common is not null && caseCommonNames.Contains(common);
    }

    private static string? ResolvePrimarySpeciesName(
        IReadOnlyList<OutbreakCaseSample> recentCases,
        Species? triggeringSpecies)
    {
        var mostFrequent = recentCases
            .Select(c => c.SpeciesCommonName?.Trim())
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .GroupBy(name => name!, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(g => g.Count())
            .ThenBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .FirstOrDefault();

        return !string.IsNullOrWhiteSpace(mostFrequent)
            ? mostFrequent
            : triggeringSpecies?.CommonName?.Trim();
    }

    private static int EnvironmentPriority(string? environment) =>
        environment?.Trim().ToLowerInvariant() switch
        {
            "outdoor" => 0,
            "covered" => 1,
            "indoor" => 2,
            _ => 3
        };

    private static string? NormalizeName(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim().ToLowerInvariant();
}
