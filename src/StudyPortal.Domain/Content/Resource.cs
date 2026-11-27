using StudyPortal.Domain.Common;
using StudyPortal.Domain.Taxonomy;

namespace StudyPortal.Domain.Content;

/// <summary>
/// One public page: a worksheet, a sample paper, chapter notes …
/// URL: /{category.Path}/{type.Slug}/{slug}. It holds HTML, files, or both.
/// </summary>
public sealed class Resource : AuditableEntity
{
    public const int TitleMaxLength = 200;
    public const int LanguageMaxLength = 10;
    public const int SeoTitleMaxLength = 120;
    public const int SeoDescriptionMaxLength = 320;
    public const int MaxFiles = 20;

    private readonly List<ResourceFile> _files = [];

    public int CategoryId { get; private set; }
    public Category Category { get; private set; } = null!;

    public int ResourceTypeId { get; private set; }
    public ResourceType ResourceType { get; private set; } = null!;

    public string Title { get; private set; } = string.Empty;
    public Slug Slug { get; private set; } = null!;

    /// <summary>Original intro text shown above the content. Required to publish (thin-content rule).</summary>
    public string? IntroHtml { get; private set; }
    public string? BodyHtml { get; private set; }

    /// <summary>BCP 47 language tag used for the page's lang attribute: "en", "hi".</summary>
    public string Language { get; private set; } = "en";

    /// <summary>Exam/session year, e.g. 2026 for "Sample Paper 2026". Optional.</summary>
    public int? Year { get; private set; }

    public ContentStatus Status { get; private set; }
    public DateTime? PublishedAt { get; private set; }

    public string? SeoTitle { get; private set; }
    public string? SeoDescription { get; private set; }

    public IReadOnlyCollection<ResourceFile> Files => _files.AsReadOnly();

    private Resource() { } // EF Core

    public static Resource Create(Category category, ResourceType type, string title, Slug slug, string language = "en")
    {
        ArgumentNullException.ThrowIfNull(category);
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(slug);

        EnsureCanHoldResources(category);

        var resource = new Resource
        {
            Category = category,
            CategoryId = category.Id,
            ResourceType = type,
            ResourceTypeId = type.Id,
            Slug = slug,
            Status = ContentStatus.Draft,
        };
        resource.Retitle(title);
        resource.SetLanguage(language);
        return resource;
    }

    public bool IsPublished => Status == ContentStatus.Published;

    public void Retitle(string title) => Title = Guard.Required(title, TitleMaxLength);

    public void SetLanguage(string language) => Language = Guard.Required(language, LanguageMaxLength).ToLowerInvariant();

    public void SetYear(int? year)
    {
        if (year is not null)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(year.Value, 1990);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(year.Value, 2100);
        }

        Year = year;
    }

    /// <summary>Moves the resource to another category and/or type. When <see cref="IsPublished"/> is true the caller must add a redirect.</summary>
    public void MoveTo(Category category, ResourceType type)
    {
        ArgumentNullException.ThrowIfNull(category);
        ArgumentNullException.ThrowIfNull(type);
        EnsureCanHoldResources(category);

        Category = category;
        CategoryId = category.Id;
        ResourceType = type;
        ResourceTypeId = type.Id;
    }

    /// <summary>Changes the slug. When <see cref="IsPublished"/> is true the caller must add a redirect.</summary>
    public void ChangeSlug(Slug slug)
    {
        ArgumentNullException.ThrowIfNull(slug);
        Slug = slug;
    }

    public void UpdateContent(string? introHtml, string? bodyHtml)
    {
        var intro = Guard.OptionalHtml(introHtml);
        var body = Guard.OptionalHtml(bodyHtml);
        EnsureStaysPublishable(intro, body, _files.Count);

        IntroHtml = intro;
        BodyHtml = body;
    }

    public void UpdateSeo(string? seoTitle, string? seoDescription)
    {
        SeoTitle = Guard.Optional(seoTitle, SeoTitleMaxLength);
        SeoDescription = Guard.Optional(seoDescription, SeoDescriptionMaxLength);
    }

    /// <summary>The attach rules on their own, so a caller can check them before doing expensive work such as uploading.</summary>
    public void EnsureCanAttachFile(string sha256)
    {
        if (_files.Count >= MaxFiles)
        {
            throw new DomainException($"A resource can have at most {MaxFiles} files.");
        }

        if (_files.Any(f => f.Sha256.Equals(sha256, StringComparison.OrdinalIgnoreCase)))
        {
            throw new DomainException("This file is already attached to the resource.");
        }
    }

    public ResourceFile AttachFile(string storageKey, string fileName, string contentType, long sizeBytes, string sha256)
    {
        EnsureCanAttachFile(sha256);

        var sortOrder = _files.Count == 0 ? 0 : _files.Max(f => f.SortOrder) + 1;
        var file = new ResourceFile(storageKey, fileName, contentType, sizeBytes, sha256, sortOrder);
        _files.Add(file);
        return file;
    }

    public void RemoveFile(int fileId)
    {
        var file = _files.SingleOrDefault(f => f.Id == fileId)
            ?? throw new DomainException($"File {fileId} is not attached to this resource.");

        EnsureStaysPublishable(IntroHtml, BodyHtml, _files.Count - 1);
        _files.Remove(file);
    }

    /// <summary>Swaps the file with its neighbour in download order. Does nothing at either end.</summary>
    public void MoveFile(int fileId, bool up)
    {
        var ordered = _files.OrderBy(f => f.SortOrder).ThenBy(f => f.Id).ToList();
        var index = ordered.FindIndex(f => f.Id == fileId);
        if (index < 0)
        {
            throw new DomainException($"File {fileId} is not attached to this resource.");
        }

        var other = up ? index - 1 : index + 1;
        if (other < 0 || other >= ordered.Count)
        {
            return;
        }

        (ordered[index], ordered[other]) = (ordered[other], ordered[index]);

        // Renumber 0..n-1 so gaps left by removed files don't matter. Unchanged rows aren't saved.
        for (var i = 0; i < ordered.Count; i++)
        {
            ordered[i].SetSortOrder(i);
        }
    }

    public void Publish(DateTime utcNow)
    {
        if (IntroHtml is null)
        {
            throw new DomainException("Add an intro before publishing. Pages without original text rank poorly.");
        }

        if (BodyHtml is null && _files.Count == 0)
        {
            throw new DomainException("Add body content or at least one file before publishing.");
        }

        Status = ContentStatus.Published;
        PublishedAt ??= utcNow; // keep the original date on re-publish
    }

    public void Unpublish() => Status = ContentStatus.Draft;

    public void Archive() => Status = ContentStatus.Archived;

    private static void EnsureCanHoldResources(Category category)
    {
        if (category.Kind is not (CategoryKind.Subject or CategoryKind.Chapter))
        {
            throw new DomainException("Resources can only be added to a subject or a chapter.");
        }
    }

    /// <summary>A published page must never end up empty. Checked before any change is applied.</summary>
    private void EnsureStaysPublishable(string? intro, string? body, int fileCount)
    {
        if (!IsPublished)
        {
            return;
        }

        if (intro is null || (body is null && fileCount == 0))
        {
            throw new DomainException("A published resource needs an intro and either body content or a file. Unpublish it first.");
        }
    }
}
