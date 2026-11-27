using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

using StudyPortal.Infrastructure.Identity;

namespace StudyPortal.Web.Pages.Account;

/// <summary>POST only (with the antiforgery token), so a link or image on another site can't sign you out.</summary>
public sealed class LogoutModel(SignInManager<AppUser> signInManager) : PageModel
{
    public IActionResult OnGet() => Redirect("/admin");

    public async Task<IActionResult> OnPostAsync()
    {
        await signInManager.SignOutAsync();
        return RedirectToPage("Login");
    }
}