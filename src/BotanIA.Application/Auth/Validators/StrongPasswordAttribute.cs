using System.ComponentModel.DataAnnotations;

namespace BotanIA.Application.Auth.Validators
{
    [AttributeUsage(AttributeTargets.Property | AttributeTargets.Parameter)]
    public class StrongPasswordAttribute : ValidationAttribute
    {
        public override bool IsValid(object? value)
        {
            if (value == null)
            {
                ErrorMessage = "La contraseña no puede estar vacía.";
                return false;
            }

            string password = value.ToString() ?? string.Empty;
            var (isValid, errorMessage) = PasswordValidator.Validate(password);

            if (!isValid)
            {
                ErrorMessage = errorMessage;
            }

            return isValid;
        }
    }
}
