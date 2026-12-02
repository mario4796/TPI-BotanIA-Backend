using BotanIA.Api.Controllers;
using BotanIA.Api.Hubs;
using BotanIA.Api.Hosting;
using BotanIA.Application.Admin;
using BotanIA.Application.Admin.Interfaces;
using BotanIA.Application.ApiUsage;
using BotanIA.Application.Auth;
using BotanIA.Application.Climate;
using BotanIA.Application.Devices;
using BotanIA.Application.Email;
using BotanIA.Application.Guidance;
using BotanIA.Application.Guidance.Interfaces;
using BotanIA.Application.Guidance.Services;
using BotanIA.Application.Locations;
using BotanIA.Application.Notifications;
using BotanIA.Application.Notifications.Interfaces;
using BotanIA.Application.Nurseries;
using BotanIA.Application.Plans;
using BotanIA.Application.Plans.Interfaces;
using BotanIA.Application.Plants;
using BotanIA.Application.Plants.Services;
using BotanIA.Application.Telegram;
using BotanIA.Application.TravelMode;
using BotanIA.Application.TravelMode.Interfaces;
using BotanIA.Application.Users;
using BotanIA.Infrastructure;
using BotanIA.Infrastructure.Climate;
using BotanIA.Infrastructure.Devices;
using BotanIA.Infrastructure.Notifications;
using BotanIA.Infrastructure.Nurseries;
using BotanIA.Infrastructure.PlantAnalysis;
using BotanIA.Infrastructure.Store;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.SignalR;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using Serilog;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;

