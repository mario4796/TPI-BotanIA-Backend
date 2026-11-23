using System;

namespace BotanIA.Application.TravelMode.Exceptions;

public class ActiveTravelModeAlreadyExistsException : InvalidOperationException
{
    public ActiveTravelModeAlreadyExistsException(string message = "Ya existe un modo viaje activo para este domicilio.")
        : base(message)
    {
    }
}
