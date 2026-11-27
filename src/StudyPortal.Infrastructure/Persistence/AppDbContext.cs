using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;

using StudyPortal.Domain.Auditing;
using StudyPortal.Domain.Common;
using StudyPortal.Domain.Content;
using StudyPortal.Domain.Questions;
using StudyPortal.Domain.Seo;
using StudyPortal.Domain.Taxonomy;
using StudyPortal.Infrastructure.Identity;
using StudyPortal.Infrastructure.Persistence.Conventions;

namespace StudyPortal.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : IdentityDbContext<AppUser>(options)
{
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<ResourceType> ResourceTypes => Set<ResourceType>();
    public DbSet<Resource> Resources => Set<Resource>();
    public DbSet<ResourceFile> ResourceFiles => Set<ResourceFile>();
    public DbSet<Question> Questions => Set<Question>();
    public DbSet<QuestionOption> QuestionOptions => Set<QuestionOption>();
    public DbSet<Redirect> Redirects => Set<Redirect>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        // Identity's tables (AspNetUsers, AspNetUserTokens, …) must be configured first.
        base.OnModelCreating(builder);

        // Picks up every IEntityTypeConfiguration<T> in this assembly.
        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Every Slug property is stored as TEXT(100).
        configurationBuilder.Properties<Slug>()
            .HaveConversion<SlugConverter>()
            .HaveMaxLength(Slug.MaxLength);

        // SQLite stores dates as text without a kind; mark them UTC when reading.
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
    }
}
