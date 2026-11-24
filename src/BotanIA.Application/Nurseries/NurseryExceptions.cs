namespace BotanIA.Application.Nurseries;

public sealed class NurseryLocationMissingException : Exception
{
    public NurseryLocationMissingException(Guid userId)
        : base($"El usuario {userId} no tiene un domicilio predeterminado.")
    {
    }
}

public sealed class NurseryOriginNotFoundException : Exception
{
    public NurseryOriginNotFoundException(Guid locationId)
        : base($"No existe el domicilio {locationId} para el usuario autenticado.")
    {
    }
}

public sealed class NurseryNotFoundException : Exception
{
    public NurseryNotFoundException(Guid nurseryId)
        : base($"No existe el vivero {nurseryId}.")
    {
    }
}

public sealed class NurseryPlacesUnavailableException : Exception
{
    public NurseryPlacesUnavailableException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}