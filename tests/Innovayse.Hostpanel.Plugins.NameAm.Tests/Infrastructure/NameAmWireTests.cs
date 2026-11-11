using System.Text.Json;
using Innovayse.Hostpanel.Plugins.NameAm.Domain;
using Innovayse.Hostpanel.Plugins.NameAm.Domain.Enums;
using Innovayse.Hostpanel.Plugins.NameAm.Infrastructure;
using Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Json;
using Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Wire;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Infrastructure;

/// <summary>
/// The spelling of Name.am: the addresses, the sign in answer, the product list and the bodies the plugin writes.
/// </summary>
public sealed class NameAmWireTests
{
    /// <summary>
    /// An address is the API address and the path, and in test
    /// mode carries the test parameter after any existing query.
    /// </summary>
    [Fact]
    public void Url_AddsTheTestParameterOnlyInTestMode()
    {
        var live = new NameAmConnection("a@example.test", "secret", "https://api.name.am.test", false);
        var test = live with { TestMode = true };

        NameAmEndpoints.Url(live, "/client/domains?page=2").Should()
            .Be("https://api.name.am.test/client/domains?page=2");
        NameAmEndpoints.Url(test, "/client/domains?page=2").Should()
            .Be("https://api.name.am.test/client/domains?page=2&testmode=1");
        NameAmEndpoints.Url(test, "/auth/login").Should().Be("https://api.name.am.test/auth/login?testmode=1");
    }

    /// <summary>A domain path escapes the name, and a blank name is not a path.</summary>
    [Fact]
    public void DomainPath_EscapesTheName()
    {
        NameAmEndpoints.DomainPath("a/b.am").Should().Be("/client/domains/a%2Fb.am");
        var act = () => NameAmEndpoints.DomainPath(" ");

        act.Should().Throw<ArgumentException>();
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
    /// The product reader skips what it cannot read, never guesses
    /// a term, and reads a price from a number or a string exactly.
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

        act.Should().Throw<InvalidOperationException>();
    }

    /// <summary>The body of a lock change is the lock alone, in camel case.</summary>
    [Fact]
    public void Update_WritesOnlyTheMemberThatChanges()
    {
        var body = NameAmJson.Write(NameAmWireMapper.ToUpdate(NameAmDomainChange.ForTransferLock(false)));

        body.Should().Be("""{"transferLock":false}""");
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
        var purchase = new NameAmPurchase(NameAmPurchaseKind.Renewal, domain, 3, null, null, []);

        var body = NameAmJson.Write(NameAmWireMapper.ToItem(purchase));

        body.Should().Be(
            """{"name":"am","type":"domain_renew","domain":"example.am","plan":{"_id":"3_year_renew"}}""");
    }

    /// <summary>
    /// A reply is a success for 2xx, a definite refusal for 4xx other
    /// than a timeout or a rate limit, and anything else is unknown.
    /// </summary>
    [Fact]
    public void Reply_ClassifiesTheStatus()
    {
        new NameAmReply(System.Net.HttpStatusCode.Created, string.Empty).IsSuccess.Should().BeTrue();
        new NameAmReply(System.Net.HttpStatusCode.BadRequest, string.Empty).IsDefiniteRefusal.Should().BeTrue();
        new NameAmReply(System.Net.HttpStatusCode.RequestTimeout, string.Empty).IsDefiniteRefusal.Should().BeFalse();
        new NameAmReply(System.Net.HttpStatusCode.TooManyRequests, string.Empty).IsDefiniteRefusal.Should().BeFalse();
        new NameAmReply(System.Net.HttpStatusCode.BadGateway, string.Empty).IsDefiniteRefusal.Should().BeFalse();
    }

    /// <summary>The error of a failed status holds the number and nothing Name.am said.</summary>
    [Fact]
    public void Reply_EnsureSuccess_ThrowsAFixedPhrase()
    {
        var act = () => new NameAmReply(System.Net.HttpStatusCode.BadGateway, "secret-body-text").EnsureSuccess();

        act.Should().Throw<HttpRequestException>().Which.Message.Should().Be("Name.am answered HTTP 502.");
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
