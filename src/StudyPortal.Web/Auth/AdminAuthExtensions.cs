using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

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

        // TempData (the admin's flash messages) is a cookie too: keep it off the public pages as well.
        services.Configure<CookieTempDataProviderOptions>(options => Harden(options.Cookie, ".sp.flash", environment));
        services.AddAuthorizationBuilder()
            .AddPolicy(AuthPolicies.Admin, policy => policy
                .RequireAuthenticatedUser()
                .RequireClaim(AuthPolicies.MfaClaimType, AuthPolicies.MfaClaimValue));

        return services;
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
