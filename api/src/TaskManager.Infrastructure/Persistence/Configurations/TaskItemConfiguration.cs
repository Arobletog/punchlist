using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TaskManager.Domain.Entities;

namespace TaskManager.Infrastructure.Persistence.Configurations;

internal sealed class TaskItemConfiguration : IEntityTypeConfiguration<TaskItem>
{
    private const int StatusMaxLength = 20;

    public void Configure(EntityTypeBuilder<TaskItem> builder)
    {
        builder.ToTable("tasks");

        builder.HasKey(task => task.Id);
        builder.Property(task => task.Id).HasColumnName("id").ValueGeneratedNever();

        builder.Property(task => task.Title).HasColumnName("title").HasMaxLength(TaskItem.TitleMaxLength).IsRequired();

        builder.Property(task => task.Description)
            .HasColumnName("description")
            .HasMaxLength(TaskItem.DescriptionMaxLength);

        // Stored as text so the data stays readable and reordering the enum cannot corrupt it.
        builder.Property(task => task.Status)
            .HasColumnName("status")
            .HasConversion<string>()
            .HasMaxLength(StatusMaxLength);

        builder.Property(task => task.DueDate).HasColumnName("due_date");
        builder.Property(task => task.OwnerId).HasColumnName("owner_id");
        builder.ConfigureAuditColumns();

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(task => task.OwnerId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(task => new { task.OwnerId, task.Status });
    }
}
