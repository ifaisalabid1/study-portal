using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using StudyPortal.Domain.Content;

namespace StudyPortal.Infrastructure.Persistence.Configurations;

internal sealed class ResourceTypeConfiguration : IEntityTypeConfiguration<ResourceType>
{
    public void Configure(EntityTypeBuilder<ResourceType> builder)
    {
        builder.Property(t => t.Name).HasMaxLength(ResourceType.NameMaxLength).IsRequired();
        builder.HasIndex(t => t.Slug).IsUnique();
    }
}