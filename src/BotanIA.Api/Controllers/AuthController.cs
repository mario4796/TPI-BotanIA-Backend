using BotanIA.Application.Auth;
using BotanIA.Application.Auth.DTOs;
using Microsoft.AspNetCore.Mvc;
using System;

namespace BotanIA.Api.Controllers;

[ApiController]
[Route("api/accounts")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;

    public AuthController(IAuthService authService)
    {
        _authService = authService;
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequestDto request, CancellationToken cancellationToken)
    {
        var response = await _authService.LoginAsync(request, cancellationToken);

        if (response == null)
        {
            return Unauthorized(new { mensaje = "Email o contraseña incorrectos." });
        }

        return Ok(response);
    }

    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterRequestDto request, CancellationToken cancellationToken)
    {
        try
        {
            var response = await _authService.RegisterAsync(request, cancellationToken);
            return Ok(response);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { mensaje = ex.Message });
        }
    }
}