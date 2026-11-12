using System.Text.RegularExpressions;
using Innovayse.Hostpanel.Plugins.NameAm.Tests.Fixtures;
using Innovayse.Hostpanel.Plugins.NameAm.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests;

/// <summary>
/// What the marketplace shows for the plugin: the tags in <c>plugin.json</c> and the cover image in the
/// <c>screenshots</c> folder that ships in the package. The marketplace refuses a package whose tags or images break
/// its rules, so these tests fail first, in this repository, instead of at publish time.
/// </summary>
public sealed partial class PluginListingTests
{
    /// <summary>The most tags a manifest may list.</summary>
    private const int MaxTags = 10;

    /// <summary>The largest screenshot the marketplace accepts, in bytes (2 MiB).</summary>
    private const int MaxImageBytes = 2 * 1024 * 1024;

    /// <summary>
    /// The width every cover and screenshot of this plugin is rendered at, in pixels; the SVG sources in <c>design</c>
    /// use the same size.
    /// </summary>
    private const int ImageWidth = 1600;

    /// <summary>The height every cover and screenshot of this plugin is rendered at, in pixels.</summary>
    private const int ImageHeight = 1000;

    /// <summary>The cover file name.</summary>
    private const string CoverFile = "nameam-cover.webp";

    /// <summary>A tag: 2 to 30 lowercase letters, digits or hyphens.</summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex("^[a-z0-9-]{2,30}$", RegexOptions.CultureInvariant)]
    private static partial Regex TagPattern();

    /// <summary>Reads the tags of the manifest as written in the repository.</summary>
    /// <returns>The tags, or an empty list when the manifest lists none.</returns>
    private static List<string> ReadTags()
    {
        using var manifest = PluginFiles.ReadManifestDocument();
        if (!manifest.RootElement.TryGetProperty("tags", out var tags))
        {
            return [];
        }

        return tags.EnumerateArray().Select(tag => tag.GetString() ?? string.Empty).ToList();
    }

    /// <summary>Checks that an image is a real WebP inside the marketplace limits at the pinned size.</summary>
    /// <param name="bytes">The content of the image.</param>
    private static void ShouldBeAMarketplaceImage(byte[] bytes)
    {
        var size = PluginFiles.ReadWebpSize(bytes);

        bytes.Length.Should().BeInRange(1, MaxImageBytes);
        var present = size.Present();
        present.Width.Should().Be(ImageWidth);
        present.Height.Should().Be(ImageHeight);
    }

    /// <summary>The manifest lists one to ten tags, each well formed, none twice.</summary>
    [Fact]
    public void Manifest_ListsWellFormedTags()
    {
        var tags = ReadTags();

        tags.Should().NotBeEmpty();
        tags.Should().HaveCountLessThanOrEqualTo(MaxTags);
        tags.Should().OnlyHaveUniqueItems();
        tags.Should().OnlyContain(tag => TagPattern().IsMatch(tag));
    }

    /// <summary>
    /// The cover is a real WebP image inside the marketplace limits, in the folder that ships in the package.
    /// </summary>
    [Fact]
    public void Cover_IsARealWebpImageWithinTheMarketplaceLimits()
    {
        ShouldBeAMarketplaceImage(PluginFiles.ReadBytes("screenshots", CoverFile));
    }

    /// <summary>
    /// Every image in the screenshots folder is a real WebP inside the marketplace limits, there are at most ten, and
    /// each has its editable SVG source in the design folder.
    /// </summary>
    [Fact]
    public void Screenshots_AreWithinTheMarketplaceLimitsAndHaveSources()
    {
        const int maxScreenshots = 10;
        var files = PluginFiles.Files("screenshots", "*.webp");

        files.Length.Should().BeInRange(2, maxScreenshots);
        foreach (var file in files)
        {
            ShouldBeAMarketplaceImage(PluginFiles.ReadBytes("screenshots", Path.GetFileName(file)));
            var source = Path.GetFileNameWithoutExtension(file) + ".svg";
            PluginFiles.Exists("design", source).Should().BeTrue($"{source} is the editable source of {file}");
        }
    }

    /// <summary>
    /// The editable source of the cover stays in the repository, so the picture can be changed without redrawing it.
    /// </summary>
    [Fact]
    public void Cover_HasItsSvgSource()
    {
        PluginFiles.Exists("design", "nameam-cover.svg").Should().BeTrue();
        PluginFiles.ReadText("design", "nameam-cover.svg").Should().Contain("<svg");
    }
}
