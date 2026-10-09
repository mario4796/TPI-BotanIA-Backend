using BotanIA.Application.Auth.DTOs;
using Microsoft.AspNetCore.Mvc;
using System;

namespace BotanIA.Api.Controllers;

[ApiController]
[Route("api/accounts")] 
public class AuthController : ControllerBase
{
    public AuthController()
    {
    }

    [HttpPost("login")]
    public IActionResult Login([FromBody] LoginRequestDto request)
    {
        // Devolvemos la estructura exacta que espera el front (AuthResponseDto)
        return Ok(new AuthResponseDto
        {
            Token = "token-simulado-para-demo",
            User = new AppUserDto
            {
                Id = Guid.NewGuid(),
                Email = request.Email,
                DisplayName = "Usuario Demo",
                PlanTier = "freemium",
                TimeZone = "America/Argentina/Buenos_Aires"
            }
        });
    }

    [HttpPost("register")]
    public IActionResult Register([FromBody] RegisterRequestDto request)
    {
        return Ok(new AuthResponseDto
        {
            Token = "token-simulado-para-demo",
            User = new AppUserDto
            {
                Id = Guid.NewGuid(),
                Email = request.Email,
                DisplayName = request.DisplayName,
                PlanTier = "freemium",
                TimeZone = "America/Argentina/Buenos_Aires"
            }
        });
    }
}