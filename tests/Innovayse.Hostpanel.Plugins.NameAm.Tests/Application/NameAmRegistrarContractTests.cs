using System.Text.Json.Nodes;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.NameAm.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Application;

/// <summary>
/// The promises of <see cref="IRegistrarOperationsPlugin"/> that the compiler cannot see, checked with the SDK's own
/// <see cref="RegistrarContract"/> against the stand-in Name.am. The stand-in keeps the state a call leaves behind, so
/// a repeat meets what the first call did, as it does at the real service.
/// </summary>
public sealed class NameAmRegistrarContractTests
{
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

    /// <summary>
    /// Repeating a registration answers already applied with the same reference and buys the domain once.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Register_IsIdempotent()
    {
        var harness = new NameAmHarness();

        var first = await RegistrarContract.AssertRegisterIsIdempotentAsync(harness.Plugin, NameAmSamples.Register(), 3,
            CancellationToken.None);

        first.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        first.Value!.RegistrarRef.Should().Be(NameAmSamples.DomainName);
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

        var first = await RegistrarContract.AssertTransferIsIdempotentAsync(harness.Plugin, NameAmSamples.Transfer(), 3,
            CancellationToken.None);

        first.Value!.RequiresPolling.Should().BeTrue();
        harness.Server.Purchases.Should().ContainSingle();
    }

    /// <summary>Repeating a renewal that carries the expiry the host held renews once.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Renew_IsIdempotent()
    {
        var harness = HarnessWithDomain();

        await RegistrarContract.AssertRenewIsIdempotentAsync(harness.Plugin, NameAmSamples.Renew(1, HeldExpiry), 3,
            CancellationToken.None);

        harness.Server.Purchases.Should().ContainSingle();
        harness.Server.Find(NameAmSamples.DomainName)!.Expiration.Should().Be(new DateTime(2028, 3, 15, 0, 0, 0,
            DateTimeKind.Utc));
    }

    /// <summary>Repeating a change of the nameservers is a success every time.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SetNameservers_IsIdempotent()
    {
        var harness = HarnessWithDomain();
        var context = new RegistrarNameserversContext(NameAmSamples.Connection(), NameAmSamples.Domain,
            ["ns1.example.test", "ns2.example.test"]);

        await RegistrarContract.AssertSetNameserversIsIdempotentAsync(harness.Plugin, context, 3,
            CancellationToken.None);

        harness.Server.Find(NameAmSamples.DomainName)!.NameServers.Should().Equal("ns1.example.test",
            "ns2.example.test");
    }

    /// <summary>Repeating the WHOIS privacy and the registrar lock switches is a success every time.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Switches_AreIdempotent()
    {
        var harness = HarnessWithDomain();

        await RegistrarContract.AssertSetWhoisPrivacyIsIdempotentAsync(harness.Plugin, NameAmSamples.Flag(true), 3,
            CancellationToken.None);
        await RegistrarContract.AssertSetRegistrarLockIsIdempotentAsync(harness.Plugin, NameAmSamples.Flag(false), 3,
            CancellationToken.None);
        await RegistrarContract.AssertInitiateOutgoingTransferIsIdempotentAsync(harness.Plugin,
            NameAmSamples.DomainContext(), 3, CancellationToken.None);

        var domain = harness.Server.Find(NameAmSamples.DomainName)!;
        domain.WhoisPrivacy.Should().BeTrue();
        domain.TransferLock.Should().BeFalse();
    }

    /// <summary>Repeating a change of the contact is a success every time.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SetContact_IsIdempotent()
    {
        var harness = HarnessWithDomain();
        var context = new RegistrarContactContext(NameAmSamples.Connection(), NameAmSamples.Domain,
            NameAmSamples.Contact);

        await RegistrarContract.AssertSetContactIsIdempotentAsync(harness.Plugin, context, 3, CancellationToken.None);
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
        var added = NameAmSamples.Record(RegistrarDnsRecordType.Txt, "@", "v=spf1 -all");
        var current = NameAmSamples.Record(RegistrarDnsRecordType.A, "www", "192.0.2.1");
        var updated = current with { Ttl = 600 };

        await RegistrarContract.AssertAddDnsRecordIsIdempotentAsync(
            harness.Plugin, new RegistrarDnsRecordContext(NameAmSamples.Connection(), NameAmSamples.Domain, added), 3,
                CancellationToken.None);
        await RegistrarContract.AssertUpdateDnsRecordIsIdempotentAsync(
            harness.Plugin, new RegistrarDnsRecordUpdateContext(NameAmSamples.Connection(), NameAmSamples.Domain,
                current, updated), 3, CancellationToken.None);
        await RegistrarContract.AssertDeleteDnsRecordIsIdempotentAsync(
            harness.Plugin, new RegistrarDnsRecordRemovalContext(NameAmSamples.Connection(), NameAmSamples.Domain,
                added), 3, CancellationToken.None);

        var records = harness.Server.Find(NameAmSamples.DomainName)!.Records!;
        records.Should().ContainSingle();
        ((int)records[0]["ttl"]!).Should().Be(600);
    }

