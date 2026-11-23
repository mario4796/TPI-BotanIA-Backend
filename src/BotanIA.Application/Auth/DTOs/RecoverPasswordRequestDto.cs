using System.ComponentModel.DataAnnotations;

namespace BotanIA.Application.Auth.DTOs;

public sealed class RecoverPasswordRequestDto
{
    [Required(ErrorMessage = "El correo electrónico es obligatorio.")]
    [EmailAddress(ErrorMessage = "Debe proporcionar un correo electrónico válido.")]
    public string Email { get; set; } = string.Empty;
}
