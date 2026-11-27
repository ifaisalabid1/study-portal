using System.Globalization;

using Microsoft.AspNetCore.Mvc.Rendering;

using StudyPortal.Application.Content;
using StudyPortal.Application.Taxonomy;
using StudyPortal.Domain.Taxonomy;

namespace StudyPortal.Web.Pages.Admin.Resources;

/// <summary>&lt;select&gt; options built from the in-memory taxonomy.</summary>
public static class AdminSelectLists
{
    /// <summary>Every category in tree order, labelled with its full path ("CBSE › Class 10 › Science").</summary>
    /// <param name="resourceParentsOnly">Only subjects and chapters: the categories a resource can live in.</param>
    public static IReadOnlyList<SelectListItem> Categories(TaxonomySnapshot tree, bool resourceParentsOnly) =>
        Build(tree, node => !resourceParentsOnly || node.Kind is CategoryKind.Subject or CategoryKind.Chapter);

    /// <summary>Only chapters, where questions live, labelled with their full path.</summary>
    public static IReadOnlyList<SelectListItem> Chapters(TaxonomySnapshot tree) =>
        Build(tree, node => node.Kind == CategoryKind.Chapter);

    public static IReadOnlyList<SelectListItem> ResourceTypes(TaxonomySnapshot tree)
    {
        ArgumentNullException.ThrowIfNull(tree);
        return [.. tree.ResourceTypes.Select(t => new SelectListItem(t.Name, t.Id.ToString(CultureInfo.InvariantCulture)))];
    }

    public static IReadOnlyList<SelectListItem> Languages { get; } =
        [.. ResourceLanguages.All.Select(language => new SelectListItem(language.Name, language.Code))];

    private static List<SelectListItem> Build(TaxonomySnapshot tree, Func<CategoryNode, bool> include)
    {
        ArgumentNullException.ThrowIfNull(tree);
        var items = new List<SelectListItem>();

        void Walk(CategoryNode node, string parentLabel)
        {
            var label = parentLabel.Length == 0 ? node.Name : $"{parentLabel} › {node.Name}";
            if (include(node))
            {
                items.Add(new SelectListItem(label, node.Id.ToString(CultureInfo.InvariantCulture)));
            }

            foreach (var child in tree.GetChildren(node.Id))
            {
                Walk(child, label);
            }
        }

        foreach (var root in tree.Roots)
        {
            Walk(root, string.Empty);
        }

        return items;
    }

    /// <summary>"CBSE › Class 10 › Science" for one category, or "?" if it is gone.</summary>
    public static string PathLabel(TaxonomySnapshot tree, int categoryId)
    {
        ArgumentNullException.ThrowIfNull(tree);
        var chain = tree.GetAncestorsAndSelf(categoryId);
        return chain.Count == 0 ? "?" : string.Join(" › ", chain.Select(c => c.Name));
    }
}
