using System.ComponentModel.DataAnnotations;

namespace BotanIA.Application.Auth.Validators
{
    [AttributeUsage(AttributeTargets.Class)]
    public class PasswordsMatchAttribute : ValidationAttribute
    {
        private readonly string _passwordPropertyName;
        private readonly string _confirmPasswordPropertyName;

        public PasswordsMatchAttribute(string passwordPropertyName = "Password", string confirmPasswordPropertyName = "ConfirmPassword")
        {
            _passwordPropertyName = passwordPropertyName;
            _confirmPasswordPropertyName = confirmPasswordPropertyName;
            ErrorMessage = "Las contraseñas no coinciden.";
        }

        public override bool IsValid(object? value)
        {
            if (value == null)
                return true;

            var type = value.GetType();
            var passwordProperty = type.GetProperty(_passwordPropertyName);
            var confirmPasswordProperty = type.GetProperty(_confirmPasswordPropertyName);

            if (passwordProperty == null || confirmPasswordProperty == null)
                return true;

            var password = passwordProperty.GetValue(value) as string;
            var confirmPassword = confirmPasswordProperty.GetValue(value) as string;

            return string.Equals(password, confirmPassword, StringComparison.Ordinal);
        }
    }
}
