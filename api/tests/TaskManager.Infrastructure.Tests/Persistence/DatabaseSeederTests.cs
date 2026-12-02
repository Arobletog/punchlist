using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;
using TaskManager.Domain.Entities;
using TaskManager.Infrastructure.Persistence;
using TaskManager.Infrastructure.Security;

namespace TaskManager.Infrastructure.Tests.Persistence;

public sealed class DatabaseSeederTests : IDisposable
{
    private readonly SqliteDatabase _database = new();
    private readonly PasswordHasher _passwordHasher = new();

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task Seed_OnEmptyDatabase_CreatesDemoUserWithWorkingCredentialsAndTasks()
    {
        await SeedAsync();

        await using var context = _database.CreateContext();
        var user = await context.Users.SingleAsync(TestContext.Current.CancellationToken);
        user.Email.ShouldBe(DatabaseSeeder.DemoEmail);
        _passwordHasher.Verify(user.PasswordHash, DatabaseSeeder.DemoPassword).ShouldBeTrue();
        (await context.Tasks.CountAsync(task => task.OwnerId == user.Id, TestContext.Current.CancellationToken)).ShouldBe(4);
    }

    [Fact]
    public async Task Seed_MakesTheDemoUserAConfirmedAdministrator_SoItCanSignInAndManageUsers()
    {
        await SeedAsync();

        await using var context = _database.CreateContext();
        var user = await context.Users.SingleAsync(TestContext.Current.CancellationToken);
        user.IsAdmin.ShouldBeTrue();
        user.IsEmailConfirmed.ShouldBeTrue();
    }

    [Fact]
    public async Task Seed_WhenOtherUsersAlreadyExist_DoesNothing()
    {
        await _database.AddUserAsync("existing@example.com");

        await SeedAsync();

        await using var context = _database.CreateContext();
        (await context.Users.SingleAsync(TestContext.Current.CancellationToken)).Email.ShouldBe("existing@example.com");
        (await context.Tasks.AnyAsync(TestContext.Current.CancellationToken)).ShouldBeFalse();
    }

    [Fact]
    public async Task Seed_WhenTheDemoUserPredatesRoles_PromotesItToConfirmedAdministrator()
    {
        await using (var context = _database.CreateContext())
        {
            context.Users.Add(User.Create(DatabaseSeeder.DemoEmail, "Demo User", "hashed"));
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await SeedAsync();

        await using var verifyContext = _database.CreateContext();
        var user = await verifyContext.Users.SingleAsync(TestContext.Current.CancellationToken);
        user.IsAdmin.ShouldBeTrue();
        user.IsEmailConfirmed.ShouldBeTrue();
    }

    private async Task SeedAsync()
    {
        await using var context = _database.CreateContext();
        var seeder = new DatabaseSeeder(
            context, _passwordHasher, _database.Clock, NullLogger<DatabaseSeeder>.Instance);

        await seeder.SeedAsync();
    }
}
