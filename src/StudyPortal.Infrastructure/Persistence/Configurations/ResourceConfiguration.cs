using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using StudyPortal.Domain.Content;

namespace StudyPortal.Infrastructure.Persistence.Configurations;

internal sealed class ResourceConfiguration : IEntityTypeConfiguration<Resource>
{
    public void Configure(EntityTypeBuilder<Resource> builder)
    {
        builder.Property(r => r.Title).HasMaxLength(Resource.TitleMaxLength).IsRequired();
        builder.Property(r => r.Language).HasMaxLength(Resource.LanguageMaxLength).IsRequired();
        builder.Property(r => r.SeoTitle).HasMaxLength(Resource.SeoTitleMaxLength);
        builder.Property(r => r.SeoDescription).HasMaxLength(Resource.SeoDescriptionMaxLength);

        builder.HasOne(r => r.Category)
            .WithMany()
            .HasForeignKey(r => r.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(r => r.ResourceType)
            .WithMany()
            .HasForeignKey(r => r.ResourceTypeId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(r => r.Files)
            .WithOne()
            .HasForeignKey(f => f.ResourceId)
            .OnDelete(DeleteBehavior.Cascade);

        // URL uniqueness: /{category}/{type}/{slug}. Also serves listing pages
        // (WHERE CategoryId = ? AND ResourceTypeId = ?).
        builder.HasIndex(r => new { r.CategoryId, r.ResourceTypeId, r.Slug }).IsUnique();

        // Sitemaps and "latest" lists.
        builder.HasIndex(r => new { r.Status, r.PublishedAt });
    }
}