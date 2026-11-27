using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

using StudyPortal.Application.Common;
using StudyPortal.Application.Content;
using StudyPortal.Application.Import;
using StudyPortal.Application.Questions;
using StudyPortal.Application.Routing;
using StudyPortal.Application.Search;
using StudyPortal.Application.Seo;
using StudyPortal.Application.Taxonomy;
using StudyPortal.Infrastructure.Content;
using StudyPortal.Infrastructure.Files;
using StudyPortal.Infrastructure.Identity;
using StudyPortal.Infrastructure.Import;
using StudyPortal.Infrastructure.Persistence;
using StudyPortal.Infrastructure.Persistence.Interceptors;
using StudyPortal.Infrastructure.Persistence.Seeding;
using StudyPortal.Infrastructure.Questions;
using StudyPortal.Infrastructure.Routing;
using StudyPortal.Infrastructure.Search;
using StudyPortal.Infrastructure.Seo;
using StudyPortal.Infrastructure.Taxonomy;

namespace StudyPortal.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Registers the database and every other Infrastructure service.</summary>
    public static IHostApplicationBuilder AddInfrastructure(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var connectionString = BuildConnectionString(builder);

        builder.Services.TryAddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<AuditableEntityInterceptor>();
        builder.Services.AddSingleton<SqlitePragmaInterceptor>();
        builder.Services.AddSingleton<AuditLogInterceptor>();

        builder.Services.AddDbContext<AppDbContext>((sp, options) =>
        {
            options.UseSqlite(connectionString)
                .AddInterceptors(
                    sp.GetRequiredService<SqlitePragmaInterceptor>(),
                    sp.GetRequiredService<AuditableEntityInterceptor>(),
                    sp.GetRequiredService<AuditLogInterceptor>()) // after AuditableEntity: timestamps are set first
                .UseSeeding((context, _) => InitialDataSeeder.Seed(context))
                .UseAsyncSeeding((context, _, ct) => InitialDataSeeder.SeedAsync(context, ct));

            if (builder.Environment.IsDevelopment())
            {
                options.EnableDetailedErrors();
            }
        });

        builder.AddStaffIdentity();
        builder.Services.AddSingleton<ITaxonomyProvider, TaxonomyProvider>();
        builder.Services.AddScoped<ICategoryEditor, CategoryEditor>();
        builder.Services.AddScoped<RedirectWriter>();
        builder.Services.AddScoped<SearchIndexWriter>();
        builder.Services.AddScoped<ISearchIndexer>(sp => sp.GetRequiredService<SearchIndexWriter>());
        builder.Services.AddScoped<ISearchQueries, SearchQueries>();
        builder.Services.AddSingleton<IRichTextSanitizer, RichTextSanitizer>();
        builder.Services.AddScoped<IResourceEditor, ResourceEditor>();
        builder.Services.AddScoped<IResourceAdminQueries, ResourceAdminQueries>();
        builder.AddFileStorage();
        builder.Services.AddScoped<IResourceFileEditor, ResourceFileEditor>();
        builder.Services.AddScoped<IQuestionEditor, QuestionEditor>();
        builder.Services.AddScoped<IQuestionAdminQueries, QuestionAdminQueries>();
        builder.Services.AddScoped<IQuestionQueries, QuestionQueries>();
        builder.Services.AddScoped<IContentQueries, ContentQueries>();
        builder.Services.AddScoped<IRedirectQueries, RedirectQueries>();
        builder.Services.AddScoped<ISitemapQueries, SitemapQueries>();
        builder.Services.AddScoped<IResourceImporter, ResourceImporter>();
        builder.Services.AddScoped<IQuestionImporter, QuestionImporter>();

        return builder;
    }

    /// <summary>
    /// Reads ConnectionStrings:Default, resolves a relative path against the content root
    /// (so `dotnet run` and `dotnet ef` always use the same file), creates the folder,
    /// and forces foreign keys on.
    /// </summary>
    private static string BuildConnectionString(IHostApplicationBuilder builder)
    {
        var raw = builder.Configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("Connection string 'ConnectionStrings:Default' is missing.");

        var csb = new SqliteConnectionStringBuilder(raw) { ForeignKeys = true };

        if (!Path.IsPathRooted(csb.DataSource))
        {
            csb.DataSource = Path.Combine(builder.Environment.ContentRootPath, csb.DataSource);
        }

        Directory.CreateDirectory(Path.GetDirectoryName(csb.DataSource)!);
        return csb.ToString();
    }
}