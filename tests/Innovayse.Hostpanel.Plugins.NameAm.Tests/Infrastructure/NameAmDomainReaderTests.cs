using System.Text.Json;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.NameAm.Domain;
using Innovayse.Hostpanel.Plugins.NameAm.Domain.Enums;
using Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Json;
using Innovayse.Hostpanel.Plugins.NameAm.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Infrastructure;

/// <summary>
/// Reading the domain list and the availability answer of Name.am, including the shapes that must not read as "no such
/// domain".
/// </summary>
public sealed class NameAmDomainReaderTests
{
    /// <summary>Finds a domain on a page.</summary>
    /// <param name="json">The page.</param>
    /// <param name="name">The domain name.</param>
    /// <returns>The domain, or <see langword="null"/>.</returns>
    private static NameAmDomain? Find(string json, string name)
    {
        using var document = JsonDocument.Parse(json);
        return NameAmDomainReader.Find(document.RootElement, name);
    }

    /// <summary>Reads the parts of a zone record that the tests compare.</summary>
    /// <param name="record">The record.</param>
    /// <returns>The type, host, value, time to live and priority.</returns>
    private static (string Type, string Host, string Value, int Ttl, int? Priority) ReadRecord(NameAmZoneRecord record)
    {
        return (record.Type, record.Host, record.Value, record.Ttl, record.Priority);
    }

    /// <summary>
    /// A domain is found by its label and suffix, whatever the case, and its status, dates, contact and zone are read.
    /// </summary>
    [Fact]
    public void Find_ReadsTheWholeEntry()
    {
        var domain = Find(
            """
            {"docs":[
              {"domain":"other","tld":"am","status":"active"},
              {"domain":"Example","tld":"AM","status":"Active",
               "registered":"2024-03-15T00:00:00","expiration":"2027-03-15T00:00:00",
               "registrantContacts":{"firstName":"Ani","lastName":"Hakobyan","zip":"0010"},
               "records":[{"type":"A","name":"www","content":"192.0.2.1","ttl":300,"priority":null},
                          {"type":"MX","content":"mail.example.test","ttl":60,"priority":10}]}]}
            """,
            "example.am").Present();

        domain.IsActive.Should().BeTrue();
        domain.RegisteredAt.Should().Be(new DateTimeOffset(2024, 3, 15, 0, 0, 0, TimeSpan.Zero));
        domain.ExpiresAt.Should().Be(new DateTimeOffset(2027, 3, 15, 0, 0, 0, TimeSpan.Zero));
        domain.Registrant.Present().PostalCode.Should().Be("0010");
        domain.HasUnreadableRecords.Should().BeFalse();
        var records = domain.Zone.Records.Select(ReadRecord);
        records.Should().Equal(
            ("A", "www", "192.0.2.1", 300, (int?)null),
            ("MX", "@", "mail.example.test", 60, (int?)10));
    }

    /// <summary>A domain that is not on the page is not found, and a pending one is not active.</summary>
    [Fact]
    public void Find_ReturnsNullForAnotherDomain_AndReadsPendingAsNotActive()
    {
        const string pending = """{"docs":[{"domain":"example","tld":"am","status":"pending","records":[]}]}""";

        Find("""{"docs":[{"domain":"other","tld":"am"}]}""", "example.am").Should().BeNull();
        Find(pending, "example.am").Present().IsActive.Should().BeFalse();
    }

    /// <summary>
    /// A domain Name.am lists in the Armenian script is found by the ASCII form the plugin works with, and the other way
    /// round, whatever the case.
    /// </summary>
    [Fact]
    public void Find_MatchesAnArmenianNameInEitherForm()
    {
        const string listedInScript = """{"docs":[{"domain":"Example","tld":"\u0540\u0531\u0545","status":"active"}]}""";
        const string listedAscii = """{"docs":[{"domain":"example","tld":"xn--y9a3aq","status":"active"}]}""";

        Find(listedInScript, "example.xn--y9a3aq").Should().NotBeNull();
        Find(listedAscii, "example.xn--y9a3aq").Should().NotBeNull();
        Find(listedAscii, "other.xn--y9a3aq").Should().BeNull();
    }

