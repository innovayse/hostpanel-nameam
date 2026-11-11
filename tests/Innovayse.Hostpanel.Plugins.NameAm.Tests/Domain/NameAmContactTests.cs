using Innovayse.Hostpanel.Plugins.NameAm.Domain;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Domain;

/// <summary>
/// The rules for a contact: when it is complete enough to order with, and that it never prints personal data.
/// </summary>
public sealed class NameAmContactTests
{
    /// <summary>A complete contact, invented.</summary>
    private static readonly NameAmContact Complete = new(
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

    /// <summary>The printed form shows the country and nothing personal.</summary>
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
}
