using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Nullref.Common.ModelBases.Attributes;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Sitemap.Models;

/// <summary>One sitemap section and how many 50,000-URL files it has.</summary>
[ReadOnly(true)]
public class SitemapSectionModel : AbstractValidatableModel, IModel
{
    /// <summary>The section name: lowercase letters only, so the file name <c>sitemap-{section}-{page}.xml</c> splits unambiguously.</summary>
    [Required]
    [MaxLength(20)]
    public string Section { get; internal set; } = string.Empty;

    /// <summary>How many files the section has (1-based).</summary>
    [Required]
    public int Pages { get; internal set; }
}

/// <summary>The sitemap index: every section with its file count.</summary>
[ReadOnly(true)]
public class SitemapIndexModel : AbstractValidatableModel, IModel
{
    /// <summary>The site origin the file URLs are built on, no trailing slash.</summary>
    [Required]
    [MaxLength(200)]
    public string BaseUrl { get; internal set; } = string.Empty;

    [Required]
    public List<SitemapSectionModel> Sections { get; internal set; } = [];
}

/// <summary>One URL: a path on the site (leading slash) and, when known, the date it last changed.</summary>
[ReadOnly(true)]
public class SitemapUrlModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(300)]
    public string Path { get; internal set; } = string.Empty;

    /// <summary>The date part only, <c>yyyy-MM-dd</c>.</summary>
    [MaxLength(10)]
    public string? LastModified { get; internal set; }
}

/// <summary>One sitemap file: at most 50,000 URLs.</summary>
[ReadOnly(true)]
public class SitemapPageModel : AbstractValidatableModel, IModel
{
    /// <summary>The site origin the paths are appended to, no trailing slash.</summary>
    [Required]
    [MaxLength(200)]
    public string BaseUrl { get; internal set; } = string.Empty;

    [Required]
    public List<SitemapUrlModel> Urls { get; internal set; } = [];
}
