using System.Net;
using System.Text.Json.Nodes;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.NameAm.Domain;
using Innovayse.Hostpanel.Plugins.NameAm.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Application;

/// <summary>
/// The promises of <see cref="IRegistrarOperationsPlugin"/> that the compiler cannot see, checked with the SDK's own
/// <see cref="RegistrarContract"/> against the stand-in Name.am. The stand-in keeps the state a call leaves behind, so
/// a repeat meets what the first call did, as it does at the real service.
/// </summary>
public sealed class NameAmRegistrarContractTests
{
    /// <summary>How many times each contract check repeats a call.</summary>
    private const int Calls = 3;

    /// <summary>The cancellation token every call of these tests uses.</summary>
    private static readonly CancellationToken Ct = CancellationToken.None;

    /// <summary>The expiry the host holds for the sample domain before a renewal.</summary>
    private static readonly DateTimeOffset HeldExpiry = new(2027, 3, 15, 0, 0, 0, TimeSpan.Zero);

    /// <summary>Builds a harness whose account holds the sample domain with a contact and a zone.</summary>
    /// <returns>The harness.</returns>
    private static NameAmHarness HarnessWithDomain()
    {
        var harness = new NameAmHarness();
        var domain = harness.Server.AddDomain(NameAmSamples.DomainName);
        domain.TransferCode = "stub-epp-1";
        domain.Contact = new JsonObject
        {
            ["firstName"] = "Ani",
            ["lastName"] = "Hakobyan",
            ["email"] = NameAmSamples.ContactEmail,
            ["phone"] = "+374.10123456",
            ["address1"] = "1 Main St",
            ["city"] = "Yerevan",
            ["state"] = "Yerevan",
            ["zip"] = "0010",
            ["country"] = "AM",
        };
        domain.Records = [StubDomain.Record("A", "www", "192.0.2.1", 300, null)];
        harness.Server.ProductsJson =
            """[{"name":"am","plans":[{"behavior":"register","duration":1,"currentPrice":5000}]}]""";
        return harness;
    }

    /// <summary>Builds a change of the contact of the sample domain.</summary>
    /// <returns>The context.</returns>
    private static RegistrarContactContext ContactChange()
    {
        return new RegistrarContactContext(NameAmSamples.Connection(), NameAmSamples.Domain, NameAmSamples.Contact);
    }

    /// <summary>
    /// Repeating a registration answers already applied with the same reference and buys the domain once.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Register_IsIdempotent()
    {
        var harness = new NameAmHarness();

        var first = await RegistrarContract.AssertRegisterIsIdempotentAsync(
            harness.Plugin,
            NameAmSamples.Register(),
            Calls,
            Ct);

        first.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        first.Value.Present().RegistrarRef.Should().Be(NameAmSamples.DomainName);
        harness.Server.Purchases.Should().ContainSingle();
    }

    /// <summary>
    /// Repeating a transfer answers already applied with the same reference and buys the transfer once.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Transfer_IsIdempotent()
    {
        var harness = new NameAmHarness();

        var first = await RegistrarContract.AssertTransferIsIdempotentAsync(
            harness.Plugin,
            NameAmSamples.Transfer(),
            Calls,
            Ct);

        first.Value.Present().RequiresPolling.Should().BeTrue();
        harness.Server.Purchases.Should().ContainSingle();
    }

    /// <summary>Repeating a renewal that carries the expiry the host held renews once.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Renew_IsIdempotent()
    {
        var harness = HarnessWithDomain();

        await RegistrarContract.AssertRenewIsIdempotentAsync(
            harness.Plugin,
            NameAmSamples.Renew(1, HeldExpiry),
            Calls,
            Ct);

        harness.Server.Purchases.Should().ContainSingle();
        var expiry = harness.Server.Find(NameAmSamples.DomainName).Present().Expiration;
        expiry.Should().Be(new DateTime(2028, 3, 15, 0, 0, 0, DateTimeKind.Utc));
    }

    /// <summary>Repeating a change of the nameservers is a success every time.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SetNameservers_IsIdempotent()
    {
        var harness = HarnessWithDomain();
        var context = new RegistrarNameserversContext(
            NameAmSamples.Connection(),
            NameAmSamples.Domain,
            ["ns1.example.test", "ns2.example.test"]);

        await RegistrarContract.AssertSetNameserversIsIdempotentAsync(harness.Plugin, context, Calls, Ct);

        var written = harness.Server.Find(NameAmSamples.DomainName).Present().NameServers;
        written.Should().Equal("ns1.example.test", "ns2.example.test");
    }

