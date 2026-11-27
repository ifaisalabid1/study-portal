using System.Net;
using System.Text.RegularExpressions;

using Microsoft.EntityFrameworkCore;

using StudyPortal.Application.Common;
using StudyPortal.Application.Questions;
using StudyPortal.Application.Taxonomy;
using StudyPortal.Infrastructure.Persistence;

namespace StudyPortal.Infrastructure.Questions;

internal sealed partial class QuestionAdminQueries(AppDbContext db, ITaxonomyProvider taxonomy) : IQuestionAdminQueries
{
    private const int MaxPageSize = 100;
    private const int PreviewLength = 140;

    public async Task<PagedResult<QuestionAdminRow>> ListAsync(
        QuestionFilter filter, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        var query = db.Questions.AsNoTracking();

        if (filter.CategoryId is { } categoryId)
        {
            var tree = await taxonomy.GetAsync(cancellationToken).ConfigureAwait(false);
            var ids = tree.GetSelfAndDescendantIds(categoryId, visibleOnly: false);
            query = query.Where(q => ids.Contains(q.CategoryId));
        }

        if (filter.Status is { } status)
        {
            query = query.Where(q => q.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            // LIKE is case-insensitive for ASCII in SQLite. Escape the user's own % and _.
            var pattern = "%" + filter.Search.Trim()
                .Replace("\\", "\\\\", StringComparison.Ordinal)
                .Replace("%", "\\%", StringComparison.Ordinal)
                .Replace("_", "\\_", StringComparison.Ordinal) + "%";
            query = query.Where(q => EF.Functions.Like(q.StemHtml, pattern, "\\"));
        }

        var total = await query.CountAsync(cancellationToken).ConfigureAwait(false);

        var rows = await query
            .OrderByDescending(q => q.UpdatedAt)
            .ThenByDescending(q => q.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(q => new { q.Id, q.CategoryId, q.Type, q.Difficulty, q.Status, q.StemHtml, q.UpdatedAt })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var items = rows.ConvertAll(q => new QuestionAdminRow(
            q.Id, q.CategoryId, q.Type, q.Difficulty, q.Status, ToPreview(q.StemHtml), q.UpdatedAt));
        return new PagedResult<QuestionAdminRow>(items, page, pageSize, total);
    }

    public async Task<QuestionForEdit?> GetAsync(int id, CancellationToken cancellationToken = default)
    {
        var question = await db.Questions
            .AsNoTracking()
            .Include(q => q.Options)
            .SingleOrDefaultAsync(q => q.Id == id, cancellationToken)
            .ConfigureAwait(false);

        return question is null
            ? null
            : new QuestionForEdit(
                question.Id,
                question.CategoryId,
                question.Type,
                question.Difficulty,
                question.StemHtml,
                question.ExplanationHtml,
                question.Source,
                question.Status,
                [.. question.Options.OrderBy(o => o.SortOrder).Select(o => new OptionData(o.TextHtml, o.IsCorrect))]);
    }

    /// <summary>"&lt;p&gt;Which gas &lt;em&gt;is&lt;/em&gt; …" → "Which gas is …", at most <see cref="PreviewLength"/> characters.</summary>
    private static string ToPreview(string html)
    {
        var text = WebUtility.HtmlDecode(Tags().Replace(html, " "));
        text = Whitespace().Replace(text, " ").Trim();
        return text.Length <= PreviewLength ? text : string.Concat(text.AsSpan(0, PreviewLength - 1).TrimEnd(), "…");
    }

    [GeneratedRegex("<[^>]*>")]
    private static partial Regex Tags();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}