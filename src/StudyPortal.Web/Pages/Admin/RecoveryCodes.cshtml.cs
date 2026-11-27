using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

using StudyPortal.Infrastructure.Identity;

namespace StudyPortal.Web.Pages.Admin;

public sealed class RecoveryCodesModel(UserManager<AppUser> userManager) : PageModel
{
    public IReadOnlyList<string>? Codes { get; private set; }

    public void OnGet()
    {
    }

    /// <summary>Replaces all old codes. POST only, so it can't be triggered by a link.</summary>
    public async Task<IActionResult> OnPostAsync()
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        Codes = [.. await userManager.GenerateNewTwoFactorRecoveryCodesAsync(user, 10) ?? []];
        return Page();
    }
}