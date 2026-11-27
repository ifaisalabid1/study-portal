namespace StudyPortal.Application.Search;

/// <summary>What a search row points at. Stored in the row id, so values must never change.</summary>
public enum SearchKind
{
    Category = 1,
    Resource = 2,
}

/// <summary>
/// Maintenance of the full-text index. Editors keep it current on every save;
/// a full rebuild fills it the first time and repairs it after manual database edits.
/// </summary>
public interface ISearchIndexer
{
    /// <summary>Re-indexes every category and every published resource. Returns the number of rows written.</summary>
    Task<int> RebuildAsync(CancellationToken cancellationToken = default);
}