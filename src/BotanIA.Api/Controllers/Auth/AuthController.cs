using BotanIA.Application.Auth;
using BotanIA.Application.Auth.DTOs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using System;

namespace BotanIA.Api.Controllers;

[ApiController]
[Route("api/accounts")]
public class AuthController : ControllerBase
{
    private const string AuthCookieName = "botania.auth";
    private readonly IAuthService _authService;
    private readonly IWebHostEnvironment _environment;

    public AuthController(IAuthService authService, IWebHostEnvironment environment)
    {
        _authService = authService;
        _environment = environment;
    }

    /// <summary>Inicia sesión y guarda el JWT en una cookie HttpOnly.</summary>
    [EnableRateLimiting("login")]
    [HttpPost("login")]
    [ProducesResponseType<AuthSessionDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Login(LoginRequestDto request, CancellationToken cancellationToken)
    {
        AuthResponseDto? response;
        try
        {
            response = await _authService.LoginAsync(request, cancellationToken);
        }
        catch (AccountSuspendedException)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new ProblemDetails
            {
                Title = "Tu cuenta ha sido suspendida. Comunicate con nuestro equipo de soporte."
            });
        }

        if (response == null)
        {
            return Unauthorized(new { mensaje = "Email o contraseña incorrectos." });
        }

        AppendAuthCookie(response.Token, request.RememberMe);
        return Ok(new AuthSessionDto { User = response.User });
    }

    /// <summary>Registra una cuenta de usuario y guarda el JWT en una cookie HttpOnly.</summary>
    [HttpPost("register")]
    [ProducesResponseType<AuthSessionDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Register(RegisterRequestDto request, CancellationToken cancellationToken)
    {
        try
        {
            var response = await _authService.RegisterAsync(request, cancellationToken);
            AppendAuthCookie(response.Token, rememberMe: true);
            return Ok(new AuthSessionDto { User = response.User });
        }
        catch (InvalidOperationException ex)
        {
            if (ex.Message.Contains("El correo electrónico ya está registrado"))
            {
                return Conflict(new { mensaje = ex.Message });
            }

            return BadRequest(new { mensaje = ex.Message });
        }
    }

    /// <summary>Cierra la sesión y elimina la cookie de autenticación.</summary>
    [Authorize]
    [HttpPost("logout")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public IActionResult Logout()
    {
        Response.Cookies.Delete(AuthCookieName, CookieOptions());
        return NoContent();
    }

    private void AppendAuthCookie(string token, bool rememberMe)
    {
        var options = CookieOptions();
        if (rememberMe)
        {
            options.MaxAge = TimeSpan.FromMinutes(120);
        }

        Response.Cookies.Append(AuthCookieName, token, options);
    }

    private CookieOptions CookieOptions() => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = _environment.IsDevelopment() ? SameSiteMode.None : SameSiteMode.Strict,
        Path = "/",
        IsEssential = true
    };
}