using StudyPortal.Application;
using StudyPortal.Application.Routing;
using StudyPortal.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.AddInfrastructure();
builder.Services.AddApplication();
builder.Services.AddRazorPages();

var app = builder.Build();

app.MapStaticAssets();
app.MapRazorPages().WithStaticAssets();

// TEMPORARY (Step 4): shows what each URL resolves to. Replaced by Razor Pages in Step 5.
app.MapGet("/{**path}", async (string? path, PageResolver resolver, CancellationToken ct) =>
{
    var resolution = await resolver.ResolveAsync((path ?? string.Empty).Trim('/').ToLowerInvariant(), ct);
    return resolution switch
    {
        PageResolution.Redirect r => Results.Redirect(r.Location, permanent: r.Permanent),
        PageResolution.Gone => Results.StatusCode(StatusCodes.Status410Gone),
        PageResolution.NotFound => Results.NotFound("404"),
        _ => Results.Text(resolution.ToString()),
    };
});

app.Run();
