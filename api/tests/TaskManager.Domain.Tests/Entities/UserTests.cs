using Shouldly;
using TaskManager.Domain.Common;
using TaskManager.Domain.Entities;
using TaskManager.Domain.Enums;

namespace TaskManager.Domain.Tests.Entities;

public class UserTests
{
    private const string TokenHash = "token-hash";
    private static readonly DateTime Now = new(2026, 1, 15, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Create_WithValidData_NormalizesEmailAndTrimsName()
    {
        var user = User.Create("  Jane.Doe@Example.COM ", "  Jane Doe ", "hash");

        user.Id.ShouldNotBe(Guid.Empty);
        user.Email.ShouldBe("jane.doe@example.com");
        user.FullName.ShouldBe("Jane Doe");
        user.PasswordHash.ShouldBe("hash");
    }

    [Fact]
    public void Create_ByDefault_IsARegularUserWithUnconfirmedEmailAndNoPhoto()
    {
        var user = NewUser();

        user.Role.ShouldBe(UserRole.User);
        user.IsAdmin.ShouldBeFalse();
        user.IsEmailConfirmed.ShouldBeFalse();
        user.PhotoKey.ShouldBeNull();
    }

    [Fact]
    public void Create_WithAdminRole_IsAdmin()
    {
        User.Create("admin@example.com", "Admin", "hash", UserRole.Admin).IsAdmin.ShouldBeTrue();
    }

    [Fact]
    public void Create_WithUndefinedRole_Throws()
    {
        Should.Throw<DomainException>(() => User.Create("jane@example.com", "Jane Doe", "hash", (UserRole)42));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithBlankEmail_Throws(string email)
    {
        Should.Throw<DomainException>(() => User.Create(email, "Jane Doe", "hash"));
    }

    [Fact]
    public void Create_WithEmailTooLong_Throws()
    {
        var email = new string('a', User.EmailMaxLength) + "@example.com";

        Should.Throw<DomainException>(() => User.Create(email, "Jane Doe", "hash"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithBlankFullName_Throws(string fullName)
    {
        Should.Throw<DomainException>(() => User.Create("jane@example.com", fullName, "hash"));
    }

    [Fact]
    public void Create_WithFullNameTooLong_Throws()
    {
        var fullName = new string('a', User.FullNameMaxLength + 1);

        Should.Throw<DomainException>(() => User.Create("jane@example.com", fullName, "hash"));
    }

    [Fact]
    public void Create_WithBlankPasswordHash_Throws()
    {
        Should.Throw<DomainException>(() => User.Create("jane@example.com", "Jane Doe", " "));
    }

    [Fact]
    public void Rename_TrimsAndValidatesTheName()
    {
        var user = NewUser();

        user.Rename("  Jane Smith ");

        user.FullName.ShouldBe("Jane Smith");
        Should.Throw<DomainException>(() => user.Rename(" "));
    }

    [Fact]
    public void ChangePassword_ReplacesTheHash_AndRejectsABlankOne()
    {
        var user = NewUser();

        user.ChangePassword("new-hash");

        user.PasswordHash.ShouldBe("new-hash");
        Should.Throw<DomainException>(() => user.ChangePassword(""));
    }

    [Fact]
    public void ConfirmEmail_WithTheIssuedTokenBeforeItExpires_ConfirmsAndClearsTheToken()
    {
        var user = NewUser();
        user.IssueEmailConfirmationToken(TokenHash, Now.AddHours(24));

        var confirmed = user.ConfirmEmail(TokenHash, Now.AddHours(1));

        confirmed.ShouldBeTrue();
        user.IsEmailConfirmed.ShouldBeTrue();
        user.EmailConfirmedAt.ShouldBe(Now.AddHours(1));
        user.EmailConfirmationTokenHash.ShouldBeNull();
        user.EmailConfirmationTokenExpiresAt.ShouldBeNull();
    }

    [Fact]
    public void ConfirmEmail_WithAnotherToken_IsRejected()
    {
        var user = NewUser();
        user.IssueEmailConfirmationToken(TokenHash, Now.AddHours(24));

        user.ConfirmEmail("another-hash", Now).ShouldBeFalse();

        user.IsEmailConfirmed.ShouldBeFalse();
    }

    [Fact]
    public void ConfirmEmail_AfterTheTokenExpired_IsRejected()
    {
        var user = NewUser();
        user.IssueEmailConfirmationToken(TokenHash, Now.AddHours(24));

        user.ConfirmEmail(TokenHash, Now.AddHours(24)).ShouldBeFalse();

        user.IsEmailConfirmed.ShouldBeFalse();
    }

    [Fact]
    public void ConfirmEmail_WhenNoTokenWasIssued_IsRejected()
    {
        NewUser().ConfirmEmail(TokenHash, Now).ShouldBeFalse();
    }

    [Fact]
    public void ConfirmEmail_WhenAlreadyConfirmed_SucceedsAndKeepsTheOriginalDate()
    {
        var user = NewUser();
        user.MarkEmailConfirmed(Now);

        user.ConfirmEmail("any-hash", Now.AddDays(3)).ShouldBeTrue();

        user.EmailConfirmedAt.ShouldBe(Now);
    }

    [Fact]
    public void IssueEmailConfirmationToken_ReplacesAnEarlierToken()
    {
        var user = NewUser();
        user.IssueEmailConfirmationToken("first", Now.AddHours(24));

        user.IssueEmailConfirmationToken("second", Now.AddHours(48));

        user.ConfirmEmail("first", Now).ShouldBeFalse();
        user.ConfirmEmail("second", Now).ShouldBeTrue();
    }

    [Fact]
    public void IssueEmailConfirmationToken_WhenAlreadyConfirmed_Throws()
    {
        var user = NewUser();
        user.MarkEmailConfirmed(Now);

        Should.Throw<DomainException>(() => user.IssueEmailConfirmationToken(TokenHash, Now.AddHours(24)));
    }

    [Fact]
    public void ChangeEmail_ToADifferentAddress_RequiresConfirmationAgain()
    {
        var user = NewUser();
        user.MarkEmailConfirmed(Now);

        var changed = user.ChangeEmail(" New@Example.com ");

        changed.ShouldBeTrue();
        user.Email.ShouldBe("new@example.com");
        user.IsEmailConfirmed.ShouldBeFalse();
    }

    [Fact]
    public void ChangeEmail_ToTheSameAddressInAnotherCasing_ChangesNothing()
    {
        var user = NewUser();
        user.MarkEmailConfirmed(Now);

        var changed = user.ChangeEmail("JANE@example.com");

        changed.ShouldBeFalse();
        user.IsEmailConfirmed.ShouldBeTrue();
    }

    [Fact]
    public void ResetPassword_WithTheIssuedTokenBeforeItExpires_SetsThePasswordAndUsesUpTheToken()
    {
        var user = NewUser();
        user.IssuePasswordResetToken(TokenHash, Now.AddHours(1));

        user.ResetPassword(TokenHash, "new-hash", Now.AddMinutes(10)).ShouldBeTrue();

        user.PasswordHash.ShouldBe("new-hash");
        user.PasswordResetTokenHash.ShouldBeNull();
        user.PasswordResetTokenExpiresAt.ShouldBeNull();
        user.ResetPassword(TokenHash, "another-hash", Now.AddMinutes(11)).ShouldBeFalse();
        user.PasswordHash.ShouldBe("new-hash");
    }

    [Fact]
    public void ResetPassword_WithAnotherToken_OrAfterExpiry_OrWithoutARequest_ChangesNothing()
    {
        var user = NewUser();
        user.ResetPassword(TokenHash, "new-hash", Now).ShouldBeFalse();

        user.IssuePasswordResetToken(TokenHash, Now.AddHours(1));
        user.ResetPassword("another-hash", "new-hash", Now).ShouldBeFalse();
        user.ResetPassword(TokenHash, "new-hash", Now.AddHours(1)).ShouldBeFalse();

        user.PasswordHash.ShouldBe("hash");
    }

    [Fact]
    public void ResetPassword_ConfirmsTheEmail_BecauseTheLinkWasReadFromThatMailbox()
    {
        var user = NewUser();
        user.IssuePasswordResetToken(TokenHash, Now.AddHours(1));

        user.ResetPassword(TokenHash, "new-hash", Now);

        user.IsEmailConfirmed.ShouldBeTrue();
    }

    [Fact]
    public void IssuePasswordResetToken_ReplacesAnEarlierOne()
    {
        var user = NewUser();
        user.IssuePasswordResetToken("first", Now.AddHours(1));

        user.IssuePasswordResetToken("second", Now.AddHours(1));

        user.ResetPassword("first", "new-hash", Now).ShouldBeFalse();
        user.ResetPassword("second", "new-hash", Now).ShouldBeTrue();
    }

    [Fact]
    public void ChangePassword_CancelsAPendingResetLink()
    {
        var user = NewUser();
        user.IssuePasswordResetToken(TokenHash, Now.AddHours(1));

        user.ChangePassword("set-by-an-administrator");

        user.ResetPassword(TokenHash, "attackers-choice", Now).ShouldBeFalse();
        user.PasswordHash.ShouldBe("set-by-an-administrator");
    }

    [Fact]
    public void SetPhoto_ThenRemovePhoto_TracksTheStorageKey()
    {
        var user = NewUser();

        user.SetPhoto("users/1/photo.jpg");
        user.PhotoKey.ShouldBe("users/1/photo.jpg");

        user.RemovePhoto();
        user.PhotoKey.ShouldBeNull();
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void SetPhoto_WithBlankKey_Throws(string key)
    {
        Should.Throw<DomainException>(() => NewUser().SetPhoto(key));
    }

    [Fact]
    public void SetPhoto_WithKeyTooLong_Throws()
    {
        Should.Throw<DomainException>(() => NewUser().SetPhoto(new string('k', User.PhotoKeyMaxLength + 1)));
    }

    private static User NewUser() => User.Create("jane@example.com", "Jane Doe", "hash");

    [Fact]
    public void ChangeEmail_CancelsAPendingPasswordReset_BecauseThatLinkWentToTheOldAddress()
    {
        var user = NewUser();
        user.IssuePasswordResetToken(TokenHash, Now.AddHours(1));

        user.ChangeEmail("new@example.com");

        user.CanResetPasswordWith(TokenHash, Now).ShouldBeFalse();
        user.ResetPassword(TokenHash, "new-hash", Now).ShouldBeFalse();
        user.IsEmailConfirmed.ShouldBeFalse();
    }
}
