using Asp.Versioning;
using Identity.API.Extensions;
using Identity.Application.Features.Profile.DTOs;
using Identity.Application.Features.Profile.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Identity.API.Controllers;

[ApiController]
[ApiVersion(1.0)]
[Authorize]
[Route("api/v{version:apiVersion}/profile")]
public sealed class ProfileController(IProfileService profileService) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetProfile(CancellationToken ct)
    {
        var result = await profileService.GetProfileAsync(User.GetUserId(), ct);
        return result.ToActionResult();
    }

    [HttpPut]
    public async Task<IActionResult> UpdateProfile([FromBody] UpdateProfileRequest request, CancellationToken ct)
    {
        var result = await profileService.UpdateProfileAsync(User.GetUserId(), request, ct);
        return result.ToActionResult();
    }

    [HttpPut("change-password")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request, CancellationToken ct)
    {
        var result = await profileService.ChangePasswordAsync(User.GetUserId(), request, ct);
        return result.ToActionResult();
    }

    [HttpPost("avatar")]
    public async Task<IActionResult> UploadAvatar(IFormFile file, CancellationToken ct)
    {
        if (file.Length == 0)
            return BadRequest("Avatar file is required.");

        await using var stream = file.OpenReadStream();
        var result = await profileService.UploadAvatarAsync(User.GetUserId(), stream, file.FileName, ct);
        return result.ToActionResult();
    }

    [HttpDelete("avatar")]
    public async Task<IActionResult> DeleteAvatar(CancellationToken ct)
    {
        var result = await profileService.DeleteAvatarAsync(User.GetUserId(), ct);
        return result.ToActionResult();
    }

    [HttpGet("audit-logs")]
    public async Task<IActionResult> GetAuditLogs(
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var result = await profileService.GetAuditLogsAsync(User.GetUserId(), pageNumber, pageSize, ct);
        return result.ToActionResult();
    }

    [HttpDelete]
    public async Task<IActionResult> DeleteProfile(CancellationToken ct)
    {
        var result = await profileService.DeleteProfileAsync(User.GetUserId(), ct);
        return result.ToActionResult();
    }
}
