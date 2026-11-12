using Innovayse.Hostpanel.Plugins.NameAm.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests;

/// <summary>
/// Who owns and publishes the plugin, pinned in the files that state it: Innovayse is the owner, and the notice names
/// the years and the holder of the host the code was moved out of, and the Hostpanel contributors whose code it is. The
/// licence itself is pinned in <see cref="ReleaseMetadataTests"/>.
/// </summary>
public sealed class OwnershipTests
{
    /// <summary>
    /// The notice names the holder with the origin years, and the Hostpanel contributors for the portions they wrote.
    /// </summary>
    [Fact]
    public void Notice_NamesInnovayseAndTheHostpanelContributors()
    {
        var notice = PluginFiles.ReadText("NOTICE");

        notice.Should().Contain("Copyright (c) 2024-2026 Innovayse LLC");
        notice.Should().Contain("Hostpanel contributors");
    }

    /// <summary>The build properties name Innovayse as company and author, and the notice holder as
    /// copyright.</summary>
    [Fact]
    public void BuildProperties_NameInnovayseAsTheOwner()
    {
        var props = PluginFiles.ReadText("Directory.Build.props");

        props.Should().Contain("<Company>Innovayse</Company>");
        props.Should().Contain("<Authors>Innovayse</Authors>");
        props.Should().Contain("<Copyright>Copyright (c) 2024-2026 Innovayse LLC</Copyright>");
    }

    /// <summary>The README names Innovayse as the owner and publisher.</summary>
    [Fact]
    public void Readme_NamesInnovayseAsTheOwnerAndPublisher()
    {
        PluginFiles.ReadText("README.md").Should().Contain("Owned and published by Innovayse");
    }
}
