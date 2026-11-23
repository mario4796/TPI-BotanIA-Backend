namespace BotanIA.Application.Locations;

public sealed record ProvinceDto(string Id, string Name);

public sealed record LocalityDto(
    string Id,
    string Name,
    string ProvinceId,
    string ProvinceName,
    decimal Latitude,
    decimal Longitude);

public sealed record LocationDto(
    Guid Id,
    string Name,
    string ProvinceGeorefId,
    string Province,
    string LocalityGeorefId,
    string City,
    decimal Latitude,
    decimal Longitude,
    string TimeZone,
    bool IsDefault);

public sealed record CreateLocationRequest(
    string Name,
    string ProvinceId,
    string LocalityId,
    bool IsDefault = false);

public sealed record UpdateLocationRequest(
    string Name,
    string ProvinceId,
    string LocalityId,
    bool IsDefault = false);
