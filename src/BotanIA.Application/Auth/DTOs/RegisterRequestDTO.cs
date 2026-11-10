using System;
using System.ComponentModel.DataAnnotations;
using BotanIA.Application.Auth.Validators;

namespace BotanIA.Application.Auth.DTOs
{
    [PasswordsMatch]
    public class RegisterRequestDto
    {
        [EmailAddress(ErrorMessage = "Debe proporcionar un correo electrónico válido.")]
        [Required(ErrorMessage = "El correo electrónico es requerido.")]
        public string Email { get; set; } = string.Empty;

        [StrongPassword]
        [Required(ErrorMessage = "La contraseña es requerida.")]
        public string Password { get; set; } = string.Empty;

        [Compare(nameof(Password), ErrorMessage = "Las contraseñas no coinciden.")]
        [Required(ErrorMessage = "La confirmación de contraseña es requerida.")]
        public string ConfirmPassword { get; set; } = string.Empty;

        [Required(ErrorMessage = "El nombre de usuario es requerido.")]
        [StringLength(100, MinimumLength = 2, ErrorMessage = "El nombre de usuario debe tener entre 2 y 100 caracteres.")]
        public string DisplayName { get; set; } = string.Empty;

        [Phone(ErrorMessage = "El teléfono debe tener un formato válido.")]
        public string? Phone { get; set; }

        public DateOnly? BirthDate { get; set; }

        public string? TimeZone { get; set; }

        [Required(ErrorMessage = "El nombre del domicilio es requerido.")]
        [StringLength(100, MinimumLength = 1, ErrorMessage = "El nombre del domicilio debe tener entre 1 y 100 caracteres.")]
        public string LocationName { get; set; } = "Casa";

        [Required(ErrorMessage = "La provincia es requerida.")]
        public string ProvinceId { get; set; } = string.Empty;

        [Required(ErrorMessage = "La localidad es requerida.")]
        public string LocalityId { get; set; } = string.Empty;
    }
}
