using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using TaskManager.Application.Abstractions;

namespace TaskManager.Infrastructure.Security;

/// <summary>
/// The single-use secrets sent by email (to confirm an address, to reset a password) are 256 random
/// bits. Only their SHA-256 hash is stored, so a copy of the database is not enough to use someone
/// else's link. A fast hash is fine here (unlike for passwords) because the input is already
/// high-entropy.
/// </summary>
public sealed class SecureTokenGenerator : ISecureTokenGenerator
{
    private const int TokenBytes = 32;

    public SecureToken Generate()
    {
        var value = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(TokenBytes));

        return new SecureToken(value, Hash(value));
    }

    public string Hash(string token) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
