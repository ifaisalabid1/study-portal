using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;

using StudyPortal.Application.Questions;
using StudyPortal.Application.Taxonomy;
using StudyPortal.Domain.Common;
using StudyPortal.Domain.Questions;
using StudyPortal.Web.Pages.Admin.Resources;

namespace StudyPortal.Web.Pages.Admin.Questions;

/// <summary>/admin/questions/create?chapter=&amp;type=. "Save and add another" comes back here with the same chapter and type.</summary>
public sealed class CreateModel(ITaxonomyProvider taxonomy, IQuestionEditor editor) : PageModel, IQuestionForm
{
    [BindProperty]
    public QuestionInput Input { get; set; } = new();

    /// <summary>Publish straight away instead of saving a draft.</summary>
    [BindProperty]
    public bool PublishNow { get; set; } = true;

    public IReadOnlyList<SelectListItem> ChapterItems { get; private set; } = [];
    public string? ErrorMessage { get; private set; }

    [TempData]
    public string? StatusMessage { get; set; }

    public async Task OnGetAsync(int? chapter, QuestionType type, CancellationToken cancellationToken)
    {
        Input = QuestionInput.Template(chapter, type);
        await LoadAsync(cancellationToken);
    }

    /// <param name="then">"another" returns to a blank form for the same chapter; anything else opens the new question.</param>
    public async Task<IActionResult> OnPostAsync(string? then, CancellationToken cancellationToken)
    {
        Input.WithOptionRows();
        await LoadAsync(cancellationToken);
        if (!ModelState.IsValid)
        {
            return Page();
        }

        int id;
        try
        {
            id = await editor.CreateAsync(Input.ToData(), cancellationToken);
            if (PublishNow)
            {
                await editor.SetStatusAsync(id, ContentStatus.Published, cancellationToken);
            }
        }
        catch (DomainException ex)
        {
            ErrorMessage = ex.Message;
            return Page();
        }

        StatusMessage = PublishNow ? $"Question {id} published." : $"Question {id} saved as a draft.";
        return then == "another"
            ? RedirectToPage(new { chapter = Input.CategoryId, type = Input.Type })
            : RedirectToPage("Edit", new { id });
    }

    private async Task LoadAsync(CancellationToken cancellationToken) =>
        ChapterItems = AdminSelectLists.Chapters(await taxonomy.GetAsync(cancellationToken));
}