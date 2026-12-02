using Dawiny.BuildingBlocks.Results;
using Identity.Application.Abstractions;
using Identity.Application.Features.Addresses.DTOs;
using Identity.Domain.Entities;

namespace Identity.Application.Features.Addresses.Services;

public interface IAddressService
{
    Task<Result<IReadOnlyList<AddressDto>>> GetAllAsync(Guid userId, CancellationToken ct = default);
    Task<Result<AddressDto>> GetDefaultAsync(Guid userId, CancellationToken ct = default);
    Task<Result<AddressDto>> GetByIdAsync(Guid userId, Guid addressId, CancellationToken ct = default);
    Task<Result<AddressDto>> CreateAsync(Guid userId, CreateAddressRequest request, CancellationToken ct = default);
    Task<Result<AddressDto>> UpdateAsync(Guid userId, Guid addressId, UpdateAddressRequest request, CancellationToken ct = default);
    Task<Result> DeleteAsync(Guid userId, Guid addressId, CancellationToken ct = default);
    Task<Result> SetDefaultAsync(Guid userId, Guid addressId, CancellationToken ct = default);
}

public sealed class AddressService(
    IAddressRepository addressRepository,
    IUnitOfWork unitOfWork) : IAddressService
{
    public async Task<Result<IReadOnlyList<AddressDto>>> GetAllAsync(Guid userId, CancellationToken ct = default)
    {
        var addresses = await addressRepository.GetByUserIdAsync(userId, ct);
        return Result.Success<IReadOnlyList<AddressDto>>(addresses.Select(Map).ToList());
    }

    public async Task<Result<AddressDto>> GetDefaultAsync(Guid userId, CancellationToken ct = default)
    {
        var address = await addressRepository.GetDefaultByUserIdAsync(userId, ct);
        if (address is null)
            return Result.Failure<AddressDto>(Error.NotFound("Address.DefaultNotFound", "No default address set."));

        return Result.Success(Map(address));
    }

    public async Task<Result<AddressDto>> GetByIdAsync(Guid userId, Guid addressId, CancellationToken ct = default)
    {
        var address = await addressRepository.GetByIdAsync(addressId, userId, ct);
        if (address is null)
            return Result.Failure<AddressDto>(Error.NotFound("Address.NotFound", "Address not found."));

        return Result.Success(Map(address));
    }

    public async Task<Result<AddressDto>> CreateAsync(Guid userId, CreateAddressRequest request, CancellationToken ct = default)
    {
        var existing = await addressRepository.GetByUserIdAsync(userId, ct);
        var shouldBeDefault = request.IsDefault || existing.Count == 0;

        if (shouldBeDefault)
        {
            foreach (var item in existing.Where(a => a.IsDefault))
                item.SetDefault(false);
        }

        var address = UserAddress.Create(
            userId,
            request.FormattedAddress,
            request.Latitude,
            request.Longitude,
            request.BuildingName,
            request.Floor,
            request.ApartmentNo,
            request.Street,
            request.Notes,
            shouldBeDefault);

        await addressRepository.AddAsync(address, ct);
        await unitOfWork.SaveChangesAsync(ct);

        return Result.Success(Map(address));
    }

    public async Task<Result<AddressDto>> UpdateAsync(Guid userId, Guid addressId, UpdateAddressRequest request, CancellationToken ct = default)
    {
        var address = await addressRepository.GetByIdAsync(addressId, userId, ct);
        if (address is null)
            return Result.Failure<AddressDto>(Error.NotFound("Address.NotFound", "Address not found."));

        address.Update(
            request.FormattedAddress,
            request.Latitude,
            request.Longitude,
            request.BuildingName,
            request.Floor,
            request.ApartmentNo,
            request.Street,
            request.Notes);

        await unitOfWork.SaveChangesAsync(ct);
        return Result.Success(Map(address));
    }

    public async Task<Result> DeleteAsync(Guid userId, Guid addressId, CancellationToken ct = default)
    {
        var address = await addressRepository.GetByIdAsync(addressId, userId, ct);
        if (address is null)
            return Result.Failure(Error.NotFound("Address.NotFound", "Address not found."));

        var wasDefault = address.IsDefault;
        addressRepository.Remove(address);

        if (wasDefault)
        {
            var others = await addressRepository.GetByUserIdAsync(userId, ct);
            var replacement = others.FirstOrDefault(a => a.Id != addressId);
            replacement?.SetDefault(true);
        }

        await unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> SetDefaultAsync(Guid userId, Guid addressId, CancellationToken ct = default)
    {
        var addresses = await addressRepository.GetByUserIdAsync(userId, ct);
        var target = addresses.FirstOrDefault(a => a.Id == addressId);
        if (target is null)
            return Result.Failure(Error.NotFound("Address.NotFound", "Address not found."));

        foreach (var addr in addresses)
            addr.SetDefault(addr.Id == addressId);

        await unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }

    private static AddressDto Map(UserAddress a) => new(
        a.Id,
        a.FormattedAddress,
        a.Latitude,
        a.Longitude,
        a.BuildingName,
        a.Floor,
        a.ApartmentNo,
        a.Street,
        a.Notes,
        a.IsDefault);
}
