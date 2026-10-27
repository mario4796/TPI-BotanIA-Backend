namespace BotanIA.Application.Notifications.DTOs;

public record PushSubscriptionRequestDto(
    string Endpoint,
    PushSubscriptionKeysDto Keys,
    string? UserAgent = null
);

public record PushSubscriptionKeysDto(
    string P256dh,
    string Auth
);

public record VapidPublicKeyDto(
    string PublicKey
);
