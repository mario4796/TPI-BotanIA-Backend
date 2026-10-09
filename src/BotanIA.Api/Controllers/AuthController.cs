using BotanIA.Application.Auth.DTOs;
using BotanIA.Domain.Entities; // <-- Entidad AppUser
using BotanIA.Infrastructure.Persistence; // <-- Contexto BotanIADbContext
using Microsoft.AspNetCore.Mvc;
using System;
using System.Linq;

namespace BotanIA.Api.Controllers;

[ApiController]
[Route("api/accounts")]
public class AuthController : ControllerBase
{
    private readonly BotanIADbContext _context;

    public AuthController(BotanIADbContext context)
    {
        _context = context;
    }

    [HttpPost("login")]
    public IActionResult Login([FromBody] LoginRequestDto request)
    {
        // Usamos Set<AppUser>() para acceder a la tabla de usuarios
        var user = _context.Set<AppUser>().FirstOrDefault(u => u.Email == request.Email);

        // Validamos la contraseña contra el "PasswordHash" de la base de datos
        if (user == null || !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
        {
            return Unauthorized(new { mensaje = "Email o contraseña incorrectos." });
        }

        return Ok(new AuthResponseDto
        {
            Token = "token-simulado-para-demo", 
            User = new AppUserDto
            {
                Id = user.Id,
                Email = user.Email,
                DisplayName = user.DisplayName,
                PlanTier = user.PlanTier,
                TimeZone = user.TimeZone
            }
        });
    }

    [HttpPost("register")]
    public IActionResult Register([FromBody] RegisterRequestDto request)
    {
        if (_context.Set<AppUser>().Any(u => u.Email == request.Email))
        {
            return BadRequest(new { mensaje = "El correo electrónico ya está registrado." });
        }

        string passwordHash = BCrypt.Net.BCrypt.HashPassword(request.Password);

        // AppUser mapeando las propiedades exactas de tu Snapshot
        var newUser = new AppUser
        {
            Id = Guid.NewGuid(),
            Email = request.Email,
            PasswordHash = passwordHash,
            DisplayName = request.DisplayName,
            PlanTier = "freemium",
            TimeZone = "America/Argentina/Buenos_Aires",
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };

        _context.Set<AppUser>().Add(newUser);
        _context.SaveChanges();

        return Ok(new AuthResponseDto
        {
            Token = "token-simulado-para-demo",
            User = new AppUserDto
            {
                Id = newUser.Id,
                Email = newUser.Email,
                DisplayName = newUser.DisplayName,
                PlanTier = newUser.PlanTier,
                TimeZone = newUser.TimeZone
            }
        });
    }
}