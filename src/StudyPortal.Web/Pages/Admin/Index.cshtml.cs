using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

using StudyPortal.Infrastructure.Identity;

namespace StudyPortal.Web.Pages.Admin;

public sealed class IndexModel(UserManager<AppUser> userManager) : PageModel
{
    public int RecoveryCodesLeft { get; private set; }

    public async Task<IActionResult> OnGetAsync()
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        RecoveryCodesLeft = await userManager.CountRecoveryCodesAsync(user);
        return Page();
    }
}