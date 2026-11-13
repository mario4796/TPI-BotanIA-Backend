using BotanIA.Application.Devices;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace BotanIA.Api.Controllers;

public sealed class DeviceExceptionFilter : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        if (context.Exception is not DeviceException exception) return;
        int status = exception.Error switch { DeviceError.NotFound => 404, DeviceError.Unauthorized => 401, DeviceError.Forbidden => 403,
            DeviceError.Conflict => 409, _ => 400 };
        context.Result = new ObjectResult(new ProblemDetails { Status = status, Title = exception.Message }) { StatusCode = status };
        context.ExceptionHandled = true;
    }
}
