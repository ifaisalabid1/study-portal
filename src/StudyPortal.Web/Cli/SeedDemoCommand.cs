using StudyPortal.Application.Taxonomy;
using StudyPortal.Domain.Taxonomy;

namespace StudyPortal.Web.Cli;

/// <summary>
/// `dotnet run -- seed-demo` (Development only). Adds demo chapters under a few CBSE subjects so the sample
/// CSVs in samples/demo can be imported. Safe to run repeatedly: chapters that already exist are left alone.
/// </summary>
internal static class SeedDemoCommand
{
    private sealed record DemoChapter(string SubjectPath, string Name, string Slug, bool Publish = true, string? IntroHtml = null);

    private static readonly DemoChapter[] Chapters =
    [
        new("cbse/class-10/science", "Chemical Reactions and Equations", "chemical-reactions-and-equations",
            IntroHtml: "<p>Balancing equations and the main types of chemical reactions: combination, decomposition, displacement and redox.</p>"),
        new("cbse/class-10/science", "Acids, Bases and Salts", "acids-bases-and-salts"),
        new("cbse/class-10/science", "Light – Reflection and Refraction", "light-reflection-and-refraction",
            IntroHtml: "<p>Mirrors, lenses, the mirror and lens formulae, and the refractive index.</p>"),
        new("cbse/class-10/science", "Electricity", "electricity"),
        new("cbse/class-10/science", "Our Environment", "our-environment", Publish: false), // stays hidden publicly
        new("cbse/class-10/mathematics", "Real Numbers", "real-numbers"),
        new("cbse/class-10/mathematics", "Polynomials", "polynomials"),
        new("cbse/class-10/mathematics", "Quadratic Equations", "quadratic-equations"),
        new("cbse/class-10/hindi", "सूरदास के पद", "surdas-ke-pad"),
        new("cbse/class-9/science", "Matter in Our Surroundings", "matter-in-our-surroundings"),
        new("cbse/class-9/science", "Motion", "motion"),
        new("cbse/class-12/physics", "Electric Charges and Fields", "electric-charges-and-fields"),
        new("cbse/class-12/physics", "Current Electricity", "current-electricity"),
    ];

    public static async Task<int> RunAsync(IServiceProvider services)
    {
        if (!services.GetRequiredService<IHostEnvironment>().IsDevelopment())
        {
            await Console.Error.WriteLineAsync("seed-demo only runs with ASPNETCORE_ENVIRONMENT=Development.");
            return 1;
        }

        await using var scope = services.CreateAsyncScope();
        var editor = scope.ServiceProvider.GetRequiredService<ICategoryEditor>();
        var tree = await scope.ServiceProvider.GetRequiredService<ITaxonomyProvider>().GetAsync();

        var created = 0;
        foreach (var chapter in Chapters)
        {
            var path = $"{chapter.SubjectPath}/{chapter.Slug}";
            var subject = tree.FindByPath(chapter.SubjectPath);
            if (subject is not { Kind: CategoryKind.Subject })
            {
                await Console.Error.WriteLineAsync($"skipped  {path}  (no subject '{chapter.SubjectPath}')");
                continue;
            }

            if (tree.FindByPath(path) is not null)
            {
                Console.WriteLine($"exists   {path}");
                continue;
            }

            var id = await editor.CreateAsync(new NewCategory(subject.Id, CategoryKind.Chapter, chapter.Name, chapter.Slug));
            if (chapter.IntroHtml is not null)
            {
                await editor.UpdateAsync(new CategoryChanges(id, chapter.Name, chapter.Slug, chapter.IntroHtml, SeoTitle: null, SeoDescription: null));
            }

            if (chapter.Publish)
            {
                await editor.SetPublishedAsync(id, published: true);
            }

            created++;
            Console.WriteLine($"created  {path}{(chapter.Publish ? string.Empty : "  (draft)")}");
        }

        Console.WriteLine($"{created} chapter(s) created. Next: import samples/demo/resources.csv and questions.csv.");
        return 0;
    }
}
