using System.Text.Json;
using BotanIA.Application.Devices;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BotanIA.Infrastructure.Devices;

public sealed class DeviceConfigurationStore(BotanIADbContext db)
{
    // config/ack is sent only after this transaction commits.
    public async Task<DeviceEvent?> SaveAsync(string externalId, ReportedConfiguration report,
        DateTimeOffset now, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var device = await db.Devices.FromSqlInterpolated(
            $"SELECT * FROM iot.device WHERE external_id = {externalId} AND retired_at IS NULL FOR UPDATE")
            .SingleOrDefaultAsync(ct);
        if (device is null || !Stage(device, report, now, false)) return null;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(device.OwnerUserId, device.Id, "configuration", now);
    }

    internal static bool Stage(Device device, ReportedConfiguration report, DateTimeOffset now, bool telemetry)
    {
        if (device.ReportedConfiguration is not null)
        {
            var current = DeviceProtocol.ParseConfiguration(device.ReportedConfiguration, device.ExternalId);
            if (current.Settings.Epoch == report.Settings.Epoch && current.Settings.Revision > report.Settings.Revision) return false;
        }
        if (!telemetry && device.CurrentBootId is not null && device.CurrentBootId != report.BootId) return false;
        using var stored = device.ReportedConfiguration is null ? null : JsonDocument.Parse(device.ReportedConfiguration);
        if (stored is null || !JsonElement.DeepEquals(stored.RootElement, report.Document))
        {
            device.ReportedConfiguration = report.Document.GetRawText();
            device.ConfigurationReceivedAt = now;
        }
        return true;
    }
}
