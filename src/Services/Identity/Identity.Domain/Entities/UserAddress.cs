using Dawiny.BuildingBlocks.Common;

namespace Identity.Domain.Entities;

public class UserAddress : BaseEntity, ISoftDeletable
{
    public Guid UserId { get; private set; }
    public string FormattedAddress { get; private set; } = string.Empty;
    public double Latitude { get; private set; }
    public double Longitude { get; private set; }
    public string BuildingName { get; private set; } = string.Empty;
    public string Floor { get; private set; } = string.Empty;
    public string ApartmentNo { get; private set; } = string.Empty;
    public string Street { get; private set; } = string.Empty;
    public string? Notes { get; private set; }
    public bool IsDefault { get; private set; }
    public bool IsDeleted { get; private set; }
    public DateTime? DeletedAt { get; private set; }

    public User User { get; private set; } = null!;

    private UserAddress() { }

    public static UserAddress Create(
        Guid userId,
        string formattedAddress,
        double latitude,
        double longitude,
        string buildingName,
        string floor,
        string apartmentNo,
        string street,
        string? notes,
        bool isDefault)
    {
        return new UserAddress
        {
            UserId = userId,
            FormattedAddress = formattedAddress.Trim(),
            Latitude = latitude,
            Longitude = longitude,
            BuildingName = buildingName.Trim(),
            Floor = floor.Trim(),
            ApartmentNo = apartmentNo.Trim(),
            Street = street.Trim(),
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            IsDefault = isDefault
        };
    }

    public void Update(
        string formattedAddress,
        double latitude,
        double longitude,
        string buildingName,
        string floor,
        string apartmentNo,
        string street,
        string? notes)
    {
        FormattedAddress = formattedAddress.Trim();
        Latitude = latitude;
        Longitude = longitude;
        BuildingName = buildingName.Trim();
        Floor = floor.Trim();
        ApartmentNo = apartmentNo.Trim();
        Street = street.Trim();
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        Touch();
    }

    public void SetDefault(bool isDefault)
    {
        IsDefault = isDefault;
        Touch();
    }

    public void SoftDelete()
    {
        if (IsDeleted)
            return;

        IsDeleted = true;
        DeletedAt = DateTime.UtcNow;
        IsDefault = false;
        Touch();
    }
}
