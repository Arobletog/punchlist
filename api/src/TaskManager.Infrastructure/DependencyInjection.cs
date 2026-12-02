using MaxMind.GeoIP2;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TaskManager.Application.Abstractions;
using TaskManager.Infrastructure.Activity;
using TaskManager.Infrastructure.Email;
using TaskManager.Infrastructure.Email.Interfaces;
using TaskManager.Infrastructure.Persistence;
using TaskManager.Infrastructure.Persistence.Repositories;
using TaskManager.Infrastructure.Security;
using TaskManager.Infrastructure.Storage;
using TaskManager.Infrastructure.Storage.Interfaces;
using TaskManager.Infrastructure.Time;

namespace TaskManager.Infrastructure;

public static class DependencyInjection
{
    public const string ConnectionStringName = "Database";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(
                configuration.GetConnectionString(ConnectionStringName)
                ?? throw new InvalidOperationException(
                    $"The connection string '{ConnectionStringName}' is not configured.")));

        services.AddScoped<ITaskRepository, TaskRepository>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IActivityLogRepository, ActivityLogRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<DatabaseSeeder>();

        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddSingleton<IJwtTokenGenerator, JwtTokenGenerator>();
        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        services.AddSingleton<ISecureTokenGenerator, SecureTokenGenerator>();
        services.AddSingleton<IDateTimeProvider, SystemDateTimeProvider>();

        services.AddActivityLog(configuration);
        services.AddEmail(configuration);
        services.AddFileStorage(configuration);

        return services;
    }

    private static void AddActivityLog(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton(TrackedEntities.Configure());
        services.AddSingleton<ActivityRecorder>();

        services.Configure<GeoIpOptions>(configuration.GetSection(GeoIpOptions.SectionName));
        services.AddSingleton<IIpCountryLookup>(provider =>
        {
            var path = provider.GetRequiredService<IOptions<GeoIpOptions>>().Value.DatabasePath;

            if (string.IsNullOrWhiteSpace(path))
            {
                return new NoCountryLookup();
            }

            if (!File.Exists(path))
            {
                provider.GetRequiredService<ILogger<MaxMindCountryLookup>>()
                    .LogWarning("The country database {Path} was not found; countries will not be looked up.", path);

                return new NoCountryLookup();
            }

            return new MaxMindCountryLookup(
                new DatabaseReader(path), provider.GetRequiredService<ILogger<MaxMindCountryLookup>>());
        });
    }

    private static void AddEmail(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<EmailOptions>()
            .Bind(configuration.GetSection(EmailOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddSingleton<IEmailSender, SmtpEmailSender>();
        services.AddSingleton<IAccountEmailSender, AccountEmailSender>();
    }

    private static void AddFileStorage(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<StorageOptions>(configuration.GetSection(StorageOptions.SectionName));

        // The factory picks the provider; everything else depends only on IFileStorage. The cloud
        // clients are thread-safe and meant to be reused, hence one storage for the whole application.
        services.AddSingleton<IFileStorageFactory, FileStorageFactory>();
        services.AddSingleton<IFileStorage>(provider => provider.GetRequiredService<IFileStorageFactory>().Create());
        services.AddSingleton<StorageInitializer>();
    }
}
