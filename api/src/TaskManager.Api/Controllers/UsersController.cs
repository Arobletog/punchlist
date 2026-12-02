using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskManager.Api.Common;
using TaskManager.Application.Users;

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
        var result = await userService.GetCurrentAsync(cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : Problem(result.Error);
    }

    /// <summary>Updates the profile of the authenticated user.</summary>
    [HttpPut("me")]
    [ProducesResponseType<UserDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UpdateCurrent(UpdateProfileRequest request, CancellationToken cancellationToken)
    {
        var result = await userService.UpdateCurrentAsync(request, cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : Problem(result.Error);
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
    public async Task<IActionResult> GetPhoto(Guid id, CancellationToken cancellationToken)
    {
        var result = await photoService.OpenAsync(id, cancellationToken);

        if (!result.IsSuccess)
        {
            return Problem(result.Error);
        }

        // Every upload gets a new version in the URL, so a given URL never changes content.
        Response.Headers.CacheControl = "public, max-age=31536000, immutable";
        Response.Headers.XContentTypeOptions = "nosniff";

        return File(result.Value.Content, result.Value.ContentType);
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

        var result = await photoService.UploadAsync(
            id, new PhotoUpload(content, photo?.Length ?? 0), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : Problem(result.Error);
    }

    /// <summary>Removes a profile photo (your own, or anyone's for administrators).</summary>
    [HttpDelete("{id:guid}/photo")]
    [ProducesResponseType<UserDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemovePhoto(Guid id, CancellationToken cancellationToken)
    {
        var result = await photoService.RemoveAsync(id, cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : Problem(result.Error);
    }
}
