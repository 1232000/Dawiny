namespace Identity.Application.Features.Addresses.DTOs;

public sealed record AddressDto(
    Guid Id,
    string FormattedAddress,
    double Latitude,
    double Longitude,
    string BuildingName,
    string Floor,
    string ApartmentNo,
    string Street,
    string? Notes,
    bool IsDefault);

public sealed record CreateAddressRequest(
    string FormattedAddress,
    double Latitude,
    double Longitude,
    string BuildingName,
    string Floor,
    string ApartmentNo,
    string Street,
    string? Notes,
    bool IsDefault);

public sealed record UpdateAddressRequest(
    string FormattedAddress,
    double Latitude,
    double Longitude,
    string BuildingName,
    string Floor,
    string ApartmentNo,
    string Street,
    string? Notes);
