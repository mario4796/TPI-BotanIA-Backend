namespace BotanIA.Infrastructure.Store;

public sealed class ShippingOptions
{
    public const string SectionName = "Shipping";

    public string OriginAddress { get; set; } = "Ramón Falcón 5865, Isidro Casanova, Buenos Aires, Argentina";
    public string OriginPostalCode { get; set; } = "1765";
    public decimal MaxDeliveryDistanceKm { get; set; } = 30;
    public List<ShippingTier> Tiers { get; set; } =
    [
        new() { MaxKilometers = 5, Price = 3000 },
        new() { MaxKilometers = 10, Price = 5000 },
        new() { MaxKilometers = 20, Price = 8000 },
        new() { MaxKilometers = 30, Price = 11000 }
    ];
}

public sealed class ShippingTier
{
    public decimal MaxKilometers { get; set; }
    public decimal Price { get; set; }
}
