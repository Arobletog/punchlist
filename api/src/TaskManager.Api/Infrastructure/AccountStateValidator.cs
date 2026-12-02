using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.JsonWebTokens;
using TaskManager.Application.Abstractions;
using TaskManager.Infrastructure.Security;

namespace TaskManager.Api.Infrastructure;

/// <summary>
/// A token proves who signed in, not what is true about that account now. On every request this
/// checks the account behind the token again: a deleted (or no longer confirmed) account is refused
/// at once, and the role comes from the database rather than from the token, so a demotion takes
/// effect on the next request instead of when the token expires.
/// It costs one indexed lookup per authenticated request, which a small application can afford.
/// </summary>
internal static class AccountStateValidator
{
    public static async Task ValidateAsync(TokenValidatedContext context)
    {
        var subject = context.Principal?.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;

        if (!Guid.TryParse(subject, out var userId))
        {
            context.Fail("The token does not identify a user.");
            return;
        }

        var users = context.HttpContext.RequestServices.GetRequiredService<IUserRepository>();
        var user = await users.GetByIdAsync(userId, context.HttpContext.RequestAborted);

        if (user is null || !user.IsEmailConfirmed)
        {
            context.Fail("The account no longer exists or can no longer sign in.");
            return;
        }

        if (context.Principal?.Identity is ClaimsIdentity identity)
        {
            foreach (var staleRole in identity.FindAll(JwtTokenGenerator.RoleClaimType).ToList())
            {
                identity.RemoveClaim(staleRole);
            }

            identity.AddClaim(new Claim(JwtTokenGenerator.RoleClaimType, user.Role.ToString()));
        }
    }
}
