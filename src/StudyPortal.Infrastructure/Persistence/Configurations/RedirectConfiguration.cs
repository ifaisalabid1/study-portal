using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using StudyPortal.Domain.Seo;

namespace StudyPortal.Infrastructure.Persistence.Configurations;

internal sealed class RedirectConfiguration : IEntityTypeConfiguration<Redirect>
{
    public void Configure(EntityTypeBuilder<Redirect> builder)
    {
        builder.Property(r => r.FromPath).HasMaxLength(Redirect.PathMaxLength).IsRequired();
        builder.Property(r => r.ToPath).HasMaxLength(Redirect.PathMaxLength);

        builder.HasIndex(r => r.FromPath).IsUnique();
        builder.HasIndex(r => r.ToPath); // find chains to collapse
    }
}
