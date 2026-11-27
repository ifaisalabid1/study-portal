using System.ComponentModel.DataAnnotations;

using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;

using StudyPortal.Infrastructure.Identity;
using StudyPortal.Web.Http;

namespace StudyPortal.Web.Pages.Account;

[EnableRateLimiting(RateLimits.SignIn)]
public sealed class LoginModel(SignInManager<AppUser> signInManager) : PageModel
{
    [BindProperty]
    public InputModel Input { get; set; } = new();

    public string? ErrorMessage { get; private set; }

    public sealed class InputModel
    {
        [Required, EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required, DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;
    }

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync(string? returnUrl)
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        // UserName is the email address (see create-admin).
        var result = await signInManager.PasswordSignInAsync(Input.Email, Input.Password, isPersistent: false, lockoutOnFailure: true);

        if (result.RequiresTwoFactor)
        {
            return RedirectToPage("LoginWith2fa", new { returnUrl });
        }

        if (result.Succeeded)
        {
            // Password-only sign-in means 2FA isn't set up yet, and it's mandatory.
            return RedirectToPage("EnableAuthenticator");
        }

        // Same message for "no such user" and "wrong password", so emails can't be probed.
        ErrorMessage = result.IsLockedOut
            ? "Too many failed attempts. Try again in 15 minutes."
            : "Invalid email or password.";
        return Page();
    }
}
