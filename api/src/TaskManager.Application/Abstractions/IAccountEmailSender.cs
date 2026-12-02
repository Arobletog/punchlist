using TaskManager.Domain.Entities;

namespace TaskManager.Application.Abstractions;

/// <summary>
/// Sends the emails related to a user account. How they are written and delivered is an infrastructure concern.
/// </summary>
public interface IAccountEmailSender
{
    Task SendEmailConfirmationAsync(User user, string token, CancellationToken cancellationToken);

    Task SendPasswordResetAsync(User user, string token, CancellationToken cancellationToken);
}
