using System.ComponentModel.DataAnnotations;
using BotanIA.Application.Auth.Validators;

namespace BotanIA.Application.Auth.DTOs;

[PasswordsMatch("NewPassword", "ConfirmPassword", ErrorMessage = "Las contraseñas no coinciden.")]
public sealed class ResetPasswordRequestDto
{
    [Required(ErrorMessage = "El token de recuperación es obligatorio.")]
    public string Token { get; set; } = string.Empty;

    [Required(ErrorMessage = "La nueva contraseña es obligatoria.")]
    [StrongPassword]
    public string NewPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "La confirmación de contraseña es obligatoria.")]
    public string ConfirmPassword { get; set; } = string.Empty;
}