    /// <summary>An empty organisation or second address line of the contact is absent, as the host stores it.</summary>
    [Fact]
    public void Find_ReadsAnEmptyOptionalLineOfTheContactAsAbsent()
    {
        var domain = Find(
            """
            {"docs":[{"domain":"example","tld":"am",
             "registrantContacts":{"firstName":"Ani","organization":"","address2":"","lastName":"Hakobyan"}}]}
            """,
            "example.am").Present();

        var contact = domain.Registrant.Present();
        contact.Organization.Should().BeNull();
        contact.Address2.Should().BeNull();
    }

    /// <summary>Dates that cannot be read are absent, never a guess.</summary>
    [Fact]
    public void Find_WithUnreadableDates_ReadsThemAsAbsent()
    {
        const string page =
            """{"docs":[{"domain":"example","tld":"am","registered":"soon","expiration":7,"records":[]}]}""";

        var domain = Find(page, "example.am").Present();

        domain.RegisteredAt.Should().BeNull();
        domain.ExpiresAt.Should().BeNull();
    }

    /// <summary>
    /// A record that cannot be read, or a list of records that is absent, marks the zone as unreadable.
    /// </summary>
    /// <param name="records">
    /// The text that follows the label and suffix in the entry: a records member, or empty to leave it out.
    /// </param>
    [Theory]
    [InlineData(",\"records\":[{\"type\":\"A\",\"name\":\"www\"}]")]
    [InlineData(",\"records\":[{\"type\":\"A\",\"content\":\"192.0.2.1\",\"ttl\":\"soon\"}]")]
    [InlineData(",\"records\":[{\"type\":\"MX\",\"content\":\"mail\",\"priority\":\"ten\"}]")]
    [InlineData(",\"records\":[7]")]
    [InlineData(",\"records\":{}")]
    [InlineData("")]
    public void Find_WithAZoneItCannotReadSafely_MarksItUnreadable(string records)
    {
        var json = "{\"docs\":[{\"domain\":\"example\",\"tld\":\"am\"" + records + "}]}";

        Find(json, "example.am").Present().HasUnreadableRecords.Should().BeTrue();
    }

