using StudyPortal.Application;
using StudyPortal.Application.Common;
using StudyPortal.Infrastructure;
using StudyPortal.Infrastructure.Files;
using StudyPortal.Web.Auth;
using StudyPortal.Web.Cli;
using StudyPortal.Web.Http;

var builder = WebApplication.CreateBuilder(args);

builder.AddInfrastructure();
builder.Services.AddApplication();
builder.Services.AddAdminAuth(builder.Environment);
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<ICurrentUser, HttpCurrentUser>();

// Generated links (asp-page, Url.Page) are lowercase, matching the canonical-URL rule.
builder.Services.AddRouting(options => options.LowercaseUrls = true);
builder.Services.AddRazorPages(options =>
{
    // Everything under Pages/Admin needs a 2FA session. Login and 2FA setup live in Pages/Account.
    options.Conventions.AuthorizeFolder("/Admin", AuthPolicies.Admin);
});

var app = builder.Build();

if (args is ["create-admin", var adminEmail])
{
    Environment.ExitCode = await CreateAdminCommand.RunAsync(app.Services, adminEmail);
    return;
}

if (args is ["rebuild-search"])
{
    Environment.ExitCode = await RebuildSearchCommand.RunAsync(app.Services);
    return;
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/error/500");
}

// Empty 404/410 responses (from pages or unknown URLs) are re-run through /error/{code}.
app.UseStatusCodePagesWithReExecute("/error/{0}");
app.UseCanonicalUrls();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();
app.MapRazorPages().WithStaticAssets();
app.MapLocalFileStorage(); // development uploads at /files; a no-op with R2

await app.RunAsync();