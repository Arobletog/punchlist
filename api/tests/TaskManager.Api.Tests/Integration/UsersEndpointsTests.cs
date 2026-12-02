using System.Net;
using System.Net.Http.Headers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using TaskManager.Application.Features.Auth.Models;
using TaskManager.Application.Features.Tasks.Models;
using TaskManager.Application.Features.Users;
using TaskManager.Application.Features.Users.Models;
using TaskManager.Domain.Entities;
using TaskManager.Domain.Enums;
using TaskManager.Infrastructure.Persistence;

namespace TaskManager.Api.Tests.Integration;

public sealed class UsersEndpointsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4, 5];

    [Fact]
    public async Task Administrator_CanCreateListUpdateAndDeleteUsers()
    {
        var admin = await factory.CreateAdminClientAsync();
        var email = $"managed-{Guid.NewGuid():N}@example.com";

        // Create
        var createResponse = await admin.Client.PostAsJsonAsync(
            "/api/users", new CreateUserRequest(email, "Managed User", ApiFactory.Password, UserRole.User), ApiFactory.Json, TestContext.Current.CancellationToken);
        createResponse.StatusCode.ShouldBe(HttpStatusCode.Created);
        var created = await ReadUserAsync(createResponse);
        createResponse.Headers.Location!.AbsolutePath.ShouldBe($"/api/users/{created.Id}");
        created.IsEmailConfirmed.ShouldBeFalse();
        factory.Emails.SentTo(email).ShouldHaveSingleItem();

        // List and read
        var all = await admin.Client.GetFromJsonAsync<List<UserDto>>("/api/users", ApiFactory.Json, TestContext.Current.CancellationToken);
        all!.ShouldContain(user => user.Id == created.Id);
        var fetched = await admin.Client.GetFromJsonAsync<UserDto>($"/api/users/{created.Id}", ApiFactory.Json, TestContext.Current.CancellationToken);
        fetched!.Email.ShouldBe(email);

        // Update
        var updateResponse = await admin.Client.PutAsJsonAsync(
            $"/api/users/{created.Id}",
            new UpdateUserRequest(email, "Renamed User", UserRole.Admin, null),
            ApiFactory.Json, TestContext.Current.CancellationToken);
        updateResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        var updated = await ReadUserAsync(updateResponse);
        updated.FullName.ShouldBe("Renamed User");
        updated.Role.ShouldBe(UserRole.Admin);

        // Delete
        (await admin.Client.DeleteAsync($"/api/users/{created.Id}", TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await admin.Client.GetAsync($"/api/users/{created.Id}", TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task UserCreatedByAnAdministrator_MustConfirmTheirEmailBeforeSigningIn()
    {
        var admin = await factory.CreateAdminClientAsync();
        var anonymous = factory.CreateClient();
        var email = $"invited-{Guid.NewGuid():N}@example.com";
        (await admin.Client.PostAsJsonAsync(
            "/api/users", new CreateUserRequest(email, "Invited User", ApiFactory.Password, UserRole.User), ApiFactory.Json, TestContext.Current.CancellationToken))
            .EnsureSuccessStatusCode();
        var login = new LoginRequest(email, ApiFactory.Password);

        (await anonymous.PostAsJsonAsync("/api/auth/login", login, TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        (await anonymous.PostAsJsonAsync("/api/auth/confirm-email", factory.Emails.ConfirmationRequestFor(email), TestContext.Current.CancellationToken))
            .EnsureSuccessStatusCode();

        (await anonymous.PostAsJsonAsync("/api/auth/login", login, TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ChangingAUsersEmail_LocksThemOutUntilTheNewAddressIsConfirmed()
    {
        var admin = await factory.CreateAdminClientAsync();
        var user = await factory.CreateAuthenticatedClientAsync();
        var newEmail = $"moved-{Guid.NewGuid():N}@example.com";
        var anonymous = factory.CreateClient();

        var response = await admin.Client.PutAsJsonAsync(
            $"/api/users/{user.Id}", new UpdateUserRequest(newEmail, "Test User", UserRole.User, null), ApiFactory.Json, TestContext.Current.CancellationToken);

        (await ReadUserAsync(response)).IsEmailConfirmed.ShouldBeFalse();
        var login = new LoginRequest(newEmail, ApiFactory.Password);
        (await anonymous.PostAsJsonAsync("/api/auth/login", login, TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        (await anonymous.PostAsJsonAsync("/api/auth/confirm-email", factory.Emails.ConfirmationRequestFor(newEmail), TestContext.Current.CancellationToken))
            .EnsureSuccessStatusCode();
        (await anonymous.PostAsJsonAsync("/api/auth/login", login, TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task RegularUser_CannotReachUserManagement()
    {
        var user = await factory.CreateAuthenticatedClientAsync();
        var other = await factory.CreateAuthenticatedClientAsync();
        var create = new CreateUserRequest("x@example.com", "X", ApiFactory.Password, UserRole.Admin);
        var update = new UpdateUserRequest(other.Email, "Hacked", UserRole.User, null);

        (await user.Client.GetAsync("/api/users", TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await user.Client.GetAsync($"/api/users/{other.Id}", TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await user.Client.PostAsJsonAsync("/api/users", create, ApiFactory.Json, TestContext.Current.CancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await user.Client.PutAsJsonAsync($"/api/users/{other.Id}", update, ApiFactory.Json, TestContext.Current.CancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await user.Client.DeleteAsync($"/api/users/{other.Id}", TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        // Nothing happened to the other account.
        (await other.Client.GetFromJsonAsync<UserDto>("/api/users/me", ApiFactory.Json, TestContext.Current.CancellationToken))!.FullName.ShouldBe("Test User");
    }

    [Fact]
    public async Task RegularUser_CannotPromoteThemselvesThroughTheirProfile()
    {
        var user = await factory.CreateAuthenticatedClientAsync();

        var response = await user.Client.PutAsJsonAsync("/api/users/me", new { fullName = "Sneaky", role = "Admin" }, TestContext.Current.CancellationToken);

        var profile = await ReadUserAsync(response);
        profile.FullName.ShouldBe("Sneaky");
        profile.Role.ShouldBe(UserRole.User);
    }

    [Fact]
    public async Task Administrator_CannotDeleteThemselvesOrChangeTheirOwnRole()
    {
        var admin = await factory.CreateAdminClientAsync();
        var demotion = new UpdateUserRequest(admin.Email, "Test Admin", UserRole.User, null);

        (await admin.Client.DeleteAsync($"/api/users/{admin.Id}", TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await admin.Client.PutAsJsonAsync($"/api/users/{admin.Id}", demotion, ApiFactory.Json, TestContext.Current.CancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task DeletedUser_IsSignedOutAtOnce_EvenThoughTheirTokenHasNotExpired()
    {
        var admin = await factory.CreateAdminClientAsync();
        var user = await factory.CreateAuthenticatedClientAsync();
        (await admin.Client.DeleteAsync($"/api/users/{user.Id}", TestContext.Current.CancellationToken)).EnsureSuccessStatusCode();

        (await user.Client.GetAsync("/api/tasks", TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await user.Client.GetAsync("/api/users/me", TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        // Used to be a 500: the task pointed at an owner that no longer existed.
        (await user.Client.PostAsJsonAsync("/api/tasks", new CreateTaskRequest("Ghost task", null, null), TestContext.Current.CancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task RoleChanges_TakeEffectOnTheNextRequest_NotWhenTheTokenExpires()
    {
        var admin = await factory.CreateAdminClientAsync();
        var user = await factory.CreateAuthenticatedClientAsync();
        var promotion = new UpdateUserRequest(user.Email, "Test User", UserRole.Admin, null);
        var demotion = promotion with { Role = UserRole.User };

        (await user.Client.GetAsync("/api/users", TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        (await admin.Client.PutAsJsonAsync($"/api/users/{user.Id}", promotion, ApiFactory.Json, TestContext.Current.CancellationToken)).EnsureSuccessStatusCode();
        (await user.Client.GetAsync("/api/users", TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await user.Client.GetAsync("/api/activity-log", TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await admin.Client.PutAsJsonAsync($"/api/users/{user.Id}", demotion, ApiFactory.Json, TestContext.Current.CancellationToken)).EnsureSuccessStatusCode();
        (await user.Client.GetAsync("/api/users", TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await user.Client.GetAsync("/api/activity-log", TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task UserWhoseEmailWasChanged_IsSignedOutUntilTheyConfirmTheNewAddress()
    {
        var admin = await factory.CreateAdminClientAsync();
        var user = await factory.CreateAuthenticatedClientAsync();
        var newEmail = $"changed-{Guid.NewGuid():N}@example.com";

        (await admin.Client.PutAsJsonAsync(
            $"/api/users/{user.Id}", new UpdateUserRequest(newEmail, "Test User", UserRole.User, null), ApiFactory.Json, TestContext.Current.CancellationToken))
            .EnsureSuccessStatusCode();

        (await user.Client.GetAsync("/api/tasks", TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task DeletingAUser_RemovesTheirTasksAndPhoto()
    {
        var admin = await factory.CreateAdminClientAsync();
        var user = await factory.CreateAuthenticatedClientAsync();
        (await user.Client.PostAsJsonAsync("/api/tasks", new CreateTaskRequest("Doomed task", null, null), TestContext.Current.CancellationToken))
            .EnsureSuccessStatusCode();
        (await user.Client.PutAsync($"/api/users/{user.Id}/photo", PhotoForm(Png), TestContext.Current.CancellationToken)).EnsureSuccessStatusCode();
        var photoKey = (await FindUserAsync(user.Id))!.PhotoKey!;
        factory.Storage.Keys.ShouldContain(photoKey);

        (await admin.Client.DeleteAsync($"/api/users/{user.Id}", TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        factory.Storage.Keys.ShouldNotContain(photoKey);
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        (await context.Tasks.AnyAsync(task => task.OwnerId == user.Id, TestContext.Current.CancellationToken)).ShouldBeFalse();
    }

    [Fact]
    public async Task Photo_CanBeUploadedViewedWithoutATokenReplacedAndRemoved()
    {
        var user = await factory.CreateAuthenticatedClientAsync();
        var anonymous = factory.CreateClient();
        var photoUrl = $"/api/users/{user.Id}/photo";

        // Upload
        var upload = await user.Client.PutAsync(photoUrl, PhotoForm(Png), TestContext.Current.CancellationToken);
        upload.StatusCode.ShouldBe(HttpStatusCode.OK);
        var firstVersion = (await ReadUserAsync(upload)).PhotoVersion;
        firstVersion.ShouldNotBeNull();

        // View, as the login page does: no bearer token.
        var view = await anonymous.GetAsync(photoUrl, TestContext.Current.CancellationToken);
        view.StatusCode.ShouldBe(HttpStatusCode.OK);
        view.Content.Headers.ContentType!.MediaType.ShouldBe("image/png");
        (await view.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken)).ShouldBe(Png);

        // Replace: a new version, and the old file is gone from the storage.
        var replace = await user.Client.PutAsync(photoUrl, PhotoForm(Png), TestContext.Current.CancellationToken);
        (await ReadUserAsync(replace)).PhotoVersion.ShouldNotBe(firstVersion);
        factory.Storage.Keys.Count(key => key.StartsWith($"users/{user.Id:N}/")).ShouldBe(1);

        // Remove
        var remove = await user.Client.DeleteAsync(photoUrl, TestContext.Current.CancellationToken);
        (await ReadUserAsync(remove)).PhotoVersion.ShouldBeNull();
        (await anonymous.GetAsync(photoUrl, TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Photo_ThatIsNotAnImage_IsRejectedEvenWhenItClaimsToBeOne()
    {
        var user = await factory.CreateAuthenticatedClientAsync();
        var disguised = PhotoForm("<html><script>alert(1)</script></html>"u8.ToArray(), "image/png", "photo.png");

        var response = await user.Client.PutAsync($"/api/users/{user.Id}/photo", disguised, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldContain("JPEG, PNG or WebP");
    }

    [Fact]
    public async Task Photo_OverTheSizeLimit_IsRejected()
    {
        var user = await factory.CreateAuthenticatedClientAsync();
        var tooLarge = new byte[PhotoRules.MaxSizeBytes + 1];
        Png.CopyTo(tooLarge, 0);

        var response = await user.Client.PutAsync($"/api/users/{user.Id}/photo", PhotoForm(tooLarge), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Photo_OfAnotherUser_CanOnlyBeChangedByAnAdministrator()
    {
        var admin = await factory.CreateAdminClientAsync();
        var owner = await factory.CreateAuthenticatedClientAsync();
        var intruder = await factory.CreateAuthenticatedClientAsync();
        var photoUrl = $"/api/users/{owner.Id}/photo";

        (await intruder.Client.PutAsync(photoUrl, PhotoForm(Png), TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await intruder.Client.DeleteAsync(photoUrl, TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await factory.CreateClient().PutAsync(photoUrl, PhotoForm(Png), TestContext.Current.CancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        (await admin.Client.PutAsync(photoUrl, PhotoForm(Png), TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task AuditFields_RecordWhoCreatedAndModifiedARecord()
    {
        var admin = await factory.CreateAdminClientAsync();
        var email = $"audited-{Guid.NewGuid():N}@example.com";
        var createResponse = await admin.Client.PostAsJsonAsync(
            "/api/users", new CreateUserRequest(email, "Audited User", ApiFactory.Password, UserRole.User), ApiFactory.Json, TestContext.Current.CancellationToken);
        var created = await ReadUserAsync(createResponse);

        var afterCreate = await FindUserAsync(created.Id);
        afterCreate!.CreatedBy.ShouldBe(admin.Id);
        afterCreate.CreatedAt.ShouldBe(DateTime.UtcNow, TimeSpan.FromMinutes(1));
        afterCreate.ModifiedAt.ShouldBeNull();

        (await admin.Client.PutAsJsonAsync(
            $"/api/users/{created.Id}", new UpdateUserRequest(email, "Audited Twice", UserRole.User, null), ApiFactory.Json, TestContext.Current.CancellationToken))
            .EnsureSuccessStatusCode();

        var afterUpdate = await FindUserAsync(created.Id);
        afterUpdate!.ModifiedBy.ShouldBe(admin.Id);
        afterUpdate.ModifiedAt.ShouldNotBeNull();
        afterUpdate.CreatedBy.ShouldBe(admin.Id);
    }

    [Fact]
    public async Task AuditFields_OfASelfRegisteredUser_HaveNoAuthor_AndTheirTasksAreStampedWithTheirId()
    {
        var user = await factory.CreateAuthenticatedClientAsync();
        var taskResponse = await user.Client.PostAsJsonAsync("/api/tasks", new CreateTaskRequest("Mine", null, null), TestContext.Current.CancellationToken);
        var task = await taskResponse.Content.ReadFromJsonAsync<TaskDto>(ApiFactory.Json, TestContext.Current.CancellationToken);

        (await FindUserAsync(user.Id))!.CreatedBy.ShouldBeNull();

        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var stored = await context.Tasks.AsNoTracking().SingleAsync(saved => saved.Id == task!.Id, TestContext.Current.CancellationToken);
        stored.CreatedBy.ShouldBe(user.Id);
        stored.ModifiedBy.ShouldBeNull();
    }

    private static MultipartFormDataContent PhotoForm(
        byte[] content,
        string contentType = "image/png",
        string fileName = "photo.png")
    {
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);

        return new MultipartFormDataContent { { file, "photo", fileName } };
    }

    private async Task<User?> FindUserAsync(Guid id)
    {
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        return await context.Users.AsNoTracking().SingleOrDefaultAsync(user => user.Id == id);
    }

    private static async Task<UserDto> ReadUserAsync(HttpResponseMessage response)
    {
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<UserDto>(ApiFactory.Json))!;
    }
}
