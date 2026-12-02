using Microsoft.Extensions.Logging;
using TaskManager.Application.Abstractions;
using TaskManager.Application.Features.Auth.Interfaces;
using TaskManager.Domain.Entities;

namespace TaskManager.Application.Features.Auth;

public sealed class EmailConfirmationFlow(
    ISecureTokenGenerator tokenGenerator,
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
