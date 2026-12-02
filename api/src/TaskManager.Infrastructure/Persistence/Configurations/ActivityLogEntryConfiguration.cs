using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TaskManager.Domain.Entities;

namespace TaskManager.Infrastructure.Persistence.Configurations;

internal sealed class ActivityLogEntryConfiguration : IEntityTypeConfiguration<ActivityLogEntry>
{
    public void Configure(EntityTypeBuilder<ActivityLogEntry> builder)
    {
        builder.ToTable("activity_log");

        builder.HasKey(entry => entry.Id);
        builder.Property(entry => entry.Id).HasColumnName("id").ValueGeneratedNever();

        builder.Property(entry => entry.OccurredAt).HasColumnName("occurred_at");

        builder.Property(entry => entry.Action)
            .HasColumnName("action")
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.Property(entry => entry.EntityType)
            .HasColumnName("entity_type")
            .HasMaxLength(ActivityLogEntry.EntityTypeMaxLength)
            .IsRequired();

        // Plain ids, no foreign keys: the log must keep its entries when the task or user is deleted.
        builder.Property(entry => entry.EntityId).HasColumnName("entity_id");
        builder.Property(entry => entry.ActorId).HasColumnName("actor_id");

        builder.Property(entry => entry.Summary)
            .HasColumnName("summary")
            .HasMaxLength(ActivityLogEntry.SummaryMaxLength)
            .IsRequired();

        builder.Property(entry => entry.Changes).HasColumnName("changes").HasMaxLength(ActivityLogEntry.ChangesMaxLength);

        builder.Property(entry => entry.ActorName)
            .HasColumnName("actor_name")
            .HasMaxLength(ActivityLogEntry.ActorNameMaxLength);

        builder.Property(entry => entry.IpAddress)
            .HasColumnName("ip_address")
            .HasMaxLength(ActivityLogEntry.IpAddressMaxLength);

        builder.Property(entry => entry.UserAgent)
            .HasColumnName("user_agent")
            .HasMaxLength(ActivityLogEntry.UserAgentMaxLength);

        builder.Property(entry => entry.Browser)
            .HasColumnName("browser")
            .HasMaxLength(ActivityLogEntry.ClientLabelMaxLength);

        builder.Property(entry => entry.OperatingSystem)
            .HasColumnName("operating_system")
            .HasMaxLength(ActivityLogEntry.ClientLabelMaxLength);

        builder.Property(entry => entry.DeviceType)
            .HasColumnName("device_type")
            .HasMaxLength(ActivityLogEntry.DeviceTypeMaxLength);

        builder.Property(entry => entry.CountryCode).HasColumnName("country_code").HasMaxLength(2);

        // The log is always read newest first.
        builder.HasIndex(entry => entry.OccurredAt).IsDescending();
    }
}