    /// <summary>A page that is not a list of domains is not read as "no such domain".</summary>
    /// <param name="json">The page.</param>
    [Theory]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{"docs":{}}""")]
    [InlineData("7")]
    public void Find_WithAPageThatIsNotTheApi_Throws(string json)
    {
        var act = () => Find(json, "example.am");

        act.Should().ThrowExactly<NameAmUnexpectedReplyException>().Which.Kind.Should().Be(NameAmUnexpectedKind.NotApi);
    }

    /// <summary>
    /// The next page is known from the flag, or from the page count when there is no flag, and a list without paging is
    /// one page.
    /// </summary>
    /// <param name="json">The page.</param>
    /// <param name="page">The page that was read.</param>
    /// <param name="expected">Whether another page follows.</param>
    [Theory]
    [InlineData("""{"hasNextPage":true,"totalPages":1}""", 1, true)]
    [InlineData("""{"hasNextPage":false,"totalPages":5}""", 1, false)]
    [InlineData("""{"totalPages":3}""", 2, true)]
    [InlineData("""{"totalPages":3}""", 3, false)]
    [InlineData("""{"docs":[]}""", 1, false)]
    [InlineData("[]", 1, false)]
    public void HasNextPage_ReadsTheFlagThenTheCount(string json, int page, bool expected)
    {
        using var document = JsonDocument.Parse(json);

        NameAmDomainReader.HasNextPage(document.RootElement, page).Should().Be(expected);
    }

    /// <summary>
    /// A page is read into names and expiry dates: a label and a suffix are joined and written in the normalized form,
    /// a full name is kept and an unreadable expiry is absent.
    /// </summary>
    [Fact]
    public void ReadPage_ReadsTheNamesAndExpiryDates()
    {
        using var document = JsonDocument.Parse(
            """
            {"docs":[
              {"domain":"Example","tld":"AM","expiration":"2027-03-15T00:00:00"},
              {"domain":"full.am","expiration":"not a date"},
              {"domain":"Second","tld":"AM"}],
             "hasNextPage":true}
            """);

        var page = NameAmDomainReader.ReadPage(document.RootElement, 1);

        page.Domains.Should().Equal(
            new NameAmListedDomain("example.am", new DateTimeOffset(2027, 3, 15, 0, 0, 0, TimeSpan.Zero)),
            new NameAmListedDomain("full.am", null),
            new NameAmListedDomain("second.am", null));
        page.HasNext.Should().BeTrue();
    }

    /// <summary>The last page, as the count of pages tells it, has no next page.</summary>
    [Fact]
    public void ReadPage_OnTheLastPage_HasNoNext()
    {
        using var document = JsonDocument.Parse("""{"docs":[],"totalPages":2}""");

        var page = NameAmDomainReader.ReadPage(document.RootElement, 2);

        page.Domains.Should().BeEmpty();
        page.HasNext.Should().BeFalse();
    }

    /// <summary>
    /// Name.am sends the full name in "domain" and repeats the suffix in "tld"; the name is read once, never with the
    /// suffix twice, both in the list and when a domain is looked up.
    /// </summary>
    [Fact]
    public void ReadPage_AndFind_ReadAFullNameWithItsSuffixRepeatedOnce()
    {
        const string json = """{"docs":[{"domain":"artstone.am","tld":"am","status":"active","expiration":"2027-03-05T00:00:00"}]}""";
        using var document = JsonDocument.Parse(json);

        var page = NameAmDomainReader.ReadPage(document.RootElement, 1);

        page.Domains.Should().Equal(new NameAmListedDomain("artstone.am", new DateTimeOffset(2027, 3, 5, 0, 0, 0, TimeSpan.Zero)));
        Find(json, "artstone.am").Should().NotBeNull();
    }

    /// <summary>An entry without a name or with an invalid one is not dropped: the page is not the API.</summary>
    /// <param name="entry">The entry.</param>
    [Theory]
    [InlineData("""{"tld":"am"}""")]
    [InlineData("""{"domain":"no suffix"}""")]
    public void ReadPage_WithAnEntryThatHasNoValidName_Throws(string entry)
    {
        using var document = JsonDocument.Parse($$"""{"docs":[{{entry}}]}""");

        var act = () => NameAmDomainReader.ReadPage(document.RootElement, 1);

        act.Should().ThrowExactly<NameAmUnexpectedReplyException>().Which.Kind.Should().Be(NameAmUnexpectedKind.NotApi);
    }

    /// <summary>A page that is not a list of domains is not read as an empty list.</summary>
    /// <param name="json">The page.</param>
    [Theory]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{"docs":{}}""")]
    public void ReadPage_WithAPageThatIsNotTheApi_Throws(string json)
    {
        using var document = JsonDocument.Parse(json);

        var act = () => NameAmDomainReader.ReadPage(document.RootElement, 1);

        act.Should().ThrowExactly<NameAmUnexpectedReplyException>().Which.Kind.Should().Be(NameAmUnexpectedKind.NotApi);
    }

    /// <summary>
    /// The availability answer is read for the name asked about, and a name it does not mention is not available.
    /// </summary>
    [Fact]
    public void ReadAvailability_ReadsTheAnswerForTheName()
    {
        const string answer = """[{"domain":"other.am","available":true},{"domain":"Example.am","available":true}]""";
        using var document = JsonDocument.Parse(answer);

        NameAmDomainReader.ReadAvailability(document.RootElement, "example.am").IsAvailable.Should().BeTrue();
        NameAmDomainReader.ReadAvailability(document.RootElement, "third.am").Should().Be(NameAmAvailability.NotOffered);
    }

    /// <summary>
    /// The availability answer is also read as the map keyed by the name that the documentation of Name.am shows, with
    /// the premium and validity flags it carries.
    /// </summary>
    [Fact]
    public void ReadAvailability_ReadsTheMapOfTheDocumentation()
    {
        const string answer = """
            {"gold.xyz":{"domain":"gold.xyz","available":true,"premium":true,"valid":true,"tld":"xyz","price":1.98},
             "bad.xyz":{"domain":"bad.xyz","available":false,"premium":false,"valid":false}}
            """;
        using var document = JsonDocument.Parse(answer);

        NameAmDomainReader.ReadAvailability(document.RootElement, "gold.xyz")
            .Should().Be(new NameAmAvailability(true, true, true));
        NameAmDomainReader.ReadAvailability(document.RootElement, "bad.xyz")
            .Should().Be(new NameAmAvailability(false, false, false));
    }

    /// <summary>
    /// An entry of the map form that states no <c>domain</c> member is still read for the name it is keyed by, so a
    /// name the answer does answer for is not reported as not offered.
    /// </summary>
    [Fact]
    public void ReadAvailability_InTheMapWithoutADomainMember_FallsBackToTheKey()
    {
        const string answer = """{"gold.xyz":{"available":true,"premium":true},"bad.xyz":{"available":false}}""";
        using var document = JsonDocument.Parse(answer);

        NameAmDomainReader.ReadAvailability(document.RootElement, "gold.xyz")
            .Should().Be(new NameAmAvailability(true, true, true));
        NameAmDomainReader.ReadAvailability(document.RootElement, "bad.xyz")
            .Should().Be(new NameAmAvailability(false, false, true));
        NameAmDomainReader.ReadAvailability(document.RootElement, "other.xyz")
            .Should().Be(NameAmAvailability.NotOffered);
    }

    /// <summary>
    /// A flag the entry does not state reads as not premium and as valid, because Name.am states a fact only when it
    /// has one.
    /// </summary>
    [Fact]
    public void ReadAvailability_WithoutTheFlags_ReadsNotPremiumAndValid()
    {
        using var document = JsonDocument.Parse("""[{"domain":"free.am","available":true}]""");

        NameAmDomainReader.ReadAvailability(document.RootElement, "free.am")
            .Should().Be(new NameAmAvailability(true, false, true));
    }

    /// <summary>An answer that is neither a list nor a map is not the API and throws.</summary>
    /// <param name="json">The answer.</param>
    [Theory]
    [InlineData("\"none\"")]
    [InlineData("7")]
    [InlineData("null")]
    public void ReadAvailability_WithAnAnswerThatIsNotTheApi_Throws(string json)
    {
        using var document = JsonDocument.Parse(json);

        var act = () => NameAmDomainReader.ReadAvailability(document.RootElement, "free.am");

        act.Should().ThrowExactly<NameAmUnexpectedReplyException>().Which.Kind.Should().Be(NameAmUnexpectedKind.NotApi);
    }

    /// <summary>The DNSSEC records of a domain are read, and a domain without them has DNSSEC off.</summary>
    [Fact]
    public void Find_ReadsTheDnssecRecords()
    {
        var domain = Find(
            """
            {"docs":[
              {"domain":"on","tld":"am","dnsSec":[
                {"validity":true,"tag":12345,"algorithm":13,"digestType":2,"digest":"49FD"}]},
              {"domain":"off","tld":"am"},
              {"domain":"null","tld":"am","dnsSec":null}]}
            """,
            "on.am").Present();
        var off = Find("""{"docs":[{"domain":"off","tld":"am"}]}""", "off.am").Present();
        var none = Find("""{"docs":[{"domain":"null","tld":"am","dnsSec":null}]}""", "null.am").Present();

        domain.DnsSec.Should().Equal(new RegistrarDsRecord(12345, 13, 2, "49FD"));
        domain.HasUnreadableDnssec.Should().BeFalse();
        off.DnsSec.Should().BeEmpty();
        off.HasUnreadableDnssec.Should().BeFalse();
        none.DnsSec.Should().BeEmpty();
    }

    /// <summary>
    /// A DNSSEC list that is not a list, and a record that lacks a number or the digest, are flagged as unreadable
    /// instead of being left out.
    /// </summary>
    /// <param name="dnssec">The value of the <c>dnsSec</c> member.</param>
    [Theory]
    [InlineData("\"on\"")]
    [InlineData("""[{"tag":1,"algorithm":13,"digestType":2}]""")]
    [InlineData("""[{"tag":"1","algorithm":13,"digestType":2,"digest":"49FD"}]""")]
    [InlineData("""[{"tag":1,"algorithm":13.5,"digestType":2,"digest":"49FD"}]""")]
    [InlineData("""[{"tag":1,"algorithm":13,"digestType":2,"digest":" "}]""")]
    public void Find_FlagsADnssecListItCannotRead(string dnssec)
    {
        var page = """{"docs":[{"domain":"on","tld":"am","dnsSec":""" + dnssec + "}]}";

        var domain = Find(page, "on.am").Present();

        domain.HasUnreadableDnssec.Should().BeTrue();
    }
}
