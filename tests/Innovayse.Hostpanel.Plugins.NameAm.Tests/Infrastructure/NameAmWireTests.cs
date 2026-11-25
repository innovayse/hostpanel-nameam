using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.NameAm.Domain;
using Innovayse.Hostpanel.Plugins.NameAm.Domain.Enums;
using Innovayse.Hostpanel.Plugins.NameAm.Infrastructure;
using Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Json;
using Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Wire;
using Innovayse.Hostpanel.Plugins.NameAm.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Infrastructure;

/// <summary>
/// The spelling of Name.am: the addresses, the sign in answer, the product list and the bodies the plugin writes.
/// </summary>
public sealed class NameAmWireTests
{
    /// <summary>An address is the API address and the path, with the query it has and nothing added.</summary>
    [Fact]
    public void Url_IsTheApiAddressAndThePath()
    {
        var connection = new NameAmConnection("a@example.test", "secret", "https://api.name.am.test");

        NameAmEndpoints.Url(connection, "/client/domains?page=2").Should()
            .Be("https://api.name.am.test/client/domains?page=2");
        NameAmEndpoints.Url(connection, "/auth/login").Should().Be("https://api.name.am.test/auth/login");
    }

    /// <summary>A domain path escapes the name, and a blank name is not a path.</summary>
    [Fact]
    public void DomainPath_EscapesTheName()
    {
        NameAmEndpoints.DomainPath("a/b.am").Should().Be("/client/domains/a%2Fb.am");
        var act = () => NameAmEndpoints.DomainPath(" ");

        act.Should().ThrowExactly<ArgumentException>();
    }

    /// <summary>
    /// The token is read with or without the scheme word, and an answer without one reads as no token.
    /// </summary>
    /// <param name="json">The answer.</param>
    /// <param name="expected">The expected token.</param>
    [Theory]
    [InlineData("""{"accessToken":"Bearer abc"}""", "abc")]
    [InlineData("""{"accessToken":"bearer abc"}""", "abc")]
    [InlineData("""{"accessToken":"abc"}""", "abc")]
    [InlineData("""{"accessToken":"Bearer "}""", null)]
    [InlineData("""{"accessToken":7}""", null)]
    [InlineData("""{"message":"no"}""", null)]
    [InlineData("[]", null)]
    public void ReadToken_StripsTheSchemeWord(string json, string? expected)
    {
        using var document = JsonDocument.Parse(json);

        NameAmSignInReader.ReadToken(document.RootElement).Should().Be(expected);
    }

    /// <summary>
    /// The product reader skips what it cannot read, never guesses a term, and reads a price from a number or a string
    /// exactly.
    /// </summary>
    [Fact]
    public void ProductReader_SkipsWhatItCannotRead()
    {
        using var document = JsonDocument.Parse(
            """
            [
              7,
              {"name": 123, "plans": []},
              {"name": "x", "plans": "none"},
              {"name": "am", "plans": [
                {"behavior": "register", "duration": 1, "currentPrice": "5000.50"},
                {"behavior": "RENEW", "duration": 2, "currentPrice": 9000},
                {"behavior": "register", "duration": "two", "currentPrice": 1},
                {"behavior": "register", "duration": 0, "currentPrice": 1},
                {"behavior": "register", "duration": 3, "currentPrice": -1},
                {"behavior": "restore", "duration": 1, "currentPrice": 1},
                {"behavior": "transfer", "duration": 1, "currentPrice": {}}
              ]}
            ]
            """);

        var products = NameAmProductReader.Read(document.RootElement);

        var am = products.Should().ContainSingle().Which;
        am.Tld.Should().Be("am");
        am.Plans.Should().Equal(
            new NameAmPlanPrice(NameAmPurchaseKind.Registration, 1, 5000.50m),
            new NameAmPlanPrice(NameAmPurchaseKind.Renewal, 2, 9000m));
    }

    /// <summary>A product list that is not a list throws.</summary>
    [Fact]
    public void ProductReader_WithAnObject_Throws()
    {
        using var document = JsonDocument.Parse("{}");

        var act = () => NameAmProductReader.Read(document.RootElement);

        act.Should().ThrowExactly<NameAmUnexpectedReplyException>();
    }

    /// <summary>The body of a lock change is the lock alone, in camel case.</summary>
    [Fact]
    public void Update_WritesOnlyTheMemberThatChanges()
    {
        var body = NameAmJson.Write(NameAmWireMapper.ToUpdate(NameAmDomainChange.ForTransferLock(false)));

        body.Should().Be("""{"transferLock":false}""");
    }

    /// <summary>The body of an automatic renewal change is the switch alone.</summary>
    [Fact]
    public void Update_ForAutoRenew_WritesOnlyTheSwitch()
    {
        var body = NameAmJson.Write(NameAmWireMapper.ToUpdate(NameAmDomainChange.ForAutoRenew(true)));

        body.Should().Be("""{"autoRenew":true}""");
    }

    /// <summary>
    /// The change that follows a purchase carries only the switches that were asked for, so a switch that was not asked
    /// for is left as Name.am has it.
    /// </summary>
    /// <param name="whoisPrivacy">Whether privacy is asked for.</param>
    /// <param name="autoRenew">Whether the renewal is asked for.</param>
    /// <param name="expected">The body.</param>
    [Theory]
    [InlineData(true, false, """{"whoIsPrivacyStatus":true}""")]
    [InlineData(false, true, """{"autoRenew":true}""")]
    [InlineData(true, true, """{"whoIsPrivacyStatus":true,"autoRenew":true}""")]
    public void Update_ForPurchaseSettings_WritesOnlyTheSwitchesAskedFor(
        bool whoisPrivacy,
        bool autoRenew,
        string expected)
    {
        var change = NameAmDomainChange.ForPurchaseSettings(whoisPrivacy, autoRenew);

        NameAmJson.Write(NameAmWireMapper.ToUpdate(change)).Should().Be(expected);
    }

