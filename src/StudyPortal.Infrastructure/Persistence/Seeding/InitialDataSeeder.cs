using Microsoft.EntityFrameworkCore;

using StudyPortal.Domain.Common;
using StudyPortal.Domain.Content;
using StudyPortal.Domain.Taxonomy;

namespace StudyPortal.Infrastructure.Persistence.Seeding;

/// <summary>
/// Reference data every environment needs: resource types and the CBSE board → class → subject tree.
/// Chapters and content are added from the admin panel / bulk importer, not here.
/// Runs after migrations (UseSeeding/UseAsyncSeeding) and is safe to run repeatedly.
/// </summary>
internal static class InitialDataSeeder
{
    private static readonly (string Name, string Slug)[] ResourceTypes =
    [
        ("NCERT Solutions", "ncert-solutions"),
        ("Notes", "notes"),
        ("Worksheets", "worksheets"),
        ("Sample Papers", "sample-papers"),
        ("Previous Year Papers", "previous-year-papers"),
        ("Important Questions", "important-questions"),
        ("Syllabus", "syllabus"),
    ];

    private static readonly string[] JuniorSubjects = ["Mathematics", "Science", "Social Science", "English", "Hindi"];

    private static readonly string[] SeniorSubjects =
    [
        "Physics", "Chemistry", "Biology", "Mathematics",
        "Accountancy", "Business Studies", "Economics", "English",
    ];

    public static void Seed(DbContext context)
    {
        var db = (AppDbContext)context;

        if (!db.ResourceTypes.Any())
        {
            db.ResourceTypes.AddRange(BuildResourceTypes());
        }

        if (!db.Categories.Any())
        {
            db.Categories.Add(BuildCbseTree());
        }

        db.SaveChanges();
    }

    public static async Task SeedAsync(DbContext context, CancellationToken cancellationToken)
    {
        var db = (AppDbContext)context;

        if (!await db.ResourceTypes.AnyAsync(cancellationToken).ConfigureAwait(false))
        {
            db.ResourceTypes.AddRange(BuildResourceTypes());
        }

        if (!await db.Categories.AnyAsync(cancellationToken).ConfigureAwait(false))
        {
            db.Categories.Add(BuildCbseTree());
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private static IEnumerable<ResourceType> BuildResourceTypes() =>
        ResourceTypes.Select((t, i) => ResourceType.Create(t.Name, Slug.From(t.Slug), sortOrder: i));

    private static Category BuildCbseTree()
    {
        var cbse = Category.CreateRoot(CategoryKind.Board, "CBSE", Slug.From("cbse"));
        cbse.Publish();

        for (var grade = 6; grade <= 12; grade++)
        {
            var @class = cbse.AddChild(CategoryKind.Class, $"Class {grade}", Slug.From($"class-{grade}"), sortOrder: grade);
            @class.Publish();

            var subjects = grade <= 10 ? JuniorSubjects : SeniorSubjects;
            for (var i = 0; i < subjects.Length; i++)
            {
                var subject = @class.AddChild(CategoryKind.Subject, subjects[i], Slug.From(subjects[i]), sortOrder: i);
                subject.Publish();
            }
        }

        return cbse;
    }
}
