using Microsoft.Extensions.Logging;
using TaskManager.Application.Abstractions;
using TaskManager.Domain.Entities;

namespace TaskManager.Application.Auth;

/// <summary>
/// The two steps every "please confirm your email" scenario shares (registration, resend, an admin
/// creating a user, a changed address): issue a token on the user, then email it once the user is saved.
/// </summary>
public interface IEmailConfirmationFlow
{
    /// <summary>
    /// Puts a new pending token on the user and returns the secret to email. The caller saves the user.
    /// </summary>
    string IssueToken(User user);

    /// <summary>
    /// Emails the confirmation link. A delivery failure is logged, not thrown: the account already
    /// exists at this point and the user can ask for the email again.
    /// </summary>
    Task SendAsync(User user, string token, CancellationToken cancellationToken);
}

public sealed class EmailConfirmationFlow(
    IEmailConfirmationTokenGenerator tokenGenerator,
    IAccountEmailSender emailSender,
    IDateTimeProvider clock,
    ILogger<EmailConfirmationFlow> logger) : IEmailConfirmationFlow
{
    public static readonly TimeSpan TokenLifetime = TimeSpan.FromHours(24);

    public string IssueToken(User user)
    {
        var token = tokenGenerator.Generate();

        user.IssueEmailConfirmationToken(token.Hash, clock.UtcNow.Add(TokenLifetime));

        return token.Value;
    }

    public async Task SendAsync(User user, string token, CancellationToken cancellationToken)
    {
        try
        {
            await emailSender.SendEmailConfirmationAsync(user, token, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Could not send the confirmation email for user {UserId}.", user.Id);
        }
    }
}
