using StudyPortal.Application;
using StudyPortal.Infrastructure;
using StudyPortal.Web.Http;

var builder = WebApplication.CreateBuilder(args);

builder.AddInfrastructure();
builder.Services.AddApplication();
builder.Services.AddRazorPages();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/error/500");
}

// Empty 404/410 responses (from pages or unknown URLs) are re-run through /error/{code}.
app.UseStatusCodePagesWithReExecute("/error/{0}");
app.UseCanonicalUrls();

app.MapStaticAssets();
app.MapRazorPages().WithStaticAssets();

app.Run();