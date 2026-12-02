using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TaskManager.Domain.Entities;
using TaskManager.Domain.Enums;

namespace TaskManager.Infrastructure.Persistence.Configurations;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("users");

        builder.HasKey(user => user.Id);
        builder.Property(user => user.Id).HasColumnName("id").ValueGeneratedNever();

        builder.Property(user => user.Email).HasColumnName("email").HasMaxLength(User.EmailMaxLength).IsRequired();
        builder.HasIndex(user => user.Email).IsUnique();

        builder.Property(user => user.FullName)
            .HasColumnName("full_name")
            .HasMaxLength(User.FullNameMaxLength)
            .IsRequired();

        builder.Property(user => user.PasswordHash).HasColumnName("password_hash").IsRequired();
        builder.ConfigureAuditColumns();

        builder.Property(user => user.Role)
            .HasColumnName("role")
            .HasConversion<string>()
            .HasMaxLength(20)
            .HasDefaultValue(UserRole.User)
            .IsRequired();

        builder.Property(user => user.EmailConfirmedAt).HasColumnName("email_confirmed_at");

        builder.Property(user => user.EmailConfirmationTokenHash)
            .HasColumnName("email_confirmation_token_hash")
            .HasMaxLength(64);

        builder.Property(user => user.EmailConfirmationTokenExpiresAt)
            .HasColumnName("email_confirmation_token_expires_at");

        builder.Property(user => user.PasswordResetTokenHash)
            .HasColumnName("password_reset_token_hash")
            .HasMaxLength(64);

        builder.Property(user => user.PasswordResetTokenExpiresAt)
            .HasColumnName("password_reset_token_expires_at");

        builder.Property(user => user.PhotoKey).HasColumnName("photo_key").HasMaxLength(User.PhotoKeyMaxLength);

        builder.Ignore(user => user.IsEmailConfirmed);
        builder.Ignore(user => user.IsAdmin);
    }
}
