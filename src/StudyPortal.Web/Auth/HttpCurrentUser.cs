using System.Security.Claims;

using StudyPortal.Application.Common;

namespace StudyPortal.Web.Auth;

/// <summary>
/// Reads the user from the current request. Safe as a singleton: IHttpContextAccessor flows per request.
/// Identity stores the user's id in the NameIdentifier claim.
/// </summary>
internal sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public string? UserId => accessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier);
}