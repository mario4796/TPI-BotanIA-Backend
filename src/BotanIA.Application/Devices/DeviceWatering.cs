using System.Text.Json;
using System.Text.Json.Serialization;

namespace BotanIA.Application.Devices;

public sealed record DeviceWateringSettings(bool Automatic, bool Armed, bool Configured, int PumpPlant,
    int SoilMin, int SoilMax, int PulseMs, int RestMs, bool TankCalibrated);
public sealed record DeviceWateringRuntime(bool BootComplete, bool HardwareEnabled, string Status,
    string Code, bool RetryAvailable, int RetryDurationMs, int CooldownMs);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record DeviceWateringRequest(Guid BootId, uint Epoch, uint ExpectedRevision, bool Automatic,
    bool Armed, int PumpPlant, int SoilMin, int SoilMax, int PulseMs, int RestMs);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record DeviceWateringCommand(Guid BootId, uint Epoch, uint ExpectedRevision, int? DurationMs = null);
public interface IDeviceWatering
{
    Task<DeviceSettingsResult> ConfigureAsync(DeviceDto device, DeviceWateringRequest request, CancellationToken ct);
    Task<DeviceSettingsResult> CommandAsync(DeviceDto device, string action, DeviceWateringCommand request, CancellationToken ct);
}

public static class DeviceWateringProtocol
{
    public static void ValidateState(DeviceDto device, Guid boot, uint epoch, uint revision, DateTimeOffset now, bool stopping = false)
    {
        var s = device.State;
        if (device.Status != "online" || s is null || s.TelemetryAt is not {} at || at < now.AddSeconds(-15) || at > now.AddSeconds(5)
            || (!stopping && (s.Service || s.PersistenceFault)) || s.Watering is not { BootComplete: true, HardwareEnabled: true })
            throw Conflict("El equipo debe estar actualizado, conectado y fuera de servicio para controlar el riego.");
        if (s.BootId != boot || s.Settings.Epoch != epoch || s.Settings.Revision != revision)
            throw Conflict("La configuración cambió. Revisá los valores informados antes de reintentar.");
    }
    public static JsonElement Configuration(DeviceDto device, DeviceWateringRequest r, DateTimeOffset now)
    {
        ValidateState(device,r.BootId,r.Epoch,r.ExpectedRevision,now);
        if (device.State!.Pump) throw Conflict("Detené el riego antes de cambiar su configuración.");
        if (r.PumpPlant is < 0 or > 3 || r.SoilMin is < 5 or > 85 || r.SoilMax is < 10 or > 100
            || r.SoilMin + 3 >= r.SoilMax || r.PulseMs is < 200 or > 10000 || r.RestMs is < 60000 or > 3600000)
            throw new DeviceException(DeviceError.Invalid,"Revisá los rangos de suelo, duración y pausa del riego.");
        var assigned=device.Assignments?.Any(a=>a.Channel==r.PumpPlant)==true && device.State.Settings.Enabled?[r.PumpPlant]==true;
        if (r.Armed && (!assigned || device.State.Settings.Watering?.TankCalibrated != true))
            throw Conflict("Asigná la planta conectada a la bomba y calibrá el depósito antes de habilitar el riego.");
        return JsonSerializer.SerializeToElement(new {
            automatic=r.Automatic,armed=r.Armed,
            profile=new {configured=assigned,species="Perfil de riego",soilMin=r.SoilMin,soilMax=r.SoilMax,
                pulseMs=r.PulseMs,restMs=r.RestMs,pumpPlant=r.PumpPlant}
        });
    }
    public static void Command(DeviceDto device,string action,DeviceWateringCommand r,DateTimeOffset now)
    {
        if(action is not ("start" or "stop" or "retry")) throw new DeviceException(DeviceError.Invalid,"Acción de riego inválida.");
        ValidateState(device,r.BootId,r.Epoch,r.ExpectedRevision,now,action=="stop");
        if(action=="start" && (r.DurationMs is null or < 200 or > 10000)) throw new DeviceException(DeviceError.Invalid,"La activación debe durar entre 0,2 y 10 segundos.");
        if(action!="start" && r.DurationMs is not null) throw new DeviceException(DeviceError.Invalid,"Esta acción no admite una duración nueva.");
        if(action=="stop") return;
        var s=device.State!;var w=s.Settings.Watering;
        if(s.Pump) throw Conflict("Ya hay un riego activo.");
        if(w is not {Armed:true,Configured:true} || s.Settings.Enabled?[w.PumpPlant]!=true
            || device.Assignments?.Any(a=>a.Channel==w.PumpPlant)!=true) throw Conflict("Habilitá el riego para una planta asignada antes de activarlo.");
        if(action=="start"&&w.Automatic) throw Conflict("Elegí modo manual para activar un riego manual.");
        if(action=="retry"&&s.Watering?.RetryAvailable!=true) throw Conflict("No hay un intento pendiente para reintentar.");
        // Fresh sensor levels, cooldown and budgets are checked again by the ESP32.
    }
    public static DeviceSettingsResult? ReadAcknowledgement(string payload,string id,DeviceWateringCommand r)
    {
        using var doc=JsonDocument.Parse(payload);var root=doc.RootElement;
        if(root.GetProperty("version").GetInt32()!=2||root.GetProperty("id").GetString()!=id||root.GetProperty("bootId").GetGuid()!=r.BootId) return null;
        if(!root.GetProperty("applied").GetBoolean()) throw Conflict(Reason(root.GetProperty("reason").GetString()??"unknown"));
        if(root.GetProperty("epoch").GetUInt32()!=r.Epoch||root.GetProperty("revision").GetUInt32()!=r.ExpectedRevision) return null;
        return new(id,r.Epoch,r.ExpectedRevision);
    }
    public static string Reason(string code) => code switch {
        "starting"=>"El equipo todavía está iniciando.","not_armed"=>"El riego está deshabilitado.",
        "no_profile"=>"Falta guardar la configuración de riego.","unassigned"=>"La posición conectada a la bomba no tiene planta asignada.",
        "soil_invalid"=>"No hay una lectura válida y reciente del suelo.","tank_invalid"=>"Revisá la lectura y calibración del depósito.",
        "tank_low"=>"El depósito no tiene un nivel seguro para regar.","cooldown"=>"Esperá a que termine la pausa entre riegos.",
        "hour_limit"=>"Se alcanzó el límite de activación por hora.","storage_error"=>"El equipo no pudo guardar sus límites de seguridad.",
        "revision_conflict"=>"La configuración cambió. Actualizá el estado antes de reintentar.","nothing_to_retry"=>"No hay un intento pendiente para reintentar.",
        "busy"=>"La bomba ya está activa.","service_active"=>"Salí del modo servicio antes de regar.",
        _=>"El equipo rechazó el intento. Revisá el estado informado antes de reintentar."
    };
    private static DeviceException Conflict(string message)=>new(DeviceError.Conflict,message);
}
