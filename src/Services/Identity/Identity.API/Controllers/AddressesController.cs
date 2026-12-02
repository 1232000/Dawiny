using Asp.Versioning;
using Identity.API.Extensions;
using Identity.Application.Features.Addresses.DTOs;
using Identity.Application.Features.Addresses.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Identity.API.Controllers;

[ApiController]
[ApiVersion(1.0)]
[Authorize]
[Route("api/v{version:apiVersion}/addresses")]
public sealed class AddressesController(IAddressService addressService) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken ct)
    {
        var result = await addressService.GetAllAsync(User.GetUserId(), ct);
        return result.ToActionResult();
    }

    [HttpGet("default")]
    public async Task<IActionResult> GetDefault(CancellationToken ct)
    {
        var result = await addressService.GetDefaultAsync(User.GetUserId(), ct);
        return result.ToActionResult();
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var result = await addressService.GetByIdAsync(User.GetUserId(), id, ct);
        return result.ToActionResult();
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateAddressRequest request, CancellationToken ct)
    {
        var result = await addressService.CreateAsync(User.GetUserId(), request, ct);
        if (result.IsFailure)
            return result.ToActionResult();

        return CreatedAtAction(nameof(GetById), new { id = result.Value.Id }, result.Value);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateAddressRequest request, CancellationToken ct)
    {
        var result = await addressService.UpdateAsync(User.GetUserId(), id, request, ct);
        return result.ToActionResult();
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var result = await addressService.DeleteAsync(User.GetUserId(), id, ct);
        return result.ToActionResult();
    }

    [HttpPatch("{id:guid}/default")]
    public async Task<IActionResult> SetDefault(Guid id, CancellationToken ct)
    {
        var result = await addressService.SetDefaultAsync(User.GetUserId(), id, ct);
        return result.ToActionResult();
    }
}
