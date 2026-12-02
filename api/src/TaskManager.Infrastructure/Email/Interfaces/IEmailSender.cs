namespace TaskManager.Infrastructure.Email.Interfaces;

/// <summary>Delivers an email. Kept separate from what the email says so each can be tested alone.</summary>
public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}
