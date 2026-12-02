using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TaskManager.Application.Abstractions;
using TaskManager.Domain.Entities;
using TaskManager.Domain.Enums;

namespace TaskManager.Infrastructure.Persistence;

/// <summary>
/// Applies pending migrations and inserts demo data. Intended for local/demo environments only.
/// </summary>
public sealed class DatabaseSeeder(
    AppDbContext context,
    IPasswordHasher passwordHasher,
    IDateTimeProvider clock,
    ILogger<DatabaseSeeder> logger)
{
    public const string DemoEmail = "demo@taskmanager.dev";
    public const string DemoPassword = "Demo123!";

    public async Task MigrateAndSeedAsync(CancellationToken cancellationToken = default)
    {
        await context.Database.MigrateAsync(cancellationToken);
        await SeedAsync(cancellationToken);
    }

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        if (await context.Users.AnyAsync(cancellationToken))
        {
            await EnsureDemoUserIsAdminAsync(cancellationToken);
            return;
        }

        var today = clock.Today;

        // The demo account is an administrator and already confirmed, so a reviewer can sign in
        // straight away and reach the user management screens.
        var demoUser = User.Create(DemoEmail, "Demo User", passwordHasher.Hash(DemoPassword), UserRole.Admin);
        demoUser.MarkEmailConfirmed(clock.UtcNow);

        var inProgress = TaskItem.Create(
            demoUser.Id,
            "Build the task manager API",
            "Clean Architecture, JWT authentication and unit tests for every layer.",
            today.AddDays(2));
        inProgress.ChangeStatus(TaskItemStatus.InProgress);

        var completed = TaskItem.Create(
            demoUser.Id,
            "Write the user story",
            "Describe who the user is, what they need and why.",
            today);
        completed.ChangeStatus(TaskItemStatus.Completed);

        var pending = TaskItem.Create(
            demoUser.Id,
            "Prepare the presentation",
            "Walk through the architecture, design choices and a live demo.",
            today.AddDays(7));

        var noDueDate = TaskItem.Create(demoUser.Id, "Review browser console for warnings", null, null);

        context.Users.Add(demoUser);
        context.Tasks.AddRange(inProgress, completed, pending, noDueDate);
        await context.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Seeded demo user {Email} with sample tasks.", DemoEmail);
    }

    /// <summary>
    /// A database seeded before roles existed has a demo user without the administrator role.
    /// </summary>
    private async Task EnsureDemoUserIsAdminAsync(CancellationToken cancellationToken)
    {
        var demoUser = await context.Users.FirstOrDefaultAsync(user => user.Email == DemoEmail, cancellationToken);

        if (demoUser is null || (demoUser.IsAdmin && demoUser.IsEmailConfirmed))
        {
            return;
        }

        demoUser.ChangeRole(UserRole.Admin);
        demoUser.MarkEmailConfirmed(clock.UtcNow);
        await context.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Promoted demo user {Email} to administrator.", DemoEmail);
    }
}
