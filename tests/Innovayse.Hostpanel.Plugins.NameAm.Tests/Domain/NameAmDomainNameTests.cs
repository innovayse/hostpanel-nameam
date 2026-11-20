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

    /// <summary>A name is written in lower case, so a name in capitals is the same domain.</summary>
    /// <param name="name">The name.</param>
    /// <param name="full">The expected normalized name.</param>
    [Theory]
    [InlineData("Example.AM", "example.am")]
    [InlineData("EXAMPLE.Com.Am", "example.com.am")]
    public void Parse_WritesTheNameInLowerCase(string name, string full)
    {
        NameAmDomainName.Parse(name).Present().Full.Should().Be(full);
    }

    /// <summary>
    /// A label in the Armenian script, or any other non ASCII script, is converted to its ASCII form, whatever its
    /// case, so check, register, transfer and renew use one name.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="full">The expected normalized name.</param>
    [Theory]
    [InlineData("example.\u0570\u0561\u0575", "example.xn--y9a3aq")]
    [InlineData("Example.\u0540\u0531\u0545", "example.xn--y9a3aq")]
    [InlineData("example.xn--y9a3aq", "example.xn--y9a3aq")]
    [InlineData("B\u00fccher.am", "xn--bcher-kva.am")]
    public void Parse_ConvertsANonAsciiLabelToItsAsciiForm(string name, string full)
    {
        var parsed = NameAmDomainName.Parse(name).Present();

        parsed.Full.Should().Be(full);
        parsed.Tld.Should().Be(full[(full.IndexOf('.') + 1)..]);
    }

    /// <summary>A name whose label breaks the label rules is not a name.</summary>
    /// <param name="name">The text.</param>
    [Theory]
    [InlineData("-example.am")]
    [InlineData("example-.am")]
    [InlineData("exa_mple.am")]
    [InlineData("exa/mple.am")]
    [InlineData("example.a m")]
    public void Parse_WithALabelThatBreaksTheRules_IsNull(string name)
    {
        NameAmDomainName.Parse(name).Should().BeNull();
    }

    /// <summary>A label of 63 characters is the longest, and a name of more than 253 characters is too long.</summary>
    [Fact]
    public void Parse_EnforcesTheLengthLimits()
    {
        var longest = new string('a', NameAmDomainName.MaxLabelLength);
        var tooLongLabel = new string('a', NameAmDomainName.MaxLabelLength + 1);
        var labels = string.Join('.', Enumerable.Repeat(longest, 5));

        NameAmDomainName.Parse($"{longest}.am").Should().NotBeNull();
        NameAmDomainName.Parse($"{tooLongLabel}.am").Should().BeNull();
        NameAmDomainName.Parse(labels).Should().BeNull();
    }

    /// <summary>Normalizing gives the same text a name is compared in, and nothing for a text that is not a name.</summary>
    [Fact]
    public void Normalize_WritesTheComparedForm()
    {
        NameAmDomainName.Normalize(" Example.AM ").Should().Be("example.am");
        NameAmDomainName.Normalize("nodots").Should().BeNull();
        NameAmDomainName.Normalize(null).Should().BeNull();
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
