using System.Net;
using Microsoft.Extensions.Options;
using TaskManager.Application.Abstractions;
using TaskManager.Domain.Entities;
using TaskManager.Infrastructure.Email.Interfaces;

namespace TaskManager.Infrastructure.Email;

/// <summary>Writes the account emails and hands them to the <see cref="IEmailSender"/>.</summary>
public sealed class AccountEmailSender(IEmailSender emailSender, IOptions<EmailOptions> options) : IAccountEmailSender
{
    private readonly EmailOptions _options = options.Value;

    public Task SendEmailConfirmationAsync(User user, string token, CancellationToken cancellationToken) =>
        SendAsync(
            user,
            subject: "Confirm your Punchlist email",
            heading: "Confirm your email",
            intro: "Confirm your email address to start using Punchlist.",
            button: "Confirm email",
            link: BuildLink(_options.ConfirmationUrl, user.Id, token),
            footnote: "The link is valid for 24 hours. If you did not create this account, you can ignore this email.",
            cancellationToken);

    public Task SendPasswordResetAsync(User user, string token, CancellationToken cancellationToken) =>
        SendAsync(
            user,
            subject: "Reset your Punchlist password",
            heading: "Reset your password",
            intro: "Someone asked to reset the password of your Punchlist account. Choose a new one here.",
            button: "Choose a new password",
            link: BuildLink(_options.PasswordResetUrl, user.Id, token),
            footnote: "The link is valid for 1 hour and works once. If it was not you, ignore this email: your password stays as it is.",
            cancellationToken);

    private Task SendAsync(
        User user,
        string subject,
        string heading,
        string intro,
        string button,
        string link,
        string footnote,
        CancellationToken cancellationToken)
    {
        var text = $"""
            Hi {user.FullName},

            {intro}
            {link}

            {footnote}
            """;

        // The name is user input, so it is encoded before it goes into markup.
        var html = $"""
            <div style="font-family:Segoe UI,Arial,sans-serif;max-width:480px;margin:0 auto;color:#1c1917">
              <h2 style="margin-bottom:8px">{heading}</h2>
              <p>Hi {WebUtility.HtmlEncode(user.FullName)},</p>
              <p>{intro}</p>
              <p style="margin:24px 0">
                <a href="{WebUtility.HtmlEncode(link)}"
                   style="background:#1c1917;color:#ffffff;padding:12px 20px;border-radius:8px;text-decoration:none;font-weight:600">
                  {button}
                </a>
              </p>
              <p style="color:#6b645b;font-size:13px">{footnote}</p>
            </div>
            """;

        return emailSender.SendAsync(new EmailMessage(user.Email, user.FullName, subject, text, html), cancellationToken);
    }

    private static string BuildLink(string pageUrl, Guid userId, string token)
    {
        var separator = pageUrl.Contains('?') ? '&' : '?';

        return $"{pageUrl}{separator}userId={userId}&token={Uri.EscapeDataString(token)}";
    }
}
