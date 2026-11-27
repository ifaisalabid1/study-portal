using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace StudyPortal.Web.Pages;

/// <summary>Friendly page for 404, 410, 429 and 500. Reached through UseStatusCodePagesWithReExecute / UseExceptionHandler.</summary>
/// <remarks>
/// A re-executed request keeps its method, so a failed form post (a 429 on sign-in, a 500 in the admin) arrives
/// here as a POST: handle it too, without asking for an antiforgery token the error page never issued.
/// </remarks>
[IgnoreAntiforgeryToken]
public sealed class StatusCodeModel : PageModel
{
    public int Code { get; private set; }

    public void OnGet(int code)
    {
        Code = code is StatusCodes.Status410Gone or StatusCodes.Status429TooManyRequests or StatusCodes.Status500InternalServerError
            ? code
            : StatusCodes.Status404NotFound;
        Response.StatusCode = Code;
    }

    public void OnPost(int code) => OnGet(code);
}