    /// <summary>Every read of a domain the account holds answers a value.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Reads_AnswerValues()
    {
        var harness = HarnessWithDomain();

        await RegistrarContract.AssertReadsAnswerValuesAsync(harness.Plugin, NameAmSamples.DomainContext(),
            CancellationToken.None);
        await RegistrarContract.AssertWhoisAnswersAsync(
            harness.Plugin, new RegistrarWhoisContext(NameAmSamples.Connection(), NameAmSamples.DomainName),
                CancellationToken.None);
    }

    /// <summary>
    /// A domain the account does not hold is not found for every operation that can say so, and nothing throws.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task UnknownDomain_IsNotFound()
    {
        var harness = HarnessWithDomain();

        await RegistrarContract.AssertUnknownDomainIsNotFoundAsync(harness.Plugin,
            NameAmSamples.DomainContext("ghost.am"), CancellationToken.None);
    }

    /// <summary>The connection test answers a connected result for an account Name.am accepts.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task TestConnection_Answers()
    {
        var harness = new NameAmHarness();

        var result = await RegistrarContract.AssertTestConnectionAnswersAsync(
            harness.Plugin, new RegistrarTestConnectionContext(NameAmSamples.Connection()), CancellationToken.None);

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
        harness.Server.Script(HttpMethod.Put, "/client/domains/example.am", StubReply.Json(System.Net.HttpStatusCode.OK,
            "{}"), StubReply.Json(System.Net.HttpStatusCode.InternalServerError, "{}"));
        var transfer = NameAmSamples.Transfer();
        var register = NameAmSamples.Register();
        var contact = new RegistrarContactContext(NameAmSamples.Connection(), NameAmSamples.Domain,
            NameAmSamples.Contact);

        var registered = await harness.Plugin.RegisterAsync(register, CancellationToken.None);
        var transferred = await harness.Plugin.TransferAsync(transfer, CancellationToken.None);
        var epp = await harness.Plugin.GetEppCodeAsync(NameAmSamples.DomainContext(), CancellationToken.None);
        var read = await harness.Plugin.GetContactAsync(NameAmSamples.DomainContext(), CancellationToken.None);
        var changed = await harness.Plugin.SetContactAsync(contact, CancellationToken.None);
        var failed = await Record.ExceptionAsync(() => harness.Plugin.SetContactAsync(contact, CancellationToken.None));
        var rejected = await harness.Plugin.CheckAvailabilityAsync(
            new RegistrarAvailabilityContext(NameAmSamples.Account(StubNameAmServer.Email, "wrong-password-3"),
                NameAmSamples.DomainName), CancellationToken.None);

        string?[] secrets = [StubNameAmServer.Password, StubNameAmServer.Token, NameAmSamples.EppCode, "stub-epp-1",
            NameAmSamples.ContactEmail, StubNameAmServer.Email];
        foreach (var printed in new object[] { register, transfer, contact, registered, transferred, epp, read, changed,
            rejected })
        {
            RegistrarContract.AssertHidesSecrets(printed, secrets);
        }

        failed.Should().BeOfType<HttpRequestException>();
        RegistrarContract.AssertHidesSecrets(failed!, secrets);
        harness.Log.Messages.Should().NotBeEmpty();
        harness.Log.Messages.Should().NotContain(message => secrets.Any(secret => secret != null
            && message.Contains(secret)));
        harness.Log.Messages.Should().NotContain(message => message.Contains(NameAmSamples.DomainName)
            || message.Contains("wrong-password-3"));
    }
}
