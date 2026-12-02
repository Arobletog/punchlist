using System.Net;
using Microsoft.Extensions.Options;
using TaskManager.Application.Abstractions;
using TaskManager.Domain.Entities;

namespace TaskManager.Infrastructure.Email;

/// <summary>Writes the account emails and hands them to the <see cref="IEmailSender"/>.</summary>
public sealed class AccountEmailSender(IEmailSender emailSender, IOptions<EmailOptions> options) : IAccountEmailSender
{
    private readonly EmailOptions _options = options.Value;

    public Task SendEmailConfirmationAsync(User user, string token, CancellationToken cancellationToken)
    {
        var link = BuildConfirmationLink(user.Id, token);

        var text = $"""
            Hi {user.FullName},

            Confirm your email address to start using Punchlist:
            {link}

            The link is valid for 24 hours. If you did not create this account, you can ignore this email.
            """;

        // The name is user input, so it is encoded before it goes into markup.
        var html = $"""
            <div style="font-family:Segoe UI,Arial,sans-serif;max-width:480px;margin:0 auto;color:#1c1917">
              <h2 style="margin-bottom:8px">Confirm your email</h2>
              <p>Hi {WebUtility.HtmlEncode(user.FullName)},</p>
              <p>Confirm your email address to start using Punchlist.</p>
              <p style="margin:24px 0">
                <a href="{WebUtility.HtmlEncode(link)}"
                   style="background:#c2410c;color:#ffffff;padding:12px 20px;border-radius:8px;text-decoration:none;font-weight:600">
                  Confirm email
                </a>
              </p>
              <p style="color:#6b645b;font-size:13px">
                The link is valid for 24 hours. If you did not create this account, you can ignore this email.
              </p>
            </div>
            """;

        var message = new EmailMessage(user.Email, user.FullName, "Confirm your Punchlist email", text, html);

        return emailSender.SendAsync(message, cancellationToken);
    }

    private string BuildConfirmationLink(Guid userId, string token)
    {
        var separator = _options.ConfirmationUrl.Contains('?') ? '&' : '?';

        return $"{_options.ConfirmationUrl}{separator}userId={userId}&token={Uri.EscapeDataString(token)}";
    }
}
