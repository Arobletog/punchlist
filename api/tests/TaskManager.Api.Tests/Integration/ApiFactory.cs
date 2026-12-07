using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using TaskManager.Application.Abstractions;
using TaskManager.Application.Features.Auth.Models;
using TaskManager.Domain.Entities;
using TaskManager.Domain.Enums;
using TaskManager.Infrastructure.Email;
using TaskManager.Infrastructure.Email.Interfaces;
using TaskManager.Infrastructure.Persistence;

namespace TaskManager.Api.Tests.Integration;

/// <summary>
/// Hosts the real API in memory (routing, authentication, filters, DI) with its three external
/// dependencies swapped for in-process fakes: PostgreSQL becomes an in-memory SQLite database, the
/// SMTP server becomes an outbox that keeps the emails, and the cloud storage becomes a dictionary.
/// The HTTP contract is therefore tested end to end without any external service.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public const string Password = "Secret123";

    /// <summary>
    /// The address every test request appears to come from. The in-memory test server has no real
    /// connections, so without this the API would see no address at all. It is a public address
    /// (from a range reserved for documentation), like a real visitor's.
    /// </summary>
    public const string RemoteAddress = "198.51.100.20";

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    public EmailOutbox Emails { get; } = new();

    public InMemoryFileStorage Storage { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // "Testing" skips the Development-only migration and seeding against PostgreSQL.
        builder.UseEnvironment("Testing");
        builder.UseSetting("Jwt:SigningKey", "integration-test-signing-key-0123456789-abcdef");
        builder.UseSetting("Email:Host", "smtp.invalid");

        // Keep the test output to the test results: only real errors from the hosted API are shown.
        builder.UseSetting("Serilog:MinimumLevel:Default", "Error");
        builder.UseSetting("Serilog:MinimumLevel:Override:Microsoft.AspNetCore", "Error");
        builder.UseSetting("Serilog:MinimumLevel:Override:Microsoft.EntityFrameworkCore.Database.Command", "Error");

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
            services.AddDbContext<AppDbContext>(options => options.UseSqlite(_connection));

            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(Emails);

            services.RemoveAll<IFileStorage>();
            services.AddSingleton<IFileStorage>(Storage);

            services.AddSingleton<IStartupFilter>(new RemoteAddressFilter(IPAddress.Parse(RemoteAddress)));
        });
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        _connection.Open();
        var host = base.CreateHost(builder);

        using var scope = host.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.EnsureCreated();

        return host;
    }

    /// <summary>
    /// Takes a brand-new user through the real flow (register, confirm the emailed link, log in) and
    /// returns a client that sends that user's bearer token.
    /// </summary>
    public async Task<TestUser> CreateAuthenticatedClientAsync()
    {
        var client = CreateClient();
        var email = $"user-{Guid.NewGuid():N}@example.com";

        var register = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest(email, "Test User", Password));
        register.EnsureSuccessStatusCode();

        var confirm = await client.PostAsJsonAsync("/api/auth/confirm-email", Emails.ConfirmationRequestFor(email));
        confirm.EnsureSuccessStatusCode();

        return await LoginAsync(client, email);
    }

    /// <summary>
    /// Administrators cannot be self-registered, so one is inserted directly, the way the seeder does it.
    /// </summary>
    public async Task<TestUser> CreateAdminClientAsync()
    {
        var email = $"admin-{Guid.NewGuid():N}@example.com";

        using (var scope = Services.CreateScope())
        {
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var admin = User.Create(email, "Test Admin", hasher.Hash(Password), UserRole.Admin);
            admin.MarkEmailConfirmed(DateTime.UtcNow);

            context.Users.Add(admin);
            await context.SaveChangesAsync();
        }

        return await LoginAsync(CreateClient(), email);
    }

    private static async Task<TestUser> LoginAsync(HttpClient client, string email)
    {
        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, Password));
        response.EnsureSuccessStatusCode();
        var auth = await response.Content.ReadFromJsonAsync<AuthResponse>(Json);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);

        return new TestUser(client, auth.User.Id, email);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (disposing)
        {
            _connection.Dispose();
        }
    }
}

public sealed record TestUser(HttpClient Client, Guid Id, string Email);

/// <summary>Gives every request a connection address, before anything else in the pipeline runs.</summary>
internal sealed class RemoteAddressFilter(IPAddress address) : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use((context, nextMiddleware) =>
        {
            context.Connection.RemoteIpAddress = address;
            return nextMiddleware(context);
        });

        next(app);
    };
}

/// <summary>Keeps the emails the API "sends" so tests can read them like a user reads their inbox.</summary>
public sealed class EmailOutbox : IEmailSender
{
    private readonly ConcurrentQueue<EmailMessage> _messages = new();

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        _messages.Enqueue(message);
        return Task.CompletedTask;
    }

    public IReadOnlyList<EmailMessage> SentTo(string email) =>
        _messages.Where(message => message.ToAddress == email).ToList();

    /// <summary>Extracts the user id and token from the link in the latest password reset email.</summary>
    public (Guid UserId, string Token) ResetLinkFor(string email)
    {
        var request = ConfirmationRequestFor(email, "/reset-password");

        return (request.UserId, request.Token);
    }

    /// <summary>Extracts the user id and token from the link in the latest confirmation email.</summary>
    public ConfirmEmailRequest ConfirmationRequestFor(string email, string page = "/confirm-email")
    {
        var message = SentTo(email).LastOrDefault(sent => sent.TextBody.Contains(page))
            ?? throw new InvalidOperationException($"No {page} email was sent to {email}.");

        var link = message.TextBody
            .Split(['\r', '\n', ' '], StringSplitOptions.RemoveEmptyEntries)
            .Single(word => word.StartsWith("http", StringComparison.Ordinal));

        var query = HttpUtility.ParseQueryString(new Uri(link).Query);

        return new ConfirmEmailRequest(Guid.Parse(query["userId"]!), query["token"]!);
    }
}

public sealed class InMemoryFileStorage : IFileStorage
{
    private readonly ConcurrentDictionary<string, (byte[] Content, string ContentType)> _files = new();

    public IReadOnlyCollection<string> Keys => _files.Keys.ToList();

    public async Task UploadAsync(string key, Stream content, string contentType, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, cancellationToken);
        _files[key] = (buffer.ToArray(), contentType);
    }

    public Task<StoredFile?> OpenReadAsync(string key, CancellationToken cancellationToken) =>
        Task.FromResult(_files.TryGetValue(key, out var file)
            ? new StoredFile(new MemoryStream(file.Content), file.ContentType)
            : null);

    public Task DeleteAsync(string key, CancellationToken cancellationToken)
    {
        _files.TryRemove(key, out _);
        return Task.CompletedTask;
    }
}
