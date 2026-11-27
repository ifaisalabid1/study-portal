using System.ComponentModel.DataAnnotations;

using StudyPortal.Domain.Taxonomy;

namespace StudyPortal.Web.Pages.Admin.Taxonomy;

/// <summary>The form fields shared by the Create and Edit pages.</summary>
public sealed class CategoryInput
{
    [Required, StringLength(Category.NameMaxLength)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Optional on Create (built from the name), required on Edit.</summary>
    [StringLength(Domain.Common.Slug.MaxLength)]
    public string? Slug { get; set; }

    /// <summary>Edit only. Sanitized on save.</summary>
    [Display(Name = "Intro")]
    public string? IntroHtml { get; set; }

    [Display(Name = "SEO title"), StringLength(Category.SeoTitleMaxLength)]
    public string? SeoTitle { get; set; }

    [Display(Name = "SEO description"), StringLength(Category.SeoDescriptionMaxLength)]
    public string? SeoDescription { get; set; }
}