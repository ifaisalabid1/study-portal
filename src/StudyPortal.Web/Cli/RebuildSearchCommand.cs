using StudyPortal.Application.Search;

namespace StudyPortal.Web.Cli;

/// <summary>
/// `dotnet run -- rebuild-search` (or `./StudyPortal.Web rebuild-search` on the server).
/// Run once after the AddSearchIndex migration, and again after editing content directly in the database.
/// </summary>
internal static class RebuildSearchCommand
{
    public static async Task<int> RunAsync(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var indexer = scope.ServiceProvider.GetRequiredService<ISearchIndexer>();

        var count = await indexer.RebuildAsync();
        Console.WriteLine($"Search index rebuilt: {count} rows.");
        return 0;
    }
}