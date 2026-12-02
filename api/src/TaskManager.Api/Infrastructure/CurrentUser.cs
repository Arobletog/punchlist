using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;
using TaskManager.Application.Abstractions;
using TaskManager.Domain.Enums;
using TaskManager.Infrastructure.Security;

namespace TaskManager.Api.Infrastructure;

/// <summary>
/// Resolves the current user from the validated JWT of the HTTP request.
/// </summary>
internal sealed class CurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => httpContextAccessor.HttpContext?.User;

    public Guid UserId =>
        UserIdOrNull ?? throw new UnauthorizedAccessException("The request is not authenticated.");

    public Guid? UserIdOrNull =>
        Guid.TryParse(Principal?.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var userId) ? userId : null;

    public string? Email => Principal?.FindFirst(JwtRegisteredClaimNames.Email)?.Value;

    public bool IsAdmin => Principal?.HasClaim(JwtTokenGenerator.RoleClaimType, nameof(UserRole.Admin)) ?? false;
}
