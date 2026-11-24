using BotanIA.Application.Auth.Validators;
using Xunit;

namespace BotanIA.Application.Tests.Auth;

public sealed class PasswordValidatorTests
{
    [Fact]
    public void queAlValidarContrasenaConMenosDeDoceCaracteresFalle()
    {
        var password = "Ab1!Cd2@Ef3"; // 11 caracteres

        var (isValid, errorMessage) = PasswordValidator.Validate(password);

        Assert.False(isValid);
        Assert.NotNull(errorMessage);
        Assert.Equal("La contraseña debe tener al menos 12 caracteres.", errorMessage);
    }

    [Fact]
    public void queAlValidarContrasenaSinLetraMinusculaFalle()
    {
        var password = "AB1!CD2@EF3#GH4$";

        var (isValid, errorMessage) = PasswordValidator.Validate(password);

        Assert.False(isValid);
        Assert.NotNull(errorMessage);
        Assert.Equal("La contraseña debe contener al menos una letra minúscula.", errorMessage);
    }

    [Fact]
    public void queAlValidarContrasenaSinLetraMayusculaFalle()
    {
        var password = "ab1!cd2@ef3#gh4$";

        var (isValid, errorMessage) = PasswordValidator.Validate(password);

        Assert.False(isValid);
        Assert.NotNull(errorMessage);
        Assert.Equal("La contraseña debe contener al menos una letra mayúscula.", errorMessage);
    }

    [Fact]
    public void queAlValidarContrasenaSinNumeroFalle()
    {
        var password = "Abc!Def@Ghi#Jkl$";

        var (isValid, errorMessage) = PasswordValidator.Validate(password);

        Assert.False(isValid);
        Assert.NotNull(errorMessage);
        Assert.Equal("La contraseña debe contener al menos un número.", errorMessage);
    }

    [Fact]
    public void queAlValidarContrasenaSinSimboloEspecialFalle()
    {
        var password = "Ab1Cd2Ef3Gh4Ij5";

        var (isValid, errorMessage) = PasswordValidator.Validate(password);

        Assert.False(isValid);
        Assert.NotNull(errorMessage);
        Assert.Equal("La contraseña debe contener al menos un símbolo especial (!@#$%^&*()_+-=[]{};':\\|,.<>/?)).", errorMessage);
    }

    [Fact]
    public void queAlValidarContrasenaConPatronComunFalle()
    {
        var password = "Admin!2026#Segura";

        var (isValid, errorMessage) = PasswordValidator.Validate(password);

        Assert.False(isValid);
        Assert.NotNull(errorMessage);
        Assert.Contains("admin", errorMessage);
    }

    [Fact]
    public void queAlValidarContrasenaConSecuenciaComunFalle()
    {
        var password = "Kx9!abcd#Pz8$Qv7";

        var (isValid, errorMessage) = PasswordValidator.Validate(password);

        Assert.False(isValid);
        Assert.NotNull(errorMessage);
        Assert.Equal("La contraseña no puede contener secuencias comunes (como 1234, abcd, qwer, etc.).", errorMessage);
    }

    [Fact]
    public void queAlValidarContrasenaConTresCaracteresConsecutivosRepetidosFalle()
    {
        var password = "Kx9!aaa#Pz8$Qv7";

        var (isValid, errorMessage) = PasswordValidator.Validate(password);

        Assert.False(isValid);
        Assert.NotNull(errorMessage);
        Assert.Equal("La contraseña no puede contener más de 2 caracteres iguales consecutivos.", errorMessage);
    }

    [Fact]
    public void queAlValidarContrasenaQueCumpleTodasLasReglasRetorneValido()
    {
        var password = "BotanIA#2026!Segura";

        var (isValid, errorMessage) = PasswordValidator.Validate(password);

        Assert.True(isValid);
        Assert.Null(errorMessage);
    }
}
