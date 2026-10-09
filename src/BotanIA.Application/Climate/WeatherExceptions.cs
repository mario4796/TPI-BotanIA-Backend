namespace BotanIA.Application.Climate;

public sealed class WeatherLocationNotFoundException : Exception
{
    public WeatherLocationNotFoundException(Guid locationId)
        : base($"No existe la ubicación {locationId}.")
    {
    }
}

public sealed class WeatherLocationCoordinatesMissingException : Exception
{
    public WeatherLocationCoordinatesMissingException(Guid locationId)
        : base($"La ubicación {locationId} no tiene coordenadas completas.")
    {
    }
}

public sealed class WeatherProviderException : Exception
{
    public WeatherProviderException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}
