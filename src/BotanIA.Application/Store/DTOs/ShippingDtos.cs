namespace BotanIA.Application.Store;

public sealed record ShippingAddress(string Address, string PostalCode);

public sealed record ShippingQuote(
    bool Available,
    decimal? Cost,
    decimal? DistanceKm,
    string Message);
