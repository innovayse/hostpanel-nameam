using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.NameAm.Domain;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Domain;

/// <summary>
/// What Name.am requires of a contact before it is ordered with: the checks run on the contact type of the SDK, the one
/// contact model of the plugin.
/// </summary>
public sealed class NameAmContactChecksTests
{
    /// <summary>A complete contact, invented.</summary>
    private static readonly RegistrarContact Complete = new(
        "Ani",
        "Hakobyan",
        null,
        "ani@example.test",
        "+374.10123456",
        "1 Main St",
        null,
        "Yerevan",
        string.Empty,
        "0010",
        "AM");

    /// <summary>
    /// A contact with every required detail is complete, with or without a state and a second address line.
    /// </summary>
    [Fact]
    public void IsCompleteForPurchase_WithEveryRequiredDetail_IsTrue()
    {
        Complete.IsCompleteForPurchase().Should().BeTrue();
    }

    /// <summary>A contact missing any required detail is not complete.</summary>
    /// <param name="member">The member that is blank.</param>
    [Theory]
    [InlineData("FirstName")]
    [InlineData("LastName")]
    [InlineData("Email")]
    [InlineData("Phone")]
    [InlineData("Address1")]
    [InlineData("City")]
    [InlineData("PostalCode")]
    [InlineData("Country")]
    public void IsCompleteForPurchase_WithABlankRequiredDetail_IsFalse(string member)
    {
        var contact = member switch
        {
            "FirstName" => Complete with { FirstName = " " },
            "LastName" => Complete with { LastName = string.Empty },
            "Email" => Complete with { Email = " " },
            "Phone" => Complete with { Phone = string.Empty },
            "Address1" => Complete with { Address1 = " " },
            "City" => Complete with { City = string.Empty },
            "PostalCode" => Complete with { PostalCode = " " },
            _ => Complete with { Country = string.Empty },
        };

        contact.IsCompleteForPurchase().Should().BeFalse();
    }

    /// <summary>The printed form of the contact shows the country and nothing personal.</summary>
    [Fact]
    public void ToString_MasksThePersonalData()
    {
        var text = (Complete with { Organization = "Example LLC", Address2 = "Flat 2" }).ToString();

        text.Should()
            .NotContain("Ani").And.NotContain("Hakobyan").And.NotContain("ani@example.test").And.NotContain("+374")
            .And.NotContain("Main St").And.NotContain("Yerevan").And.NotContain("0010").And.NotContain("Example LLC")
                .And.NotContain("Flat 2")
            .And.Contain("Country = AM");
    }

    /// <summary>Roles with no contact, and roles whose contacts are all complete, are complete.</summary>
    [Fact]
    public void AreCompleteForPurchase_WithNoContactOrCompleteOnes_IsTrue()
    {
        RegistrarRoleContacts.None.AreCompleteForPurchase().Should().BeTrue();
        new RegistrarRoleContacts(Complete, Complete, Complete).AreCompleteForPurchase().Should().BeTrue();
    }

    /// <summary>A role whose contact is not complete makes the roles incomplete, whichever the role.</summary>
    /// <param name="role">The role that holds the broken contact: admin, technical or billing.</param>
    [Theory]
    [InlineData("admin")]
    [InlineData("technical")]
    [InlineData("billing")]
    public void AreCompleteForPurchase_WithAnIncompleteRole_IsFalse(string role)
    {
        var broken = Complete with { Email = string.Empty };
        var roles = role switch
        {
            "admin" => new RegistrarRoleContacts(broken, null, null),
            "technical" => new RegistrarRoleContacts(null, broken, null),
            _ => new RegistrarRoleContacts(null, null, broken),
        };

        roles.AreCompleteForPurchase().Should().BeFalse();
    }
}
