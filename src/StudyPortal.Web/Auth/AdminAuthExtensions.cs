using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

using System.Security.Claims;

namespace StudyPortal.Web.Auth;

public static class AuthPolicies
{
    /// <summary>Signed in AND passed the authenticator (TOTP) or a recovery code in this session.</summary>
    public const string Admin = "Admin";

    /// <summary>Set by Identity on a two-factor sign-in, and by us right after 2FA is first enabled.</summary>
    public const string MfaClaimType = "amr";
    public const string MfaClaimValue = "mfa";
}

public static class AdminAuthExtensions
{
    public static IServiceCollection AddAdminAuth(this IServiceCollection services, IHostEnvironment environment)
    {
        services
            .AddAuthentication(IdentityConstants.ApplicationScheme)
            .AddIdentityCookies(cookies =>
            {
                cookies.ApplicationCookie!.Configure(options =>
                {
                    Harden(options, ".sp.auth", environment);
                    options.LoginPath = "/admin/login";
                    options.LogoutPath = "/admin/logout";
                    // Signed in but without 2FA in this session: the only page left to visit is the setup page.
                    options.AccessDeniedPath = "/admin/setup-2fa";
                    options.ExpireTimeSpan = TimeSpan.FromHours(8);
                    options.SlidingExpiration = true;
                });
                cookies.TwoFactorUserIdCookie!.Configure(options => Harden(options, ".sp.2fa", environment));
            });

        // Every 30 minutes Identity re-checks the security stamp and rebuilds the principal from the
        // database. That drops the session's "amr: mfa" claim, which would lock every admin out.
        services.Configure<SecurityStampValidatorOptions>(options => options.OnRefreshingPrincipal = KeepMfaClaim);

        // TempData (the admin's flash messages) is a cookie too: keep it off the public pages as well.
        services.Configure<CookieTempDataProviderOptions>(options => Harden(options.Cookie, ".sp.flash", environment));
        // Every form that posts lives under /admin (sign-in included), so the antiforgery cookie can stay there too.
        services.AddAntiforgery(options => Harden(options.Cookie, ".sp.af", environment));
        services.AddAuthorizationBuilder()
            .AddPolicy(AuthPolicies.Admin, policy => policy
                .RequireAuthenticatedUser()
                .RequireClaim(AuthPolicies.MfaClaimType, AuthPolicies.MfaClaimValue));

        return services;
    }

    private static Task KeepMfaClaim(SecurityStampRefreshingPrincipalContext context)
    {
        var passedMfa = context.CurrentPrincipal?.HasClaim(AuthPolicies.MfaClaimType, AuthPolicies.MfaClaimValue) == true;
        if (passedMfa && context.NewPrincipal?.Identity is ClaimsIdentity identity
            && !identity.HasClaim(AuthPolicies.MfaClaimType, AuthPolicies.MfaClaimValue))
        {
            identity.AddClaim(new Claim(AuthPolicies.MfaClaimType, AuthPolicies.MfaClaimValue));
        }

        return Task.CompletedTask;
    }

    private static void Harden(CookieAuthenticationOptions options, string name, IHostEnvironment environment) =>
            Harden(options.Cookie, name, environment);

    private static void Harden(CookieBuilder cookie, string name, IHostEnvironment environment)
    {
        cookie.Name = name;
        // Only sent to /admin: public pages never carry an auth cookie, so Cloudflare can cache them.
        cookie.Path = "/admin";
        cookie.HttpOnly = true;
        cookie.SameSite = SameSiteMode.Strict;
        cookie.SecurePolicy = environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    }
}
