using System.Security.Claims;
using BotanIA.Application.Devices;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BotanIA.Api.Controllers;

[ApiController]
[Authorize]
[TypeFilter(typeof(DeviceExceptionFilter))]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
[Route("api/devices")]
public sealed class DevicesController(IDeviceService devices, IDeviceSettings settings, IDeviceWatering watering) : ControllerBase
{
    private Guid UserId => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub"), out var id)
        && id != Guid.Empty ? id : throw new DeviceException(DeviceError.Unauthorized, "La sesion no contiene un usuario valido.");

    /// <summary>Lista dispositivos propios de la cuenta autenticada.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<DeviceDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken ct, int offset = 0, int limit = 50) =>
        Ok(await devices.ListAsync(UserId, offset, limit, ct));

    /// <summary>Detalle, sensores y ultimas lecturas. Available indica lectura valida en el ultimo mensaje.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(DeviceDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct) => Ok(await devices.GetAsync(UserId, id, ct));

    /// <summary>Registra el ESP32 del prototipo por su ID, escrito o leido del QR.</summary>
    [HttpPost]
    [EnableRateLimiting("device-registration")]
    [ProducesResponseType(typeof(DeviceDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Register(RegisterDeviceRequest request, CancellationToken ct)
    {
        var device = await devices.RegisterAsync(UserId, request, ct);
        return CreatedAtAction(nameof(Get), new { id = device.Id }, device);
    }

    /// <summary>Comprueba el ID escrito o leido del QR antes de mostrar el formulario de alta.</summary>
    [HttpPost("lookup")]
    [EnableRateLimiting("device-registration")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType(typeof(DeviceLookupDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Lookup(DeviceLookupRequest request, CancellationToken ct) =>
        Ok(await devices.LookupAsync(UserId, request, ct));

    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Update(Guid id, UpdateDeviceRequest request, CancellationToken ct)
    { await devices.UpdateAsync(UserId, id, request, ct); return NoContent(); }

    /// <summary>Aplica ajustes compartidos con revisión y confirmación real del ESP32.</summary>
    [HttpPut("{id:guid}/settings")]
    [ProducesResponseType(typeof(DeviceSettingsResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> Settings(Guid id, DeviceSettingsRequest request, CancellationToken ct)
    {
        var device = await devices.GetAsync(UserId, id, ct);
        if (device.Status != "online" || device.State is null)
            throw new DeviceException(DeviceError.Conflict, "El equipo debe estar conectado y haber informado sus ajustes actuales.");
        return Ok(await settings.SetAsync(device.ExternalId, device.State, request, ct));
    }

    /// <summary>Configura modo, posición, armado y límites de riego con confirmación del equipo.</summary>
    [HttpPut("{id:guid}/watering")]
    [ProducesResponseType(typeof(DeviceSettingsResult),StatusCodes.Status200OK)]
    public async Task<IActionResult> ConfigureWatering(Guid id,DeviceWateringRequest request,CancellationToken ct)
        =>Ok(await watering.ConfigureAsync(await devices.GetAsync(UserId,id,ct),request,ct));

    [HttpPost("{id:guid}/watering/{operation}")]
    [ProducesResponseType(typeof(DeviceSettingsResult),StatusCodes.Status200OK)]
    public async Task<IActionResult> Watering(Guid id,string operation,DeviceWateringCommand request,CancellationToken ct)
        =>Ok(await watering.CommandAsync(await devices.GetAsync(UserId,id,ct),operation,request,ct));

    /// <summary>Asigna una posición (Channel 0..3). PlantId=null libera solo esa posición.</summary>
    [HttpPut("{id:guid}/plant")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Assign(Guid id, AssignDeviceRequest request, CancellationToken ct)
    { await devices.AssignAsync(UserId, id, request.PlantId, request.Channel, ct); return NoContent(); }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Retire(Guid id, CancellationToken ct)
    { await devices.RetireAsync(UserId, id, ct); return NoContent(); }

    /// <summary>Historico [from,to) de hasta 31 dias, paginado por Id descendente.</summary>
    [HttpGet("{id:guid}/readings")]
    [ProducesResponseType(typeof(ReadingPage), StatusCodes.Status200OK)]
    public async Task<IActionResult> History(Guid id, DateTimeOffset from, DateTimeOffset to, CancellationToken ct,
        Guid? sensorId = null, long? beforeId = null, int limit = 200) =>
        Ok(await devices.HistoryAsync(UserId, id, null, sensorId, from, to, beforeId, limit, ct));

    /// <summary>Historico de una planta limitado a sus intervalos de asignacion.</summary>
    [HttpGet("/api/plants/{plantId:guid}/sensor-readings")]
    [ProducesResponseType(typeof(ReadingPage), StatusCodes.Status200OK)]
    public async Task<IActionResult> PlantHistory(Guid plantId, DateTimeOffset from, DateTimeOffset to, CancellationToken ct,
        Guid? sensorId = null, long? beforeId = null, int limit = 200) =>
        Ok(await devices.HistoryAsync(UserId, null, plantId, sensorId, from, to, beforeId, limit, ct));
}
