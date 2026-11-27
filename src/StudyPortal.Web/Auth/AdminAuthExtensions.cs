using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;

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

        services.AddAuthorizationBuilder()
            .AddPolicy(AuthPolicies.Admin, policy => policy
                .RequireAuthenticatedUser()
                .RequireClaim(AuthPolicies.MfaClaimType, AuthPolicies.MfaClaimValue));

        return services;
    }

    private static void Harden(CookieAuthenticationOptions options, string name, IHostEnvironment environment)
    {
        options.Cookie.Name = name;
        // Only sent to /admin: public pages never carry an auth cookie, so Cloudflare can cache them.
        options.Cookie.Path = "/admin";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Strict;
        options.Cookie.SecurePolicy = environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    }
}
