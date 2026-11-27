using System.ComponentModel.DataAnnotations;

using StudyPortal.Domain.Content;

namespace StudyPortal.Web.Pages.Admin.Resources;

/// <summary>Form fields for Create (category, type, title, slug) and Edit (all of them).</summary>
public sealed class ResourceInput
{
    [Display(Name = "Category"), Required]
    public int? CategoryId { get; set; }

    [Display(Name = "Type"), Required]
    public int? ResourceTypeId { get; set; }

    [Required, StringLength(Resource.TitleMaxLength)]
    public string Title { get; set; } = string.Empty;

    /// <summary>Optional on Create (built from the title), required on Edit.</summary>
    [StringLength(Domain.Common.Slug.MaxLength)]
    public string? Slug { get; set; }

    [Range(1990, 2100)]
    public int? Year { get; set; }

    [Required, StringLength(Resource.LanguageMaxLength)]
    public string Language { get; set; } = "en";

    [Display(Name = "Intro")]
    public string? IntroHtml { get; set; }

    [Display(Name = "Body")]
    public string? BodyHtml { get; set; }

    [Display(Name = "SEO title"), StringLength(Resource.SeoTitleMaxLength)]
    public string? SeoTitle { get; set; }

    [Display(Name = "SEO description"), StringLength(Resource.SeoDescriptionMaxLength)]
    public string? SeoDescription { get; set; }
}
