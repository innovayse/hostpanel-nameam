using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.NameAm.Domain;
using Innovayse.Hostpanel.Plugins.NameAm.Domain.Enums;
using Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Wire;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Domain;

/// <summary>
/// Every record that holds a secret or a contact detail prints without it, so a log line or an exception message that
/// includes one leaks nothing.
/// </summary>
public sealed class NameAmSecretPrintingTests
{
    /// <summary>The authorization code used by these tests. Invented.</summary>
    private const string Code = "epp-secret-8842";

    /// <summary>A contact, invented.</summary>
    private static readonly RegistrarContact Contact = new(
        "Ani",
        "Hakobyan",
        null,
        "ani@example.test",
        "+374.10123456",
        "1 Main St",
        null,
        "Yerevan",
        "Yerevan",
        "0010",
        "AM");

    /// <summary>The domain of the sample purchases.</summary>
    private static readonly NameAmDomainName SampleDomain = new("example", "am");

    /// <summary>Builds the transfer purchase of the sample domain.</summary>
    /// <returns>The purchase.</returns>
    private static NameAmPurchase Transfer()
    {
        return new NameAmPurchase(
            NameAmPurchaseKind.Transfer,
            SampleDomain,
            1,
            Contact,
            RegistrarRoleContacts.None,
            Code,
            []);
    }

    /// <summary>A purchase hides its authorization code and its contact.</summary>
    [Fact]
    public void Purchase_HidesTheCodeAndTheContact()
    {
        var text = Transfer().ToString();

        text.Should().NotContain(Code).And.NotContain("ani@example.test").And.NotContain("Hakobyan");
    }

    /// <summary>The answer to a read of the code hides it.</summary>
    [Fact]
    public void TransferCode_HidesTheCode()
    {
        new NameAmTransferCode(NameAmLookupOutcome.Found, Code).ToString().Should().NotContain(Code);
    }

    /// <summary>The wire shapes hide the account, the password, the code and the contact.</summary>
    [Fact]
    public void WireShapes_HideWhatTheyCarry()
    {
        var login = new NameAmLoginWire("reseller@example.test", "secret-77", "second-factor").ToString();
        var contact = NameAmWireMapper.ToContact(Contact).ToString();
        var item = NameAmWireMapper.ToItem(Transfer()).ToString();

        login.Should().NotContain("reseller").And.NotContain("secret-77").And.NotContain("second-factor");
        contact.Should().NotContain("ani@example.test").And.NotContain("Hakobyan");
        item.Should().NotContain(Code).And.NotContain("ani@example.test");
    }
}
