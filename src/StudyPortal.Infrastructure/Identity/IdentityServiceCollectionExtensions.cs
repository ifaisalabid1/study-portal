using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using StudyPortal.Infrastructure.Persistence;

namespace StudyPortal.Infrastructure.Identity;

internal static class IdentityServiceCollectionExtensions
{
    /// <summary>
    /// Identity stores, password/lockout rules and token providers (TOTP, recovery codes).
    /// Cookies and authorization policies are a web concern and are set up in StudyPortal.Web.
    /// </summary>
    public static IHostApplicationBuilder AddStaffIdentity(this IHostApplicationBuilder builder)
    {
        builder.Services
            .AddIdentityCore<AppUser>(options =>
            {
                // NIST 800-63B: long passwords beat composition rules.
                options.Password.RequiredLength = 12;
                options.Password.RequiredUniqueChars = 4;
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;

                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);

                options.User.RequireUniqueEmail = true;
            })
            .AddSignInManager()
            .AddEntityFrameworkStores<AppDbContext>()
            .AddDefaultTokenProviders();

        // Auth cookies are encrypted with these keys. Keep them on disk (App_Data is backed up, never committed),
        // so a restart or deploy doesn't sign everyone out.
        builder.Services.AddDataProtection()
            .SetApplicationName("StudyPortal")
            .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(builder.Environment.ContentRootPath, "App_Data", "keys")));

        return builder;
    }
}