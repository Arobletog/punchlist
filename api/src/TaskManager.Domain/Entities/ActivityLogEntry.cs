using TaskManager.Domain.Common;
using TaskManager.Domain.Enums;

namespace TaskManager.Domain.Entities;

/// <summary>
/// Where an action came from: the network address and the software that made the request.
/// Every part is optional, because not every action comes from a browser (seeding, background work).
/// </summary>
/// <param name="IpAddress">The caller's address, after trusted proxies have been accounted for.</param>
/// <param name="UserAgent">The raw User-Agent header, kept so it can be re-read when the parser improves.</param>
/// <param name="Browser">For example "Chrome 131".</param>
/// <param name="OperatingSystem">For example "Windows 10/11".</param>
/// <param name="DeviceType">Desktop, Mobile, Tablet, Bot or Other.</param>
/// <param name="CountryCode">ISO 3166-1 alpha-2, upper case, when it could be determined.</param>
public sealed record ActivityClient(
    string? IpAddress,
    string? UserAgent,
    string? Browser,
    string? OperatingSystem,
    string? DeviceType,
    string? CountryCode)
{
    public static readonly ActivityClient Unknown = new(null, null, null, null, null, null);
}

/// <summary>
/// One line of the activity log: who did what to which record, when, and from where. Entries are
/// written once and never changed. They describe a record by name and list which fields changed,
/// but never hold the values themselves, so the log cannot leak a password hash or someone's task
/// contents. Nothing here knows about tasks or users: any kind of record can be logged.
/// </summary>
public sealed class ActivityLogEntry
{
    public const int EntityTypeMaxLength = 50;
    public const int SummaryMaxLength = 200;
    public const int ChangesMaxLength = 300;
    public const int ActorNameMaxLength = 256;
    public const int IpAddressMaxLength = 45;
    public const int UserAgentMaxLength = 512;
    public const int ClientLabelMaxLength = 60;
    public const int DeviceTypeMaxLength = 20;

    // Required by EF Core.
    private ActivityLogEntry()
    {
    }

    public Guid Id { get; private set; }
    public DateTime OccurredAt { get; private set; }
    public ActivityAction Action { get; private set; }

    /// <summary>Kind of record the action was about, e.g. "Task" or "User".</summary>
    public string EntityType { get; private set; } = string.Empty;

    public Guid? EntityId { get; private set; }

    /// <summary>What identifies the record to a person: a task's title, a user's email.</summary>
    public string Summary { get; private set; } = string.Empty;

    /// <summary>For updates: the fields that changed, e.g. "title, status". Null otherwise.</summary>
    public string? Changes { get; private set; }

    /// <summary>Who did it; null when nobody was signed in (registration, seeding).</summary>
    public Guid? ActorId { get; private set; }

    /// <summary>The actor's user name at the time, kept so the entry still reads well after the user is deleted.</summary>
    public string? ActorName { get; private set; }

    public string? IpAddress { get; private set; }
    public string? UserAgent { get; private set; }
    public string? Browser { get; private set; }
    public string? OperatingSystem { get; private set; }
    public string? DeviceType { get; private set; }
    public string? CountryCode { get; private set; }

    public static ActivityLogEntry Create(
        ActivityAction action,
        string entityType,
        Guid? entityId,
        string summary,
        string? changes,
        Guid? actorId,
        string? actorName,
        DateTime occurredAtUtc,
        ActivityClient? client = null)
    {
        if (!Enum.IsDefined(action))
        {
            throw new DomainException("Unknown activity action.");
        }

        if (string.IsNullOrWhiteSpace(entityType))
        {
            throw new DomainException("The activity must say what kind of record it is about.");
        }

        client ??= ActivityClient.Unknown;

        return new ActivityLogEntry
        {
            Id = Guid.NewGuid(),
            Action = action,
            EntityType = Fit(entityType, EntityTypeMaxLength)!,
            EntityId = entityId,
            Summary = Fit(summary, SummaryMaxLength) ?? string.Empty,
            Changes = Fit(changes, ChangesMaxLength),
            ActorId = actorId,
            ActorName = Fit(actorName, ActorNameMaxLength),
            OccurredAt = occurredAtUtc,
            IpAddress = Fit(client.IpAddress, IpAddressMaxLength),
            UserAgent = Fit(client.UserAgent, UserAgentMaxLength),
            Browser = Fit(client.Browser, ClientLabelMaxLength),
            OperatingSystem = Fit(client.OperatingSystem, ClientLabelMaxLength),
            DeviceType = Fit(client.DeviceType, DeviceTypeMaxLength),
            CountryCode = NormalizeCountry(client.CountryCode)
        };
    }

    /// <summary>A sign-in changes no record, so it is logged explicitly; the user is their own actor.</summary>
    public static ActivityLogEntry SignedIn(
        Guid userId,
        string userName,
        DateTime occurredAtUtc,
        ActivityClient? client = null) =>
        Create(ActivityAction.SignedIn, "User", userId, userName, null, userId, userName, occurredAtUtc, client);

    // A log entry must never fail to be written because a title or a header happened to be long.
    private static string? Fit(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();

        return trimmed.Length <= maxLength ? trimmed : trimmed[..(maxLength - 1)] + "…";
    }

    private static string? NormalizeCountry(string? code)
    {
        var trimmed = code?.Trim();

        return trimmed is { Length: 2 } && trimmed.All(char.IsAsciiLetter) ? trimmed.ToUpperInvariant() : null;
    }
}
