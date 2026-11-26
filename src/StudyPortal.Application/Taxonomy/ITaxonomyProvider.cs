namespace StudyPortal.Application.Taxonomy;

/// <summary>Gives access to the cached <see cref="TaxonomySnapshot"/>.</summary>
public interface ITaxonomyProvider
{
    ValueTask<TaxonomySnapshot> GetAsync(CancellationToken cancellationToken = default);

    /// <summary>Call after any change to categories or resource types; the next read rebuilds the snapshot.</summary>
    void Invalidate();
}