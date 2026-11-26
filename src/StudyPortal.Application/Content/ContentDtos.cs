namespace StudyPortal.Application.Content;

public sealed record ResourceSummary(
    int Id,
    int CategoryId,
    int ResourceTypeId,
    string Title,
    string Slug,
    int? Year,
    DateTime? PublishedAt,
    DateTime UpdatedAt,
    int FileCount,
    string? ThumbnailKey);

public sealed record ResourceFileDto(
    int Id,
    string StorageKey,
    string FileName,
    long SizeBytes,
    int? PageCount,
    string? ThumbnailKey);

public sealed record ResourceDetails(
    int Id,
    int CategoryId,
    int ResourceTypeId,
    string Title,
    string Slug,
    string? IntroHtml,
    string? BodyHtml,
    string Language,
    int? Year,
    DateTime? PublishedAt,
    DateTime UpdatedAt,
    string? SeoTitle,
    string? SeoDescription,
    IReadOnlyList<ResourceFileDto> Files);

/// <summary>Body of a hub/chapter page plus how many published resources of each type sit below it.</summary>
public sealed record CategoryContent(int CategoryId, string? IntroHtml, IReadOnlyDictionary<int, int> ResourceCountsByType);