using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TaskManager.Application.Abstractions;
using TaskManager.Application.Activity;
using TaskManager.Domain.Entities;
using TaskManager.Infrastructure.Activity;
using TaskManager.Infrastructure.Persistence;

namespace TaskManager.Infrastructure.Tests.Persistence;

/// <summary>
/// A throw-away relational database (SQLite in memory) so the data layer is tested against real SQL,
/// constraints and indexes without needing a running PostgreSQL server.
/// </summary>
public sealed class SqliteDatabase : IDisposable
{
    public static readonly DateTime Now = new(2026, 1, 15, 10, 0, 0, DateTimeKind.Utc);

    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly DbContextOptions<AppDbContext> _options;

    public SqliteDatabase()
    {
        _connection.Open();
        _options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options;

        using var context = CreateContext();
        context.Database.EnsureCreated();
    }

    /// <summary>The time the contexts stamp records with. Tests move it forward.</summary>
    public TestClock Clock { get; } = new(Now);

    /// <summary>The user the contexts consider signed in. Anonymous until a test signs someone in.</summary>
    public TestCurrentUser CurrentUser { get; } = new();

    /// <summary>
    /// Each call returns a fresh context, so reads never hit entities cached by the context that wrote them.
    /// </summary>
    public AppDbContext CreateContext() => new(_options, Clock, CurrentUser, RequestContext, Recorder);

    /// <summary>Where the contexts believe requests come from. Empty until a test says otherwise.</summary>
    public TestRequestContext RequestContext { get; } = new();

    /// <summary>The recorder the contexts use; replace it to try another tracking configuration.</summary>
    public ActivityRecorder Recorder { get; set; } = new(TrackedEntities.Configure());

    public async Task<User> AddUserAsync(string email = "jane@example.com")
    {
        var user = User.Create(email, "Jane Doe", "hashed");

        await using var context = CreateContext();
        context.Users.Add(user);
        await context.SaveChangesAsync();

        return user;
    }

    public void Dispose() => _connection.Dispose();
}

public sealed class TestClock(DateTime now) : IDateTimeProvider
{
    public DateTime UtcNow { get; private set; } = now;

    public void Advance(TimeSpan by) => UtcNow = UtcNow.Add(by);
}

public sealed class TestRequestContext : IRequestContext
{
    public ClientInfo Client { get; set; } = ClientInfo.None;
}

public sealed class TestCurrentUser : ICurrentUser
{
    public Guid? UserIdOrNull { get; set; }

    public Guid UserId => UserIdOrNull ?? throw new UnauthorizedAccessException();

    public string? Email { get; set; }

    public bool IsAdmin { get; set; }
}
