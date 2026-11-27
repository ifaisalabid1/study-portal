using Microsoft.AspNetCore.Identity;

namespace StudyPortal.Infrastructure.Identity;

/// <summary>A staff account (admin/editor). The public site has no user accounts.</summary>
public sealed class AppUser : IdentityUser;