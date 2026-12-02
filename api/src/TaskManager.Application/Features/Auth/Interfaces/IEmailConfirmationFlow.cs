using TaskManager.Domain.Entities;

namespace TaskManager.Application.Features.Auth.Interfaces;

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