    /// <summary>Repeating the WHOIS privacy and the registrar lock switches is a success every time.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Switches_AreIdempotent()
    {
        var harness = HarnessWithDomain();

        await RegistrarContract.AssertSetWhoisPrivacyIsIdempotentAsync(
            harness.Plugin,
            NameAmSamples.Flag(true),
            Calls,
            Ct);
        await RegistrarContract.AssertSetRegistrarLockIsIdempotentAsync(
            harness.Plugin,
            NameAmSamples.Flag(false),
            Calls,
            Ct);
        await RegistrarContract.AssertInitiateOutgoingTransferIsIdempotentAsync(
            harness.Plugin,
            NameAmSamples.DomainContext(),
            Calls,
            Ct);

        var domain = harness.Server.Find(NameAmSamples.DomainName).Present();
        domain.WhoisPrivacy.Should().BeTrue();
        domain.TransferLock.Should().BeFalse();
    }

    /// <summary>Repeating the automatic renewal switch is a success every time and leaves it on.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task AutoRenew_IsIdempotent()
    {
        var harness = HarnessWithDomain();

        await RegistrarContract.AssertSetAutoRenewIsIdempotentAsync(
            harness.Plugin,
            NameAmSamples.Flag(true),
            Calls,
            Ct);

        harness.Server.Find(NameAmSamples.DomainName).Present().AutoRenew.Should().BeTrue();
    }

    /// <summary>Repeating a change of the DNSSEC records is a success every time.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Dnssec_IsIdempotent()
    {
        var harness = HarnessWithDomain();
        var record = new RegistrarDsRecord(12345, 13, 2, "49FD46E6C4B45C55D4AC69E9");
        var context = new RegistrarDnssecContext(NameAmSamples.Connection(), NameAmSamples.Domain, [record]);

        await RegistrarContract.AssertSetDnssecIsIdempotentAsync(harness.Plugin, context, Calls, Ct);

        harness.Server.Find(NameAmSamples.DomainName).Present().DnsSec.Present().Should().ContainSingle();
    }

    /// <summary>Repeating a change of the contact is a success every time.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SetContact_IsIdempotent()
    {
        var harness = HarnessWithDomain();

        await RegistrarContract.AssertSetContactIsIdempotentAsync(harness.Plugin, ContactChange(), Calls, Ct);
    }

    /// <summary>
    /// Repeating an add, an update and a delete of a DNS record is a success every time and leaves the other records
    /// alone.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task DnsRecords_AreIdempotent()
    {
        var harness = HarnessWithDomain();
        var connection = NameAmSamples.Connection();
        var added = NameAmSamples.Record(RegistrarDnsRecordType.Txt, "@", "v=spf1 -all");
        var current = NameAmSamples.Record(RegistrarDnsRecordType.A, "www", "192.0.2.1");
        var updated = current with { Ttl = 600 };

        await RegistrarContract.AssertAddDnsRecordIsIdempotentAsync(
            harness.Plugin,
            new RegistrarDnsRecordContext(connection, NameAmSamples.Domain, added),
            Calls,
            Ct);
        await RegistrarContract.AssertUpdateDnsRecordIsIdempotentAsync(
            harness.Plugin,
            new RegistrarDnsRecordUpdateContext(connection, NameAmSamples.Domain, current, updated),
            Calls,
            Ct);
        await RegistrarContract.AssertDeleteDnsRecordIsIdempotentAsync(
            harness.Plugin,
            new RegistrarDnsRecordRemovalContext(connection, NameAmSamples.Domain, added),
            Calls,
            Ct);

        var records = harness.Server.Find(NameAmSamples.DomainName).Present().Records.Present();
        records.Should().ContainSingle();
        ((int?)records[0]["ttl"]).Should().Be(600);
    }

