using Microsoft.AspNetCore.Mvc.RazorPages;

namespace StudyPortal.Web.Pages;

/// <summary>Friendly page for 404, 410 and 500. Reached through UseStatusCodePagesWithReExecute / UseExceptionHandler.</summary>
public sealed class StatusCodeModel : PageModel
{
    public int Code { get; private set; }

    public void OnGet(int code)
    {
        Code = code is StatusCodes.Status410Gone or StatusCodes.Status500InternalServerError ? code : StatusCodes.Status404NotFound;
        Response.StatusCode = Code;
    }
}