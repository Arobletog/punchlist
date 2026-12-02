using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TaskManager.Domain.Common;

namespace TaskManager.Infrastructure.Persistence.Configurations;

internal static class AuditConfiguration
{
    /// <summary>
    /// Maps the audit columns identically on every auditable table. The "by" columns are plain ids
    /// without a foreign key on purpose: the audit trail must survive the deletion of that user.
    /// </summary>
    public static void ConfigureAuditColumns<TEntity>(this EntityTypeBuilder<TEntity> builder)
        where TEntity : AuditableEntity
    {
        builder.Property(entity => entity.CreatedAt).HasColumnName("created_at");
        builder.Property(entity => entity.CreatedBy).HasColumnName("created_by");
        builder.Property(entity => entity.ModifiedAt).HasColumnName("modified_at");
        builder.Property(entity => entity.ModifiedBy).HasColumnName("modified_by");
    }
}
