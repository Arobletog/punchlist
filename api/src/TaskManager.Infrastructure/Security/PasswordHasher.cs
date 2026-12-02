using Microsoft.AspNetCore.Identity;
using TaskManager.Application.Abstractions;
using TaskManager.Domain.Entities;

namespace TaskManager.Infrastructure.Security;

/// <summary>
/// Salted PBKDF2 hashing, delegated to the ASP.NET Core Identity implementation
/// rather than hand-rolling cryptography.
/// </summary>
internal sealed class PasswordHasher : IPasswordHasher
{
    // The Identity hasher never reads the user instance; it only uses the type parameter.
    private static readonly User? NoUser = null;

    private readonly PasswordHasher<User> _hasher = new();

    public string Hash(string password) => _hasher.HashPassword(NoUser!, password);

    public bool Verify(string passwordHash, string password)
    {
        try
        {
            return _hasher.VerifyHashedPassword(NoUser!, passwordHash, password) != PasswordVerificationResult.Failed;
        }
        catch (FormatException)
        {
            // A stored hash that is not valid Base64 can never match.
            return false;
        }
    }
}
