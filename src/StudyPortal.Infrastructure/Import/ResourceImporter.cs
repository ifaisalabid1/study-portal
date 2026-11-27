using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

using CsvHelper;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using StudyPortal.Application.Content;
using StudyPortal.Application.Files;
using StudyPortal.Application.Import;
using StudyPortal.Application.Taxonomy;
using StudyPortal.Domain.Common;
using StudyPortal.Domain.Content;
using StudyPortal.Domain.Taxonomy;
using StudyPortal.Infrastructure.Persistence;

namespace StudyPortal.Infrastructure.Import;

internal sealed partial class ResourceImporter(
    AppDbContext db,
    ITaxonomyProvider taxonomy,
    IResourceAdminQueries adminQueries,
    IServiceScopeFactory scopes) : IResourceImporter
{
    public async Task<ImportReport> ImportAsync(
            Stream csv,
            IImportFileSource files,
            ResourceImportOptions options,
            IProgress<ImportProgress>? progress = null,
            CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(csv);
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(options);

        List<(int Row, ResourceCsvRow Cells)> records;
        try
        {
            records = Read(csv);
        }
        catch (InvalidDataException ex)
        {
            return new ImportReport([], Applied: false, ex.Message);
        }
        catch (CsvFormatException ex)
        {
            return new ImportReport([], Applied: false, $"The CSV can't be read: {ex.Message}");
        }

        if (records.Count == 0)
        {
            return new ImportReport([], Applied: false, "The CSV has a header but no resource rows.");
        }

        var tree = await taxonomy.GetAsync(cancellationToken).ConfigureAwait(false);
        var plans = new List<RowPlan>(records.Count);
        var results = new List<ImportRowResult>(records.Count);

        foreach (var (row, cells) in records)
        {
            var (plan, errors) = Validate(row, cells, tree, files);
            if (plan is null)
            {
                results.Add(new ImportRowResult(row, RawPath(cells), ImportOutcome.Invalid, string.Join("; ", errors)));
                continue;
            }

            plans.Add(plan);
            results.Add(new ImportRowResult(row, plan.Path, ImportOutcome.Created)); // refined below
        }

        await MatchExistingAsync(plans, options.Existing, results, cancellationToken).ConfigureAwait(false);

        if (options.DryRun || results.Any(r => r.Outcome == ImportOutcome.Invalid))
        {
            return new ImportReport(Order(results), Applied: false);
        }

        var toSave = plans.Where(p => !p.Skip).ToList();
        progress?.Report(new ImportProgress(0, toSave.Count, null));

        for (var i = 0; i < toSave.Count; i++)
        {
            var result = await SaveAsync(toSave[i], files, cancellationToken).ConfigureAwait(false);
            Replace(results, result);
            progress?.Report(new ImportProgress(i + 1, toSave.Count, result));
        }

        return new ImportReport(Order(results), Applied: true);
    }

    private static List<(int Row, ResourceCsvRow Cells)> Read(Stream csv)
    {
        using var reader = CsvReader.Create(csv, new CsvReaderOptions { TrimWhitespace = true }, leaveOpen: true);

        if (!reader.TryValidateHeader<ResourceCsvRow>(out var missing))
        {
            throw new InvalidDataException(
                $"The CSV is missing the column(s) {string.Join(", ", missing.Select(ColumnName))}. "
                + $"Expected a header like: {string.Join(',', ResourceImportFormat.Columns)}");
        }

        var records = new List<(int, ResourceCsvRow)>();
        while (reader.Read())
        {
            var cells = reader.GetRecord<ResourceCsvRow>();
            if (!cells.IsBlank())
            {
                records.Add(((int)reader.RowNumber + 1, cells)); // + 1: the header is spreadsheet row 1
            }
        }

        return records;
    }

    /// <summary>Checks one row against the taxonomy and the resource rules. Returns a plan, or every error found.</summary>
    private static (RowPlan? Plan, List<string> Errors) Validate(
        int row, ResourceCsvRow cells, TaxonomySnapshot tree, IImportFileSource files)
    {
        var errors = new List<string>();

        var categoryPath = cells.Category.Trim('/').ToLowerInvariant();
        var category = tree.FindByPath(categoryPath);
        if (category is null)
        {
            errors.Add(categoryPath.Length == 0 ? "category is required" : $"no category '{categoryPath}'");
        }
        else if (category.Kind is not (CategoryKind.Subject or CategoryKind.Chapter))
        {
            errors.Add($"'{categoryPath}' is a {category.Kind.ToString().ToLowerInvariant()}; resources go in a subject or chapter");
        }

        var typeSlug = cells.Type.ToLowerInvariant();
        var type = tree.FindResourceType(typeSlug);
        if (type is null)
        {
            errors.Add(typeSlug.Length == 0
                ? "type is required"
                : $"no resource type '{typeSlug}' (use one of: {string.Join(", ", tree.ResourceTypes.Select(t => t.Slug))})");
        }

        var title = cells.Title;
        if (title.Length == 0)
        {
            errors.Add("title is required");
        }
        else if (title.Length > Resource.TitleMaxLength)
        {
            errors.Add($"title is longer than {Resource.TitleMaxLength} characters");
        }

        Slug? slug = null;
        var slugSource = string.IsNullOrWhiteSpace(cells.Slug) ? title : cells.Slug;
        if (slugSource.Length > 0)
        {
            try
            {
                slug = Slug.From(slugSource);
            }
            catch (DomainException)
            {
                errors.Add("can't build a URL slug from the title; fill in the slug column");
            }
        }

        int? year = null;
        if (!string.IsNullOrWhiteSpace(cells.Year))
        {
            if (int.TryParse(cells.Year, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) && parsed is >= 1990 and <= 2100)
            {
                year = parsed;
            }
            else
            {
                errors.Add($"year '{cells.Year}' must be a number from 1990 to 2100");
            }
        }

        var language = Blank(cells.Language)?.ToLowerInvariant();
        if (language is not null && !ResourceLanguages.IsSupported(language))
        {
            errors.Add($"language '{language}' must be one of: {string.Join(", ", ResourceLanguages.All.Select(l => l.Code))}");
        }

        ContentStatus? status = Blank(cells.Status)?.ToLowerInvariant() switch
        {
            null => null,
            "draft" => ContentStatus.Draft,
            "published" => ContentStatus.Published,
            _ => null,
        };
        if (status is null && Blank(cells.Status) is { } badStatus)
        {
            errors.Add($"status '{badStatus}' must be draft or published");
        }

        var seoTitle = Blank(cells.SeoTitle);
        if (seoTitle?.Length > Resource.SeoTitleMaxLength)
        {
            errors.Add($"seo_title is longer than {Resource.SeoTitleMaxLength} characters");
        }

        var seoDescription = Blank(cells.SeoDescription);
        if (seoDescription?.Length > Resource.SeoDescriptionMaxLength)
        {
            errors.Add($"seo_description is longer than {Resource.SeoDescriptionMaxLength} characters");
        }

        var fileNames = SplitFiles(cells.Files);
        errors.AddRange(CheckFiles(fileNames, files));

        if (errors.Count > 0 || category is null || type is null || slug is null)
        {
            return (null, errors);
        }

        var plan = new RowPlan(row, category.Id, type.Id, $"{category.Path}/{type.Slug}/{slug.Value}", title, slug)
        {
            Year = year,
            Language = language,
            Status = status,
            IntroHtml = ToHtml(cells.Intro),
            BodyHtml = ToHtml(cells.Body),
            SeoTitle = seoTitle,
            SeoDescription = seoDescription,
            Files = fileNames,
        };
        return (plan, errors);
    }

    private static List<string> CheckFiles(List<string> names, IImportFileSource files)
    {
        var errors = new List<string>();
        if (names.Count > Resource.MaxFiles)
        {
            errors.Add($"more than {Resource.MaxFiles} files");
        }

        foreach (var duplicate in names.GroupBy(n => n, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
        {
            errors.Add($"file '{duplicate.Key}' is listed twice");
        }

        foreach (var name in names)
        {
            using var stream = files.TryOpen(name);
            if (stream is null)
            {
                errors.Add($"file '{name}' not found");
            }
            else if (stream.Length == 0)
            {
                errors.Add($"file '{name}' is empty");
            }
            else if (stream.Length > ResourceFileRules.MaxSizeBytes)
            {
                errors.Add($"file '{name}' is larger than {ResourceFileRules.MaxSizeMegabytes} MB");
            }
            else if (!HasPdfHeader(stream))
            {
                errors.Add($"file '{name}' is not a PDF");
            }
        }

        return errors;
    }

    /// <summary>The same "%PDF-" in the first 1 KB check the file editor makes, so a wrong file is reported before anything is saved.</summary>
    private static bool HasPdfHeader(Stream stream)
    {
        Span<byte> head = stackalloc byte[1024];
        var read = stream.ReadAtLeast(head, head.Length, throwOnEndOfStream: false);
        return head[..read].IndexOf("%PDF-"u8) >= 0;
    }

    /// <summary>
    /// Finds rows whose URL is already taken (in the database, or by an earlier row) and decides skip or update.
    /// An update keeps the current value of every blank cell, so the publish rule is checked on the merged result.
    /// </summary>
    private async Task MatchExistingAsync(
        List<RowPlan> plans, ExistingResourceMode mode, List<ImportRowResult> results, CancellationToken cancellationToken)
    {
        var categoryIds = plans.Select(p => p.CategoryId).Distinct().ToList();
        var existing = (await db.Resources
                .AsNoTracking()
                .Where(r => categoryIds.Contains(r.CategoryId))
                .Select(r => new { r.Id, r.CategoryId, r.ResourceTypeId, r.Slug })
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false))
            .ToDictionary(r => (r.CategoryId, r.ResourceTypeId, r.Slug.Value), r => r.Id);

        var firstRowByKey = new Dictionary<(int, int, string), int>();

        foreach (var plan in plans)
        {
            var key = (plan.CategoryId, plan.ResourceTypeId, plan.Slug.Value);
            if (!firstRowByKey.TryAdd(key, plan.Row))
            {
                Replace(results, Invalid(plan, $"same URL as row {firstRowByKey[key]}; give one of them a different slug"));
                continue;
            }

            int? existingId = existing.TryGetValue(key, out var id) ? id : null;
            if (existingId is null)
            {
                if (CheckPublishable(plan.Status, plan.IntroHtml, plan.BodyHtml, plan.Files.Count) is { } problem)
                {
                    Replace(results, Invalid(plan, problem));
                }

                continue;
            }

            plan.ExistingId = existingId;
            if (mode == ExistingResourceMode.Skip)
            {
                plan.Skip = true;
                Replace(results, new ImportRowResult(plan.Row, plan.Path, ImportOutcome.Skipped, $"already exists (#{existingId})"));
                continue;
            }

            var current = await adminQueries.GetAsync(existingId.Value, cancellationToken).ConfigureAwait(false)
                ?? throw new InvalidOperationException($"Resource {existingId} disappeared during the import.");
            plan.MergeInto(current);

            var mergedProblem = CheckPublishable(plan.Status, plan.IntroHtml, plan.BodyHtml, current.FileCount + plan.Files.Count);
            Replace(results, mergedProblem is null
                ? new ImportRowResult(plan.Row, plan.Path, ImportOutcome.Updated, $"#{existingId}")
                : Invalid(plan, mergedProblem));
        }
    }

    /// <summary>Saves one row in its own DI scope, so a failed row leaves no tracked changes behind for the next one.</summary>
    private async Task<ImportRowResult> SaveAsync(RowPlan plan, IImportFileSource files, CancellationToken cancellationToken)
    {
        var scope = scopes.CreateAsyncScope();
        await using (scope.ConfigureAwait(false))
        {
            var editor = scope.ServiceProvider.GetRequiredService<IResourceEditor>();
            var fileEditor = scope.ServiceProvider.GetRequiredService<IResourceFileEditor>();
            var scopedDb = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var created = plan.ExistingId is null;
            var id = plan.ExistingId ?? 0;
            try
            {
                if (created)
                {
                    id = await editor.CreateAsync(new NewResource(plan.CategoryId, plan.ResourceTypeId, plan.Title, plan.Slug.Value), cancellationToken)
                        .ConfigureAwait(false);
                }
                else if (plan.Status == ContentStatus.Draft && plan.CurrentStatus != ContentStatus.Draft)
                {
                    // Unpublish before the content changes: a published page may never be left empty.
                    await editor.SetStatusAsync(id, ContentStatus.Draft, cancellationToken).ConfigureAwait(false);
                }

                var attached = await AttachFilesAsync(id, plan.Files, files, fileEditor, scopedDb, cancellationToken).ConfigureAwait(false);

                await editor.UpdateAsync(
                        new ResourceChanges(
                            id, plan.CategoryId, plan.ResourceTypeId, plan.Title, plan.Slug.Value, plan.Year,
                            plan.Language ?? ResourceLanguages.Default, plan.IntroHtml, plan.BodyHtml, plan.SeoTitle, plan.SeoDescription),
                        cancellationToken)
                    .ConfigureAwait(false);

                if (plan.Status == ContentStatus.Published)
                {
                    await editor.SetStatusAsync(id, ContentStatus.Published, cancellationToken).ConfigureAwait(false);
                }

                var outcome = created ? ImportOutcome.Created : ImportOutcome.Updated;
                var note = attached switch
                {
                    0 => string.Empty,
                    1 => ", 1 file attached",
                    _ => $", {attached} files attached",
                };
                return new ImportRowResult(plan.Row, plan.Path, outcome, $"#{id}{note}");
            }
            catch (Exception ex) when (ex is DomainException or FileStorageException)
            {
                var left = created && id != 0
                    ? $" The resource was saved as draft #{id}; fix the row and rerun with --update to finish it."
                    : string.Empty;
                return new ImportRowResult(plan.Row, plan.Path, ImportOutcome.Failed, ex.Message + left);
            }
        }
    }

    /// <summary>Attaches the row's files in order, skipping any whose content the resource already has.</summary>
    private static async Task<int> AttachFilesAsync(
        int resourceId,
        List<string> names,
        IImportFileSource files,
        IResourceFileEditor fileEditor,
        AppDbContext scopedDb,
        CancellationToken cancellationToken)
    {
        if (names.Count == 0)
        {
            return 0;
        }

        var have = (await scopedDb.ResourceFiles
                .AsNoTracking()
                .Where(f => f.ResourceId == resourceId)
                .Select(f => f.Sha256)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var attached = 0;
        foreach (var name in names)
        {
            var stream = files.TryOpen(name) ?? throw new DomainException($"File '{name}' disappeared during the import.");
            await using (stream.ConfigureAwait(false))
            {
                var sha256 = Convert.ToHexStringLower(await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false));
                if (!have.Add(sha256))
                {
                    continue;
                }

                stream.Position = 0;
                await fileEditor.AttachAsync(resourceId, name, stream, cancellationToken).ConfigureAwait(false);
                attached++;
            }
        }

        return attached;
    }

    /// <summary>The domain's publish rule, checked up front so a doomed row is reported before anything is saved.</summary>
    private static string? CheckPublishable(ContentStatus? status, string? intro, string? body, int fileCount)
    {
        if (status != ContentStatus.Published)
        {
            return null;
        }

        if (intro is null)
        {
            return "status is published but intro is empty";
        }

        return body is null && fileCount == 0 ? "status is published but there is neither body nor a file" : null;
    }

    /// <summary>HTML is kept as is (the editor sanitizes it). Plain text becomes paragraphs: a blank line starts a new one.</summary>
    private static string? ToHtml(string? cell)
    {
        if (string.IsNullOrWhiteSpace(cell))
        {
            return null;
        }

        if (LooksLikeHtml().IsMatch(cell))
        {
            return cell;
        }

        var paragraphs = ParagraphBreak().Split(cell.Trim().ReplaceLineEndings("\n"));
        return string.Concat(paragraphs.Select(p => $"<p>{WebUtility.HtmlEncode(p.Trim()).Replace("\n", "<br>", StringComparison.Ordinal)}</p>"));
    }

    private static List<string> SplitFiles(string? cell) =>
        string.IsNullOrWhiteSpace(cell)
            ? []
            : [.. cell.Split(ResourceImportFormat.FileSeparator, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)];

    private static string? Blank(string? cell) => string.IsNullOrWhiteSpace(cell) ? null : cell.Trim();

    private static string RawPath(ResourceCsvRow cells) =>
        $"{cells.Category.Trim('/')}/{cells.Type}/{(string.IsNullOrWhiteSpace(cells.Slug) ? cells.Title : cells.Slug)}";

    private static ImportRowResult Invalid(RowPlan plan, string message)
    {
        plan.Skip = true;
        return new ImportRowResult(plan.Row, plan.Path, ImportOutcome.Invalid, message);
    }

    private static void Replace(List<ImportRowResult> results, ImportRowResult result) =>
        results[results.FindIndex(r => r.Row == result.Row)] = result;

    private static List<ImportRowResult> Order(List<ImportRowResult> results) => [.. results.OrderBy(r => r.Row)];

    /// <summary>CsvHelper reports a missing column as "ResourceCsvRow.Category ('category')"; show only the header name.</summary>
    private static string ColumnName(string missing) =>
        QuotedName().Match(missing) is { Success: true } match ? match.Groups[1].Value : missing;

    [GeneratedRegex(@"\('([^']*)'\)", RegexOptions.CultureInvariant)]
    private static partial Regex QuotedName();

    [GeneratedRegex(@"<\s*[a-zA-Z/!]", RegexOptions.CultureInvariant)]
    private static partial Regex LooksLikeHtml();

    [GeneratedRegex(@"\n[ \t]*\n\s*", RegexOptions.CultureInvariant)]
    private static partial Regex ParagraphBreak();

    /// <summary>A validated row. For an update, blank cells are filled from the resource's current values.</summary>
    private sealed class RowPlan(int row, int categoryId, int resourceTypeId, string path, string title, Slug slug)
    {
        public int Row { get; } = row;
        public int CategoryId { get; } = categoryId;
        public int ResourceTypeId { get; } = resourceTypeId;
        public string Path { get; } = path;
        public string Title { get; } = title;
        public Slug Slug { get; } = slug;

        public int? Year { get; set; }
        public string? Language { get; set; }

        /// <summary>Null: a new resource stays a draft, an existing one keeps its status.</summary>
        public ContentStatus? Status { get; set; }

        public string? IntroHtml { get; set; }
        public string? BodyHtml { get; set; }
        public string? SeoTitle { get; set; }
        public string? SeoDescription { get; set; }
        public List<string> Files { get; init; } = [];

        public int? ExistingId { get; set; }
        public ContentStatus? CurrentStatus { get; private set; }

        /// <summary>Not saved: skipped because it exists, or invalid.</summary>
        public bool Skip { get; set; }

        public void MergeInto(ResourceForEdit current)
        {
            CurrentStatus = current.Status;
            Year ??= current.Year;
            Language ??= current.Language;
            Status ??= current.Status == ContentStatus.Published ? ContentStatus.Published : null;
            IntroHtml ??= current.IntroHtml;
            BodyHtml ??= current.BodyHtml;
            SeoTitle ??= current.SeoTitle;
            SeoDescription ??= current.SeoDescription;
        }
    }
}