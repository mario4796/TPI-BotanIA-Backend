using BotanIA.Application.Auth;
using BotanIA.Application.Auth.DTOs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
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

    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequestDto request, CancellationToken cancellationToken)
    {
        var response = await _authService.LoginAsync(request, cancellationToken);

        if (response == null)
        {
            return Unauthorized(new { mensaje = "Email o contraseña incorrectos." });
        }

        AppendAuthCookie(response.Token, request.RememberMe);
        return Ok(new AuthSessionDto { User = response.User });
    }

    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterRequestDto request, CancellationToken cancellationToken)
    {
        try
        {
            var response = await _authService.RegisterAsync(request, cancellationToken);
            return Ok(new AuthSessionDto { User = response.User });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { mensaje = ex.Message });
        }
    }

    [Authorize]
    [HttpPost("logout")]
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