    /// <summary>Every read of a domain the account holds answers a value.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Reads_AnswerValues()
    {
        var harness = HarnessWithDomain();
        var whois = new RegistrarWhoisContext(NameAmSamples.Connection(), NameAmSamples.DomainName);

        await RegistrarContract.AssertReadsAnswerValuesAsync(harness.Plugin, NameAmSamples.DomainContext(), Ct);
        await RegistrarContract.AssertWhoisAnswersAsync(harness.Plugin, whois, Ct);
    }

    /// <summary>The optional reads the plugin implements, among them the domain list, answer values.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task OptionalReads_AnswerValues()
    {
        var harness = HarnessWithDomain();

        await RegistrarContract.AssertOptionalReadsAnswerValuesAsync(harness.Plugin, NameAmSamples.DomainContext(), Ct);
    }

    /// <summary>
    /// A domain the account does not hold is not found for every operation that can say so, and nothing throws.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task UnknownDomain_IsNotFound()
    {
        var harness = HarnessWithDomain();

        await RegistrarContract.AssertUnknownDomainIsNotFoundAsync(
            harness.Plugin,
            NameAmSamples.DomainContext("ghost.am"),
            Ct);
    }

    /// <summary>The connection test answers a connected result for an account Name.am accepts.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task TestConnection_Answers()
    {
        var harness = new NameAmHarness();
        var context = new RegistrarTestConnectionContext(NameAmSamples.Connection());

        var result = await RegistrarContract.AssertTestConnectionAnswersAsync(harness.Plugin, context, Ct);

        result.Outcome.Should().Be(PanelConnectionOutcome.Connected);
    }

    /// <summary>
    /// No context, result or log line of the plugin prints the password, the token, the authorization code or a contact
    /// detail.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Secrets_NeverAppearInAResultOrTheLog()
    {
        var harness = HarnessWithDomain();
        harness.Server.Script(
            HttpMethod.Put,
            "/client/domains/example.am",
            StubReply.Json(HttpStatusCode.OK, "{}"),
            StubReply.Json(HttpStatusCode.InternalServerError, "{}"));
        var transfer = NameAmSamples.Transfer();
        var register = NameAmSamples.Register();
        var contact = ContactChange();
        var wrongAccount = NameAmSamples.Account(StubNameAmServer.Email, "wrong-password-3");
        var availability = new RegistrarAvailabilityContext(wrongAccount, NameAmSamples.DomainName);

        var registered = await harness.Plugin.RegisterAsync(register, Ct);
        var transferred = await harness.Plugin.TransferAsync(transfer, Ct);
        var epp = await harness.Plugin.GetEppCodeAsync(NameAmSamples.DomainContext(), Ct);
        var read = await harness.Plugin.GetContactAsync(NameAmSamples.DomainContext(), Ct);
        var changed = await harness.Plugin.SetContactAsync(contact, Ct);
        var failed = await Record.ExceptionAsync(() => harness.Plugin.SetContactAsync(contact, Ct));
        var rejected = await harness.Plugin.CheckAvailabilityAsync(availability, Ct);

        string?[] secrets =
        [
            StubNameAmServer.Password,
            StubNameAmServer.Token,
            NameAmSamples.EppCode,
            "stub-epp-1",
            NameAmSamples.ContactEmail,
            StubNameAmServer.Email,
        ];
        object[] printed = [register, transfer, contact, registered, transferred, epp, read, changed, rejected];
        foreach (var value in printed)
        {
            RegistrarContract.AssertHidesSecrets(value, secrets);
        }

        failed.Should().BeOfType<NameAmUnavailableException>();
        RegistrarContract.AssertHidesSecrets(failed.Present(), secrets);
        harness.Log.Messages.Should().NotBeEmpty();
        harness.Log.Messages.Should().NotContain(message => secrets.Any(secret => IsIn(message, secret)));
        harness.Log.Messages.Should().NotContain(message => IsIn(message, NameAmSamples.DomainName));
        harness.Log.Messages.Should().NotContain(message => IsIn(message, "wrong-password-3"));
    }

    /// <summary>Tells whether a log line contains a value.</summary>
    /// <param name="message">The log line.</param>
    /// <param name="value">The value to look for, or <see langword="null"/> for none.</param>
    /// <returns><see langword="true"/> when the line contains the value.</returns>
    private static bool IsIn(string message, string? value)
    {
        return value is not null && message.Contains(value, StringComparison.Ordinal);
    }
}
