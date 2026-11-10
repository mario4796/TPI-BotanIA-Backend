using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace BotanIA.Application.Auth.Validators
{
    public static class PasswordValidator
    {
        private static readonly HashSet<string> ForbiddenPatterns = new(StringComparer.OrdinalIgnoreCase)
        {
            "password",
            "contraseña",
            "qwerty",
            "admin",
            "user",
            "123456",
            "letmein",
            "welcome",
            "monkey",
            "dragon",
            "master",
            "sunshine",
            "password123",
            "admin123"
        };

        private static readonly List<string> CommonSequences = new()
        {
            "0123456789",
            "abcdefghijklmnopqrstuvwxyz",
            "qwertyuiopasdfghjklzxcvbnm",
            "1234567890",
            "abcd",
            "qwer",
            "asdf",
            "zxcv"
        };

        public static (bool IsValid, string? ErrorMessage) Validate(string password)
        {
            if (string.IsNullOrWhiteSpace(password))
            {
                return (false, "La contraseña no puede estar vacía.");
            }

            if (password.Length < 12)
            {
                return (false, "La contraseña debe tener al menos 12 caracteres.");
            }

            if (!Regex.IsMatch(password, @"[a-z]"))
            {
                return (false, "La contraseña debe contener al menos una letra minúscula.");
            }

            if (!Regex.IsMatch(password, @"[A-Z]"))
            {
                return (false, "La contraseña debe contener al menos una letra mayúscula.");
            }

            if (!Regex.IsMatch(password, @"[0-9]"))
            {
                return (false, "La contraseña debe contener al menos un número.");
            }

            if (!Regex.IsMatch(password, @"[!@#$%^&*()_+\-=\[\]{};':\\|,.<>\/?]"))
            {
                return (false, "La contraseña debe contener al menos un símbolo especial (!@#$%^&*()_+-=[]{};':\\|,.<>/?)).");
            }

            string lowerPassword = password.ToLowerInvariant();
            foreach (var pattern in ForbiddenPatterns)
            {
                if (lowerPassword.Contains(pattern))
                {
                    return (false, $"La contraseña no puede contener palabras comunes como '{pattern}'.");
                }
            }

            foreach (var sequence in CommonSequences)
            {
                if (lowerPassword.Contains(sequence))
                {
                    return (false, "La contraseña no puede contener secuencias comunes (como 1234, abcd, qwer, etc.).");
                }
            }

            if (Regex.IsMatch(password, @"(.)\1{2,}"))
            {
                return (false, "La contraseña no puede contener más de 2 caracteres iguales consecutivos.");
            }

            return (true, null);
        }
    }
}
