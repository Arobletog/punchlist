using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskManager.Api.Common;
using TaskManager.Application.Features.Users;
using TaskManager.Application.Features.Users.Interfaces;
using TaskManager.Application.Features.Users.Models;

namespace TaskManager.Api.Controllers;

/// <summary>The signed-in user's own account, and the profile photos.</summary>
[Route("api/users")]
[Authorize]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
public sealed class UsersController(IUserService userService, IUserPhotoService photoService) : ApiController
{
    /// <summary>
    /// Upper bound for the upload request. The business limit for the photo itself is enforced in the
    /// Application layer; this only stops the server from reading an arbitrarily large body first.
    /// </summary>
    private const long MaxUploadRequestBytes = PhotoRules.MaxSizeBytes + 64 * 1024;

    /// <summary>Returns the profile of the authenticated user.</summary>
    [HttpGet("me")]
    [ProducesResponseType<UserDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetCurrent(CancellationToken cancellationToken)
    {
        return Ok(await userService.GetCurrentAsync(cancellationToken));
    }

    /// <summary>Updates the profile of the authenticated user.</summary>
    [HttpPut("me")]
    [ProducesResponseType<UserDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UpdateCurrent(UpdateProfileRequest request, CancellationToken cancellationToken)
    {
        return Ok(await userService.UpdateCurrentAsync(request, cancellationToken));
    }

    /// <summary>
    /// Returns a user's profile photo. Public, because the login page shows it and browsers do not
    /// send bearer tokens when loading images.
    /// </summary>
    [HttpGet("{id:guid}/photo")]
    [AllowAnonymous]
    [Produces("image/jpeg", "image/png", "image/webp")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetPhoto(
        Guid id,
        [FromQuery(Name = "v")] string? version,
        CancellationToken cancellationToken)
    {
        var photo = await photoService.OpenAsync(id, cancellationToken);

        // The web app asks for a photo by its version (?v=...), and every upload gets a new one, so that
        // address can be cached for good. Without a version the address always means "the current photo".
        Response.Headers.CacheControl = string.IsNullOrEmpty(version)
            ? "no-cache"
            : "public, max-age=31536000, immutable";
        Response.Headers.XContentTypeOptions = "nosniff";

        return File(photo.Content, photo.ContentType);
    }

    /// <summary>Uploads or replaces a profile photo (your own, or anyone's for administrators).</summary>
    [HttpPut("{id:guid}/photo")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxUploadRequestBytes)]
    [ProducesResponseType<UserDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UploadPhoto(Guid id, IFormFile? photo, CancellationToken cancellationToken)
    {
        await using var content = photo?.OpenReadStream() ?? Stream.Null;

        return Ok(await photoService.UploadAsync(
            id, new PhotoUpload(content, photo?.Length ?? 0), cancellationToken));
    }

    /// <summary>Removes a profile photo (your own, or anyone's for administrators).</summary>
    [HttpDelete("{id:guid}/photo")]
    [ProducesResponseType<UserDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemovePhoto(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await photoService.RemoveAsync(id, cancellationToken));
    }
}
