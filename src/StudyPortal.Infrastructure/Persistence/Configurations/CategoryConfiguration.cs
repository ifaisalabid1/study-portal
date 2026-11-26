using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using StudyPortal.Domain.Taxonomy;

namespace StudyPortal.Infrastructure.Persistence.Configurations;

internal sealed class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> builder)
    {
        builder.Property(c => c.Name).HasMaxLength(Category.NameMaxLength).IsRequired();
        builder.Property(c => c.Path).HasMaxLength(Category.PathMaxLength).IsRequired();
        builder.Property(c => c.SeoTitle).HasMaxLength(Category.SeoTitleMaxLength);
        builder.Property(c => c.SeoDescription).HasMaxLength(Category.SeoDescriptionMaxLength);

        builder.HasOne(c => c.Parent)
            .WithMany(c => c.Children)
            .HasForeignKey(c => c.ParentId)
            .OnDelete(DeleteBehavior.Restrict); // never delete a whole subtree by accident

        // The URL lookup: one row per path.
        builder.HasIndex(c => c.Path).IsUnique();

        // No two siblings with the same slug. Also serves "children of X" queries.
        builder.HasIndex(c => new { c.ParentId, c.Slug }).IsUnique();
    }
}
