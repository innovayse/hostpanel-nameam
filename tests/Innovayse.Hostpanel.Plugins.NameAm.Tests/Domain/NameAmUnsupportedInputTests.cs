using Innovayse.Hostpanel.Plugins.NameAm.Domain;
using Innovayse.Hostpanel.Plugins.NameAm.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Domain;

/// <summary>
/// The one check that decides whether a registration, a transfer or a contact change asks for something Name.am has no
/// documented field for: extended attributes.
/// </summary>
public sealed class NameAmUnsupportedInputTests
{
    /// <summary>A context without extended attributes asks for nothing unsupported.</summary>
    [Fact]
    public void AsksForExtendedAttributes_WithNone_IsFalse()
    {
        NameAmUnsupportedInput.AsksForExtendedAttributes(new Dictionary<string, string>()).Should().BeFalse();
    }

    /// <summary>An extended attribute is asked for.</summary>
    [Fact]
    public void AsksForExtendedAttributes_WithOne_IsTrue()
    {
        NameAmUnsupportedInput.AsksForExtendedAttributes(NameAmSamples.ExtendedAttributes).Should().BeTrue();
    }
}