// Keep startup logging local so concurrent test hosts do not share a global logger.
using var startupLogger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    builder.Services.AddSerilog((services, logger) => logger
        .ReadFrom.Configuration(builder.Configuration)
        .ReadFrom.Services(services), preserveStaticLogger: true);

    var connectionString = builder.Configuration.GetConnectionString("BotanIA")
        ?? throw new InvalidOperationException("Missing BotanIA ConnectionString.");

    var openWeatherOptions = builder.Configuration
        .GetSection(OpenWeatherOptions.SectionName)
        .Get<OpenWeatherOptions>() ?? new OpenWeatherOptions();

    builder.Services.AddControllers();
    builder.Services.AddHealthChecks();
    builder.Services.AddRouting(options => options.ConstraintMap["spa"] = typeof(SpaRouteConstraint));
    builder.Services.AddSignalR();
    builder.Services.AddSingleton<IUserIdProvider, DeviceUserIdProvider>();
    builder.Services.AddSingleton<IDeviceEventPublisher, DeviceEventPublisher>();
    builder.Services.AddOptions<MqttOptions>().Bind(builder.Configuration.GetSection(MqttOptions.SectionName))
        .Validate(o => o.OfflineAfterSeconds is >= 30 and <= 3600, "Mqtt:OfflineAfterSeconds debe estar entre 30 y 3600.")
        .Validate(o => o.HistoryIntervalSeconds is >= 1 and <= 86400, "Mqtt:HistoryIntervalSeconds debe estar entre 1 y 86400.")
        .Validate(o => !o.Enabled || (!string.IsNullOrWhiteSpace(o.Host) && o.Port is >= 1 and <= 65535
            && !string.IsNullOrWhiteSpace(o.Username) && !string.IsNullOrWhiteSpace(o.Password)
            && !string.IsNullOrWhiteSpace(o.ClientId) && System.Text.RegularExpressions.Regex.IsMatch(o.TopicPrefix, "^[A-Za-z0-9_-]{1,32}$")),
            "Configuracion MQTT incompleta o invalida.").ValidateOnStart();
    builder.Services.AddRateLimiter(options =>
    {
        options.RejectionStatusCode = 429;
        options.AddPolicy("device-registration", context => RateLimitPartition.GetFixedWindowLimiter(
            context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? context.Connection.RemoteIpAddress?.ToString() ?? "anonymous",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
        options.AddPolicy("login", context => RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "anonymous",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
        options.AddPolicy("email-test", context => RateLimitPartition.GetFixedWindowLimiter(
            context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? context.Connection.RemoteIpAddress?.ToString() ?? "anonymous",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = 3, Window = TimeSpan.FromMinutes(5), QueueLimit = 0 }));
        options.AddPolicy("recover-password", context => RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "anonymous",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = 3, Window = TimeSpan.FromMinutes(5), QueueLimit = 0 }));
        options.AddPolicy("reset-password", context => RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "anonymous",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(5), QueueLimit = 0 }));
    });
    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerGen(options =>
    {
        options.SwaggerDoc("v1", new OpenApiInfo
        {
            Title = "BotanIA API",
            Version = "v1",
            Description = "API para autenticación, gestión de plantas y consulta de información climática."
        });
        options.AddSecurityDefinition("botania.auth", new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.ApiKey,
            In = ParameterLocation.Cookie,
            Name = "botania.auth",
            Description = "Cookie HttpOnly creada por POST /api/accounts/login. Swagger UI la envía automáticamente después de un login exitoso."
        });

        var xmlDocumentation = Path.Combine(AppContext.BaseDirectory, "BotanIA.Api.xml");
        options.IncludeXmlComments(xmlDocumentation);
    });
    builder.Services.AddInfrastructure(
        connectionString,
        openWeatherOptions,
        Path.Combine(builder.Environment.ContentRootPath, "uploads", "plants"));
    builder.Services.AddScoped<IWeatherService, WeatherService>();

    builder.Services.AddScoped<IAuthService, AuthService>();
    builder.Services.AddScoped<IAdminService, AdminService>();
    builder.Services.AddScoped<IUserService, UserService>();
    builder.Services.AddScoped<IPlantClimateImpactService, PlantClimateImpactService>();
    builder.Services.AddScoped<IPlantCatalogQueryService, PlantCatalogQueryService>();
    builder.Services.AddScoped<IPlantLifecycleService, PlantLifecycleService>();
    builder.Services.AddScoped<ISeedlingLifecycleService, SeedlingLifecycleService>();
    builder.Services.AddScoped<IPlantCareTaskService, PlantCareTaskService>();
    builder.Services.AddScoped<IPlantEvaluationContextBuilder, PlantEvaluationContextBuilder>();
    builder.Services.AddScoped<IPlantDiagnosisService, PlantDiagnosisService>();
    builder.Services.AddScoped<IPlantPhotoService, PlantPhotoService>();
    builder.Services.AddScoped<IPlantIdentificationWorkflowService, PlantIdentificationWorkflowService>();
    builder.Services.AddScoped<INotificationService, NotificationService>();
    builder.Services.AddScoped<ILocationService, LocationService>();
    builder.Services.AddScoped<IPlantCompatibilityService, PlantCompatibilityService>();
    builder.Services.AddScoped<INurseriesService, NurseriesService>();
    builder.Services.AddScoped<ITravelModeService, TravelModeService>();
    builder.Services.AddScoped<IApiUsageTracker, ApiUsageTracker>();
    builder.Services.AddScoped<IPlantTimelineService, PlantTimelineService>();
    builder.Services.AddScoped<IEvaluationFeedbackService, EvaluationFeedbackService>();
    builder.Services.AddScoped<IOutbreakEvaluationService, OutbreakEvaluationService>();
    builder.Services.AddScoped<IOutbreakQueryService, OutbreakQueryService>();
    builder.Services.AddScoped<IPlanEntitlementService, PlanEntitlementService>();

    builder.Services.Configure<PlanLimitsOptions>(builder.Configuration.GetSection(PlanLimitsOptions.SectionName));
    builder.Services.Configure<OutbreakOptions>(builder.Configuration.GetSection(OutbreakOptions.SectionName));
    builder.Services.Configure<VapidOptions>(builder.Configuration.GetSection(VapidOptions.SectionName));
    builder.Services.Configure<TelegramOptions>(builder.Configuration.GetSection(TelegramOptions.SectionName));
    builder.Services.PostConfigure<TelegramOptions>(options =>
    {
        // Telegram solo funciona en producción, incluso si hay secretos locales habilitados.
        if (!builder.Environment.IsProduction())
        {
            options.Enabled = false;
            options.UsePolling = false;
        }
    });
    builder.Services.AddOptions<EmailOptions>()
        .Bind(builder.Configuration.GetSection(EmailOptions.SectionName))
        .Validate(o => o.TimeoutSeconds is >= 1 and <= 60, "Email:TimeoutSeconds debe estar entre 1 y 60.")
        .Validate(o => o.MaxAutomaticEmailsPerWindow is >= 1 and <= 50, "Email:MaxAutomaticEmailsPerWindow debe estar entre 1 y 50.")
        .Validate(o => o.AntiSpamWindowMinutes is >= 1 and <= 1440, "Email:AntiSpamWindowMinutes debe estar entre 1 y 1440.")
        .Validate(o => !o.Enabled
            || (Uri.TryCreate(o.BaseUrl, UriKind.Absolute, out var apiUri)
                && string.Equals(apiUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrWhiteSpace(o.ApiKey)
                && !string.IsNullOrWhiteSpace(o.FromAddress)
                && (!o.RequireHttpsLinks
                    || (Uri.TryCreate(o.FrontendBaseUrl, UriKind.Absolute, out var feUri)
                        && string.Equals(feUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
                        && !feUri.IsLoopback))),
            "Configuración Email inválida: cuando Email:Enabled es true requiere BaseUrl HTTPS, ApiKey, FromAddress y FrontendBaseUrl HTTPS público si RequireHttpsLinks está activo.")
        .ValidateOnStart();
    builder.Services.Configure<LmStudioOptions>(builder.Configuration.GetSection("LmStudio"));
    builder.Services.Configure<PlantNetOptions>(builder.Configuration.GetSection(PlantNetOptions.SectionName));
    builder.Services.Configure<ApiLimitsOptions>(builder.Configuration.GetSection(ApiLimitsOptions.SectionName));
    builder.Services.Configure<GooglePlacesOptions>(builder.Configuration.GetSection(GooglePlacesOptions.SectionName));
    builder.Services.Configure<ShippingOptions>(builder.Configuration.GetSection(ShippingOptions.SectionName));

    var jwtSettings = builder.Configuration.GetSection("JwtSettings");
    var secretKey = jwtSettings["SecretKey"] ?? throw new InvalidOperationException("Missing JWT SecretKey configuration.");

    builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
        .AddJwtBearer(options =>
        {
            options.IncludeErrorDetails = true;
            options.Events = new JwtBearerEvents
            {
                OnMessageReceived = context =>
                {
                    if (context.Request.Cookies.TryGetValue("botania.auth", out var token))
                    {
                        context.Token = token;
                    }

                    return Task.CompletedTask;
                },
                OnTokenValidated = async context =>
                {
                    var userIdValue = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier)
                                      ?? context.Principal?.FindFirstValue(JwtRegisteredClaimNames.Sub)
                                      ?? context.Principal?.FindFirstValue("sub");
                    if (!Guid.TryParse(userIdValue, out var userId) || userId == Guid.Empty)
                    {
                        context.Fail("El token no contiene un identificador de usuario válido.");
                        return;
                    }

                    var users = context.HttpContext.RequestServices.GetRequiredService<IAppUserRepository>();
                    var accountIsEnabled = await users.IsEnabledAsync(
                        userId,
                        context.HttpContext.RequestAborted);
                    if (!accountIsEnabled)
                    {
                        context.Fail("La cuenta está suspendida o ya no existe.");
                    }
                }
            };
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                ValidIssuer = jwtSettings["Issuer"],
                ValidAudience = jwtSettings["Audience"],
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secretKey))
            };
        });

    builder.Services.AddAuthorization();

    builder.Services.AddCors(options =>
    {
        options.AddPolicy("Angular", policy =>
            policy.WithOrigins(builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? [])
                .AllowAnyHeader()
                .AllowAnyMethod()
                .WithExposedHeaders("Content-Disposition")
                .AllowCredentials());
    });

    await using var app = builder.Build();

    app.UseSerilogRequestLogging(options =>
    {
        options.Logger = app.Services.GetRequiredService<Serilog.ILogger>();
        options.IncludeQueryInRequestPath = false;
        options.EnrichDiagnosticContext = (context, httpContext) =>
        {
            context.Set("RequestId", httpContext.TraceIdentifier);
            context.Set("TraceId", System.Diagnostics.Activity.Current?.TraceId.ToString());
        };
    });

    if (app.Environment.IsDevelopment())
    {
        app.UseSwagger();
        app.UseSwaggerUI(options =>
        {
            options.SwaggerEndpoint("/swagger/v1/swagger.json", "BotanIA API v1");
            options.DocumentTitle = "BotanIA API";
            options.DisplayRequestDuration();
        });
    }

    if (!app.Environment.IsDevelopment())
    {
        // Azure Linux terminates TLS at its proxy. Enable the host's forwarded-header
        // middleware with ASPNETCORE_FORWARDEDHEADERS_ENABLED=true in App Service.
        app.UseHttpsRedirection();
        app.UseStaticFiles(new StaticFileOptions
        {
            OnPrepareResponse = context =>
            {
                if (string.Equals(context.File.Name, "index.html", StringComparison.OrdinalIgnoreCase))
                {
                    context.Context.Response.Headers.CacheControl = "no-cache";
                }
            }
        });
    }
    app.UseCors("Angular");
    app.UseAuthentication();
    app.UseAuthorization();
    app.UseRateLimiter();
    app.MapControllers();
    app.MapHub<DeviceHub>("/hubs/devices", options => options.CloseOnAuthenticationExpiration = true);
    // Liveness only: no database, broker or AI request is needed for this probe.
    app.MapHealthChecks("/health").AllowAnonymous();

    if (!app.Environment.IsDevelopment())
    {
        app.MapFallback("{*path:nonfile:spa}", async context =>
        {
            var index = app.Environment.WebRootFileProvider.GetFileInfo("index.html");
            if (!index.Exists)
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }

            context.Response.ContentType = "text/html; charset=utf-8";
            context.Response.ContentLength = index.Length;
            context.Response.Headers.CacheControl = "no-cache";
            if (!HttpMethods.IsHead(context.Request.Method))
            {
                await context.Response.SendFileAsync(index, context.RequestAborted);
            }
        });
    }

    await app.RunAsync();
}
catch (Exception exception) when (exception is not HostAbortedException)
{
    startupLogger.Fatal(exception, "BotanIA.Api termino inesperadamente.");
    throw;
}

public partial class Program;
