namespace TaskManager.Application.Abstractions;

public interface ISecureTokenGenerator
{
    SecureToken Generate();

    string Hash(string token);
}
