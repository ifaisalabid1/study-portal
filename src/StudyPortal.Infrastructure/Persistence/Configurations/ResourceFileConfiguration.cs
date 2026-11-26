using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using StudyPortal.Domain.Content;

namespace StudyPortal.Infrastructure.Persistence.Configurations;

internal sealed class ResourceFileConfiguration : IEntityTypeConfiguration<ResourceFile>
{
    public void Configure(EntityTypeBuilder<ResourceFile> builder)
    {
        builder.Property(f => f.StorageKey).HasMaxLength(ResourceFile.StorageKeyMaxLength).IsRequired();
        builder.Property(f => f.FileName).HasMaxLength(ResourceFile.FileNameMaxLength).IsRequired();
        builder.Property(f => f.ContentType).HasMaxLength(ResourceFile.ContentTypeMaxLength).IsRequired();
        builder.Property(f => f.Sha256).HasMaxLength(ResourceFile.Sha256Length).IsFixedLength().IsRequired();
        builder.Property(f => f.ThumbnailKey).HasMaxLength(ResourceFile.StorageKeyMaxLength);

        builder.HasIndex(f => f.Sha256);                       // "is this PDF already uploaded?"
        builder.HasIndex(f => f.ProcessedAt);                  // the processing job's queue
    }
}
