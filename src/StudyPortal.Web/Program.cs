using StudyPortal.Application;
using StudyPortal.Application.Common;
using StudyPortal.Application.Import;
using StudyPortal.Infrastructure;
using StudyPortal.Infrastructure.Files;
using StudyPortal.Web.Auth;
using StudyPortal.Web.Cli;
using StudyPortal.Web.Http;
using StudyPortal.Web.Import;
using StudyPortal.Web.Seo;

var builder = WebApplication.CreateBuilder(args);

builder.AddInfrastructure();
builder.Services.AddApplication();
builder.Services.AddAdminAuth(builder.Environment);
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<ICurrentUser, HttpCurrentUser>();
builder.Services.AddCloudflareForwardedHeaders();
builder.Services.AddRateLimits();
builder.Services.AddPublicPageCache();
builder.Services.AddResourceImport(); // /admin/import: staged uploads and the background import worker

// Generated links (asp-page, Url.Page) are lowercase, matching the canonical-URL rule.
builder.Services.AddRouting(options => options.LowercaseUrls = true);
builder.Services.AddRazorPages(options =>
{
    // Everything under Pages/Admin needs a 2FA session. Login and 2FA setup live in Pages/Account.
    options.Conventions.AuthorizeFolder("/Admin", AuthPolicies.Admin);
    // Any admin post may change public content: clear the public page cache afterwards.
    options.Conventions.AddFolderApplicationModelConvention("/Admin", model => model.Filters.Add(new EvictPublicPagesFilter()));
});

var app = builder.Build();

if (args is ["create-admin", var adminEmail])
{
    Environment.ExitCode = await CreateAdminCommand.RunAsync(app.Services, adminEmail);
    return;
}

if (args is ["import-resources", .. var resourceArgs])
{
    Environment.ExitCode = await ImportCommand.RunAsync(app.Services, ImportKind.Resources, resourceArgs);
    return;
}

if (args is ["import-questions", .. var questionArgs])
{
    Environment.ExitCode = await ImportCommand.RunAsync(app.Services, ImportKind.Questions, questionArgs);
    return;
}

if (args is ["seed-demo"])
{
    Environment.ExitCode = await SeedDemoCommand.RunAsync(app.Services);
    return;
}

if (args is ["rebuild-search"])
{
    Environment.ExitCode = await RebuildSearchCommand.RunAsync(app.Services);
    return;
}

app.UseCloudflareForwardedHeaders();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/error/500");
    app.UseHsts(); // only sent over https, i.e. when Cloudflare forwarded X-Forwarded-Proto: https
}

app.UseSecurityHeaders();

// Empty 404/410/429 responses (from pages or unknown URLs) are re-run through /error/{code}.
app.UseStatusCodePagesWithReExecute("/error/{0}");
app.UseCanonicalUrls();
app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();
app.UseOutputCache(); // after authentication: never serve a cached page to a request it doesn't fit

app.MapStaticAssets().WithImmutableViteChunks();
app.MapRazorPages().WithStaticAssets();
app.MapSeoEndpoints(); // robots.txt and sitemaps
app.MapLocalFileStorage(); // development uploads at /files; a no-op with R2

await app.RunAsync();