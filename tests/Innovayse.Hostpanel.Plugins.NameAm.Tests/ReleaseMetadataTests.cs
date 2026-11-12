using System.Text.Json;
using System.Text.RegularExpressions;
using Innovayse.Hostpanel.Plugins.NameAm.Tests.Fixtures;
using Innovayse.Hostpanel.Plugins.NameAm.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests;

/// <summary>
/// What a release must carry so the marketplace can show it completely: the optional manifest members that state the
/// host range, the permissions, the licence and the documentation and support links, and a <c>CHANGELOG.md</c> section
/// for the version, because the changelog ships inside the signed package and the marketplace takes the release notes
/// of the uploaded version from it. The marketplace refuses a version without notes, so these tests fail first, in this
/// repository, instead of at publish time.
/// </summary>
public sealed class ReleaseMetadataTests
{
    /// <summary>The shortest release notes the marketplace accepts, in characters.</summary>
    private const int MinNotesLength = 10;

    /// <summary>The longest release notes the marketplace accepts, in characters.</summary>
    private const int MaxNotesLength = 10000;

    /// <summary>
    /// The one licence identifier of the plugin: in the manifest, in the README, and agreeing with the LICENSE.
    /// </summary>
    private const string LicenceId = "AGPL-3.0-or-later";

    /// <summary>The permission names a manifest may declare.</summary>
    private static readonly string[] KnownPermissions =
    [
        "process",
        "rawSockets",
        "reflectionEmit",
        "nativeInterop",
        "fileSystem",
    ];

    /// <summary>A strict <c>major.minor.patch</c> version, the only form the host range accepts.</summary>
    private static readonly Regex StrictVersion = new(@"^\d+\.\d+\.\d+$", RegexOptions.CultureInvariant);

    /// <summary>The heading of a released version in the changelog, <c>## [x.y.z]</c>, followed by anything.</summary>
    private static readonly Regex VersionHeading = new(@"^## \[(\d+\.\d+\.\d+)\]", RegexOptions.CultureInvariant);

    /// <summary>Reads a text member of the manifest.</summary>
    /// <param name="manifest">The parsed manifest.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The text, or <see langword="null"/> when the member is missing or is not text.</returns>
    private static string? Text(JsonDocument manifest, string name)
    {
        if (manifest.RootElement.TryGetProperty(name, out var member) && member.ValueKind == JsonValueKind.String)
        {
            return member.GetString();
        }

        return null;
    }

    /// <summary>The LICENSE file is the Affero licence, version 3, and the manifest names that one licence.</summary>
    [Fact]
    public void Manifest_NamesTheLicenceOfTheLicenceFile()
    {
        using var manifest = PluginFiles.ReadManifestDocument();
        var licence = PluginFiles.ReadText("LICENSE");

        licence.Should().Contain("GNU AFFERO GENERAL PUBLIC LICENSE");
        licence.Should().Contain("Version 3");
        Text(manifest, "license").Should().Be(LicenceId);
    }

    /// <summary>
    /// The contributing guide names the same licence identifier as the manifest, so a contribution is released under
    /// the licence the plugin ships with.
    /// </summary>
    [Fact]
    public void Contributing_NamesTheLicenceOfTheManifest()
    {
        using var manifest = PluginFiles.ReadManifestDocument();

        PluginFiles.ReadText("CONTRIBUTING.md").Should().Contain(Text(manifest, "license").Present());
    }

    /// <summary>The notice names the same licence identifier as the manifest.</summary>
    [Fact]
    public void Notice_NamesTheLicenceOfTheManifest()
    {
        using var manifest = PluginFiles.ReadManifestDocument();

        PluginFiles.ReadText("NOTICE").Should().Contain(Text(manifest, "license").Present());
    }

    /// <summary>The README names the same licence identifier as the manifest, so the two cannot disagree.</summary>
    [Fact]
    public void Readme_NamesTheLicenceOfTheManifest()
    {
        using var manifest = PluginFiles.ReadManifestDocument();

        PluginFiles.ReadText("README.md").Should().Contain($"`{Text(manifest, "license")}`");
    }

    /// <summary>
    /// The host range starts at a strict version, and an upper bound, when there is one, is a strict version that is
    /// not below it.
    /// </summary>
    [Fact]
    public void Manifest_DeclaresAStrictHostVersionRange()
    {
        using var manifest = PluginFiles.ReadManifestDocument();
        var minimum = Text(manifest, "minHostVersion");
        var maximum = Text(manifest, "maxHostVersion");

        minimum.Should().MatchRegex(StrictVersion.ToString());
        if (maximum is not null)
        {
            maximum.Should().MatchRegex(StrictVersion.ToString());
            Version.Parse(maximum).Should().BeGreaterThanOrEqualTo(Version.Parse(minimum.Present()));
        }
    }

    /// <summary>
    /// The manifest states its permissions: the list is present and holds only names the marketplace knows.
    /// </summary>
    [Fact]
    public void Manifest_DeclaresItsPermissions()
    {
        using var manifest = PluginFiles.ReadManifestDocument();

        manifest.RootElement.TryGetProperty("permissions", out var permissions).Should().BeTrue(
            "the manifest must state its permissions, even when it needs none");
        permissions.ValueKind.Should().Be(JsonValueKind.Array);
        permissions.EnumerateArray().Select(permission => permission.GetString()).Should().BeSubsetOf(KnownPermissions);
    }

    /// <summary>The documentation link is https and the support link is https or mailto.</summary>
    [Fact]
    public void Manifest_LinksToDocumentationAndSupport()
    {
        using var manifest = PluginFiles.ReadManifestDocument();
        var documentation = Text(manifest, "documentationUrl");
        var support = Text(manifest, "supportUrl");

        documentation.Should().StartWith("https://");
        support.Should().MatchRegex("^(https://|mailto:)");
    }

    /// <summary>
    /// The changelog has a section for the version being released, long enough for the marketplace to accept it as
    /// release notes.
    /// </summary>
    [Fact]
    public void Changelog_HasReleaseNotesForTheVersion()
    {
        using var manifest = PluginFiles.ReadManifestDocument();
        var lines = PluginFiles.ReadLines("CHANGELOG.md");

        // A manifest that keeps a placeholder version (the release workflow fills it from the tag) is checked against
        // the newest section.
        var version = Text(manifest, "version");
        if (version is null or "0.0.0")
        {
            version = lines.Select(line => VersionHeading.Match(line)).First(match => match.Success).Groups[1].Value;
        }

        var heading = "## [" + version + "]";
        var start = Array.FindIndex(lines, line => line.StartsWith(heading, StringComparison.Ordinal));
        start.Should().BeGreaterThanOrEqualTo(0, $"CHANGELOG.md needs a section '{heading}'");

        var section = lines.Skip(start + 1).TakeWhile(line => !line.StartsWith("## ", StringComparison.Ordinal));
        var notes = string.Join('\n', section).Trim();

        notes.Length.Should().BeInRange(MinNotesLength, MaxNotesLength);
    }
}
