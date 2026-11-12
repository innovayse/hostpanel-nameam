using Innovayse.Hostpanel.Plugins.NameAm.Domain;
using Innovayse.Hostpanel.Plugins.NameAm.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Domain;

/// <summary>Splitting a domain name the way Name.am addresses it.</summary>
public sealed class NameAmDomainNameTests
{
    /// <summary>A name splits into its first label and the suffix after it.</summary>
    /// <param name="name">The name.</param>
    /// <param name="label">The expected label.</param>
    /// <param name="tld">The expected suffix.</param>
    [Theory]
    [InlineData("example.am", "example", "am")]
    [InlineData("example.co.uk", "example", "co.uk")]
    [InlineData(" example.com.am ", "example", "com.am")]
    public void Parse_SplitsTheFirstLabelFromTheSuffix(string name, string label, string tld)
    {
        var parsed = NameAmDomainName.Parse(name);

        parsed.Should().Be(new NameAmDomainName(label, tld));
        parsed.Present().Full.Should().Be($"{label}.{tld}");
    }

    /// <summary>Text that is not a name with a label and a suffix is not a name.</summary>
    /// <param name="name">The text.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("nodots")]
    [InlineData(".am")]
    [InlineData("example.")]
    [InlineData("a..am")]
    [InlineData("exa mple.am")]
    public void Parse_WithTextThatIsNotAName_IsNull(string? name)
    {
        NameAmDomainName.Parse(name).Should().BeNull();
    }
}
