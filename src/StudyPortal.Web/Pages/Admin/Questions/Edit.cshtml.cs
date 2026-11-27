using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;

using StudyPortal.Application.Questions;
using StudyPortal.Application.Taxonomy;
using StudyPortal.Domain.Common;
using StudyPortal.Web.Pages.Admin.Resources;

namespace StudyPortal.Web.Pages.Admin.Questions;

public sealed class EditModel(ITaxonomyProvider taxonomy, IQuestionAdminQueries queries, IQuestionEditor editor)
    : PageModel, IQuestionForm
{
    [BindProperty]
    public QuestionInput Input { get; set; } = new();

    /// <summary>The saved state, not what was just posted.</summary>
    public QuestionForEdit Question { get; private set; } = null!;

    public IReadOnlyList<SelectListItem> ChapterItems { get; private set; } = [];
    public string? ErrorMessage { get; private set; }

    [TempData]
    public string? StatusMessage { get; set; }

    public async Task<IActionResult> OnGetAsync(int id, CancellationToken cancellationToken)
    {
        if (!await LoadAsync(id, cancellationToken))
        {
            return NotFound();
        }

        Input = QuestionInput.From(Question);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(int id, CancellationToken cancellationToken)
    {
        Input.WithOptionRows();
        if (!await LoadAsync(id, cancellationToken))
        {
            return NotFound();
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        try
        {
            await editor.UpdateAsync(id, Input.ToData(), cancellationToken);
        }
        catch (DomainException ex)
        {
            ErrorMessage = ex.Message;
            return Page();
        }

        StatusMessage = "Saved.";
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostStatusAsync(int id, ContentStatus status, CancellationToken cancellationToken)
    {
        try
        {
            await editor.SetStatusAsync(id, status, cancellationToken);
            StatusMessage = status switch
            {
                ContentStatus.Published => "Published.",
                ContentStatus.Archived => "Archived. It no longer appears on practice pages.",
                _ => "Moved back to draft. It's hidden from practice pages.",
            };
        }
        catch (DomainException ex)
        {
            // Shown after the redirect: the form isn't re-rendered for a status change.
            TempData["ErrorMessage"] = ex.Message;
        }

        return RedirectToPage(new { id });
    }

    private async Task<bool> LoadAsync(int id, CancellationToken cancellationToken)
    {
        var question = await queries.GetAsync(id, cancellationToken);
        if (question is null)
        {
            return false;
        }

        Question = question;
        ChapterItems = AdminSelectLists.Chapters(await taxonomy.GetAsync(cancellationToken));
        ErrorMessage ??= TempData["ErrorMessage"] as string;
        return true;
    }
}