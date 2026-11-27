using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;

using QRCoder;

using StudyPortal.Infrastructure.Identity;
using StudyPortal.Web.Auth;
using StudyPortal.Web.Http;

namespace StudyPortal.Web.Pages.Account;

/// <summary>Mandatory TOTP setup. Reached after a password-only sign-in (2FA not enabled yet).</summary>
[Authorize]
[EnableRateLimiting(RateLimits.SignIn)]
public sealed class EnableAuthenticatorModel(UserManager<AppUser> userManager, SignInManager<AppUser> signInManager) : PageModel
{
    private const string Issuer = "StudyPortal";

    [BindProperty]
    [Required, StringLength(7, MinimumLength = 6)]
    [Display(Name = "Verification code")]
    public string Code { get; set; } = string.Empty;

    /// <summary>The secret, grouped in fours for typing into an app by hand.</summary>
    public string SharedKey { get; private set; } = string.Empty;

    public string QrCodeSvg { get; private set; } = string.Empty;

    public string? ErrorMessage { get; private set; }

    /// <summary>Set once, right after 2FA is switched on.</summary>
    public IReadOnlyList<string>? RecoveryCodes { get; private set; }

    public async Task<IActionResult> OnGetAsync()
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        if (user.TwoFactorEnabled)
        {
            return Redirect("/admin");
        }

        await LoadSharedKeyAsync(user);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        if (user.TwoFactorEnabled)
        {
            return Redirect("/admin");
        }

        if (!ModelState.IsValid)
        {
            await LoadSharedKeyAsync(user);
            return Page();
        }

        var code = Code.Replace(" ", string.Empty, StringComparison.Ordinal).Replace("-", string.Empty, StringComparison.Ordinal);
        var valid = await userManager.VerifyTwoFactorTokenAsync(
            user, userManager.Options.Tokens.AuthenticatorTokenProvider, code);

        if (!valid)
        {
            ErrorMessage = "That code didn't work. Make sure your phone's clock is set automatically and try the newest code.";
            await LoadSharedKeyAsync(user);
            return Page();
        }

        await userManager.SetTwoFactorEnabledAsync(user, true);
        RecoveryCodes = [.. await userManager.GenerateNewTwoFactorRecoveryCodesAsync(user, 10) ?? []];

        // The user just proved possession of the authenticator: upgrade this session to MFA.
        // (Enabling 2FA also changed the security stamp, so the old cookie must be replaced anyway.)
        await signInManager.SignInWithClaimsAsync(
            user, isPersistent: false, [new Claim(AuthPolicies.MfaClaimType, AuthPolicies.MfaClaimValue)]);

        return Page();
    }

    private async Task LoadSharedKeyAsync(AppUser user)
    {
        var key = await userManager.GetAuthenticatorKeyAsync(user);
        if (string.IsNullOrEmpty(key))
        {
            await userManager.ResetAuthenticatorKeyAsync(user);
            key = await userManager.GetAuthenticatorKeyAsync(user) ?? string.Empty;
        }

        SharedKey = FormatKey(key);

        var label = Uri.EscapeDataString($"{Issuer}:{user.Email}");
        var uri = $"otpauth://totp/{label}?secret={key}&issuer={Uri.EscapeDataString(Issuer)}&digits=6";

        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(uri, QRCodeGenerator.ECCLevel.Q);
        QrCodeSvg = new SvgQRCode(data).GetGraphic(5);
    }

    private static string FormatKey(string key)
    {
        var result = new StringBuilder();
        for (var i = 0; i < key.Length; i += 4)
        {
            if (i > 0)
            {
                result.Append(' ');
            }

            result.Append(key.AsSpan(i, Math.Min(4, key.Length - i)));
        }

        return result.ToString().ToLowerInvariant();
    }
}