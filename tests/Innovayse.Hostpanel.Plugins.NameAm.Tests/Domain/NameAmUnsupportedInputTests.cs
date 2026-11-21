using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.NameAm.Domain;
using Innovayse.Hostpanel.Plugins.NameAm.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Domain;

/// <summary>
/// The one check that decides whether a registration, a transfer or a contact change asks for something Name.am cannot
/// carry: extended attributes, or a contact of another role that differs from the registrant.
/// </summary>
public sealed class NameAmUnsupportedInputTests
{
    /// <summary>A context without role contacts and extended attributes asks for nothing unsupported.</summary>
    [Fact]
    public void IsAsked_WithNothingExtra_IsFalse()
    {
        var asked = NameAmUnsupportedInput.IsAsked(
            NameAmSamples.Contact,
            RegistrarRoleContacts.None,
            new Dictionary<string, string>());

        asked.Should().BeFalse();
    }

    /// <summary>A role contact equal to the registrant is the same as no role contact.</summary>
    [Fact]
    public void IsAsked_WithRolesEqualToTheRegistrant_IsFalse()
    {
        var roles = new RegistrarRoleContacts(NameAmSamples.Contact, NameAmSamples.Contact, NameAmSamples.Contact);

        var asked = NameAmUnsupportedInput.IsAsked(NameAmSamples.Contact, roles, new Dictionary<string, string>());

        asked.Should().BeFalse();
    }

    /// <summary>An extended attribute is asked for.</summary>
    [Fact]
    public void IsAsked_WithAnExtendedAttribute_IsTrue()
    {
        var asked = NameAmUnsupportedInput.IsAsked(
            NameAmSamples.Contact,
            RegistrarRoleContacts.None,
            NameAmSamples.ExtendedAttributes);

        asked.Should().BeTrue();
    }

    /// <summary>A role contact that differs from the registrant is asked for, whichever the role.</summary>
    /// <param name="role">The role that differs: admin, technical or billing.</param>
    [Theory]
    [InlineData("admin")]
    [InlineData("technical")]
    [InlineData("billing")]
    public void IsAsked_WithARoleThatDiffersFromTheRegistrant_IsTrue(string role)
    {
        var other = NameAmSamples.Contact with { FirstName = "Other" };
        var roles = role switch
        {
            "admin" => new RegistrarRoleContacts(other, null, null),
            "technical" => new RegistrarRoleContacts(null, other, null),
            _ => new RegistrarRoleContacts(null, null, other),
        };

        var asked = NameAmUnsupportedInput.IsAsked(NameAmSamples.Contact, roles, new Dictionary<string, string>());

        asked.Should().BeTrue();
    }
}