    /// <summary>
    /// A contact change sends the registrant, the roles the host gives, and the registrant again for each role it gives
    /// none for.
    /// </summary>
    [Fact]
    public void Update_ForContact_SendsEachRoleItsOwnContact()
    {
        var billing = NameAmSamples.Contact with { FirstName = "Bill" };
        var roles = new RegistrarRoleContacts(null, null, billing);

        var change = NameAmDomainChange.ForContact(NameAmSamples.Contact, roles);
        var body = JsonNode.Parse(NameAmJson.Write(NameAmWireMapper.ToUpdate(change))).Present();

        ((string?)body["registrantContacts"].Present()["firstName"]).Should().Be("Ani");
        ((string?)body["administrativeContacts"].Present()["firstName"]).Should().Be("Ani");
        ((string?)body["technicalContacts"].Present()["firstName"]).Should().Be("Ani");
        ((string?)body["billingContacts"].Present()["firstName"]).Should().Be("Bill");
    }

    /// <summary>The DNSSEC body lists each record in force, and an empty set is sent as an empty list.</summary>
    [Fact]
    public void Update_ForDnsSec_WritesTheRecordsAndAnEmptySetAsAnEmptyList()
    {
        var record = new RegistrarDsRecord(12345, 13, 2, "49FD46E6C4B45C55D4AC69E9");

        var set = NameAmJson.Write(NameAmWireMapper.ToUpdate(NameAmDomainChange.ForDnsSec([record])));
        var cleared = NameAmJson.Write(NameAmWireMapper.ToUpdate(NameAmDomainChange.ForDnsSec([])));

        set.Should().Be(
            """{"dnsSec":[{"validity":true,"tag":12345,"algorithm":13,"digestType":2,"digest":"49FD46E6C4B45C55D4AC69E9"}]}""");
        cleared.Should().Be("""{"dnsSec":[]}""");
    }

    /// <summary>A zone body sends every record as a create and keeps the priority key even when it is null.</summary>
    [Fact]
    public void Update_WritesTheZoneAsCreatesWithTheNullPriority()
    {
        var web = new NameAmZoneRecord("A", "www", "192.0.2.1", 300, null);
        var mail = new NameAmZoneRecord("MX", "@", "mail", 60, 10);
        var zone = new NameAmZone([web, mail]);

        var body = NameAmJson.Write(NameAmWireMapper.ToUpdate(NameAmDomainChange.ForZone(zone)));

        body.Should().Be(
            """{"records":[{"type":"A","name":"www","content":"192.0.2.1","""
            + "\"ttl\":300,\"action\":\"CREATE\",\"priority\":null},"
            + """{"type":"MX","name":"@","content":"mail","ttl":60,"action":"CREATE","priority":10}]}""");
    }

    /// <summary>
    /// A renewal item has the renew plan and no contact, and a registration without nameservers leaves them out.
    /// </summary>
    [Fact]
    public void Item_ForARenewal_HasThePlanAndNoContact()
    {
        var domain = new NameAmDomainName("example", "am");
        var purchase = new NameAmPurchase(
            NameAmPurchaseKind.Renewal,
            domain,
            3,
            null,
            RegistrarRoleContacts.None,
            null,
            []);

        var body = NameAmJson.Write(NameAmWireMapper.ToItem(purchase));

        body.Should().Be(
            """{"name":"am","type":"domain_renew","domain":"example.am","plan":{"_id":"3_year_renew"}}""");
    }

    /// <summary>The error of a status that is not a success holds the number and nothing Name.am said.</summary>
    [Fact]
    public void Reply_RequireSuccess_ThrowsAFixedPhrase()
    {
        var act = () => new NameAmReply(HttpStatusCode.BadGateway, "secret-body-text").RequireSuccess();

        var thrown = act.Should().ThrowExactly<NameAmUnexpectedReplyException>().Which;
        thrown.Message.Should().Be("Name.am answered a status that settles nothing for this call. HTTP 502.");
        thrown.Kind.Should().Be(NameAmUnexpectedKind.UnexpectedStatus);
    }

    /// <summary>A success status passes the check and a body is left alone.</summary>
    [Fact]
    public void Reply_RequireSuccess_AcceptsASuccess()
    {
        var act = () => new NameAmReply(HttpStatusCode.Created, string.Empty).RequireSuccess();

        act.Should().NotThrow();
    }

    /// <summary>A date is read with the invariant culture and as UTC when it names no offset.</summary>
    [Fact]
    public void Date_ReadsUtcWithoutAnOffset()
    {
        var expected = new DateTimeOffset(2031, 3, 15, 0, 0, 0, TimeSpan.Zero);

        NameAmDate.Parse("2031-03-15T00:00:00").Should().Be(expected);
        NameAmDate.Parse("2031-03-15T04:00:00+04:00").Should().Be(expected);
        NameAmDate.Parse("soon").Should().BeNull();
        NameAmDate.Parse(null).Should().BeNull();
    }
}
