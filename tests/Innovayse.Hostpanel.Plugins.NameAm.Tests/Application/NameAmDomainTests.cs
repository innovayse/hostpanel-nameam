using System.Net;
using System.Text.Json.Nodes;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.NameAm.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Application;

/// <summary>
/// The operations on a domain the account holds, against the stand-in Name.am: the request each one sends and what each
/// answer becomes.
/// </summary>
public sealed class NameAmDomainTests
{
    /// <summary>Builds a harness whose account holds the sample domain.</summary>
    /// <returns>The harness.</returns>
    private static NameAmHarness HarnessWithDomain()
    {
        var harness = new NameAmHarness();
        harness.Server.AddDomain(NameAmSamples.DomainName);
        return harness;
    }

    /// <summary>Finds the one change request the plugin sent.</summary>
    /// <param name="harness">The harness.</param>
    /// <returns>The request.</returns>
    private static RecordedRequest Change(NameAmHarness harness)
    {
        return harness.Server.Requests.Single(request => request.Method == "PUT");
    }

    /// <summary>The registrar lock sends exactly the lock and nothing else.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SetRegistrarLock_SendsOnlyTheLock()
    {
        var harness = HarnessWithDomain();

        var result = await harness.Plugin.SetRegistrarLockAsync(NameAmSamples.Flag(true), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        Change(harness).Body.Should().Be("""{"transferLock":true}""");
    }

    /// <summary>The WHOIS privacy sends exactly the switch and nothing else.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SetWhoisPrivacy_SendsOnlyTheSwitch()
    {
        var harness = HarnessWithDomain();

        await harness.Plugin.SetWhoisPrivacyAsync(NameAmSamples.Flag(true), CancellationToken.None);

        Change(harness).Body.Should().Be("""{"whoIsPrivacyStatus":true}""");
    }

    /// <summary>Preparing an outgoing transfer unlocks the domain.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task InitiateOutgoingTransfer_UnlocksTheDomain()
    {
        var harness = HarnessWithDomain();

        await harness.Plugin.InitiateOutgoingTransferAsync(NameAmSamples.DomainContext(), CancellationToken.None);

        Change(harness).Body.Should().Be("""{"transferLock":false}""");
    }

    /// <summary>The name of the domain is escaped in the path, so nothing in it can change the path.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Change_EscapesTheDomainNameInThePath()
    {
        var harness = new NameAmHarness();
        harness.Server.Script(HttpMethod.Put, "/client/domains/a%2Fb.am", StubReply.Ok("{}"));
        var context = new RegistrarFlagContext(NameAmSamples.Connection(), new RegistrarDomain("a/b.am", "a/b.am"),
            true);

        await harness.Plugin.SetRegistrarLockAsync(context, CancellationToken.None);

        var change = Change(harness);
        change.Path.Should().Contain("a%2Fb.am").And.NotContain("a/b.am");
    }

    /// <summary>The nameservers are sent as a complete ordered list.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SetNameservers_SendsTheCompleteList()
    {
        var harness = HarnessWithDomain();
        var context = new RegistrarNameserversContext(NameAmSamples.Connection(), NameAmSamples.Domain,
            ["ns1.example.test", " ns2.example.test "]);

        await harness.Plugin.SetNameserversAsync(context, CancellationToken.None);

        Change(harness).Body.Should().Be(
            """{"nameServers":[{"hostname":"ns1.example.test"},{"hostname":"ns2.example.test"}]}""");
    }

    /// <summary>
    /// An empty list or a blank nameserver is refused without a request, because it would leave the domain without a
    /// delegation.
    /// </summary>
    /// <param name="first">The first nameserver, or <see langword="null"/> for an empty list.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public async Task SetNameservers_WithNothingToDelegateTo_IsRefusedAndSendsNothing(string? first)
    {
        var harness = HarnessWithDomain();
        IReadOnlyList<string> list = first is null ? Array.Empty<string>() : new[] { first };

        var result = await harness.Plugin.SetNameserversAsync(
            new RegistrarNameserversContext(NameAmSamples.Connection(), NameAmSamples.Domain, list),
                CancellationToken.None);

        result.Reason.Should().Be(RegistrarRefusalReason.NameserverInvalid);
        harness.Server.Requests.Should().BeEmpty();
    }

    /// <summary>
    /// A change Name.am turns down is refused with the reason that fits the thing changed, and a change it refuses the
    /// right to is access denied.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Change_WhenDeclined_IsRefusedWithTheFittingReason()
    {
        var harness = HarnessWithDomain();
        harness.Server.Script(HttpMethod.Put, "/client/domains/example.am", StubReply.Json(HttpStatusCode.BadRequest,
            "{}"), StubReply.Json(HttpStatusCode.Forbidden, "{}"));
        var nameservers = new RegistrarNameserversContext(NameAmSamples.Connection(), NameAmSamples.Domain,
            ["ns1.example.test"]);

        var declined = await harness.Plugin.SetNameserversAsync(nameservers, CancellationToken.None);
        var forbidden = await harness.Plugin.SetRegistrarLockAsync(NameAmSamples.Flag(true), CancellationToken.None);

        declined.Reason.Should().Be(RegistrarRefusalReason.NameserverInvalid);
        forbidden.Reason.Should().Be(RegistrarRefusalReason.AccessDenied);
    }

    /// <summary>
    /// A change whose outcome is unknown throws: a server error, and a 200 that is a page of some other service.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Change_WhenTheOutcomeIsUnknown_Throws()
    {
        foreach (var reply in new[] { StubReply.Json(HttpStatusCode.InternalServerError, "{}"),
            StubReply.Html("<html>maintenance</html>") })
        {
            var harness = HarnessWithDomain();
            harness.Server.Script(HttpMethod.Put, "/client/domains/example.am", reply);

            var act = () => harness.Plugin.SetWhoisPrivacyAsync(NameAmSamples.Flag(true), CancellationToken.None);

            await act.Should().ThrowAsync<Exception>();
        }
    }

    /// <summary>Automatic renewal and the cancelling of a transfer are not supported and send nothing.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task AutoRenewAndCancelTransfer_AreNotSupported()
    {
        var harness = HarnessWithDomain();

        var autoRenew = await harness.Plugin.SetAutoRenewAsync(NameAmSamples.Flag(true), CancellationToken.None);
        var cancel = await harness.Plugin.CancelTransferAsync(NameAmSamples.DomainContext(), CancellationToken.None);

        autoRenew.Outcome.Should().Be(PanelOperationOutcome.NotSupported);
        cancel.Outcome.Should().Be(PanelOperationOutcome.NotSupported);
        harness.Server.Requests.Should().BeEmpty();
    }

    /// <summary>
    /// The authorization code is read from the domain, a domain with no code is refused, and an unknown domain is not
    /// found.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetEppCode_ReadsTheCode()
    {
        var harness = HarnessWithDomain();
        var domain = harness.Server.Find(NameAmSamples.DomainName)!;
        domain.TransferCode = "stub-epp-2";

        var found = await harness.Plugin.GetEppCodeAsync(NameAmSamples.DomainContext(), CancellationToken.None);
        domain.TransferCode = null;
        var none = await harness.Plugin.GetEppCodeAsync(NameAmSamples.DomainContext(), CancellationToken.None);
        var unknown = await harness.Plugin.GetEppCodeAsync(NameAmSamples.DomainContext("ghost.am"),
            CancellationToken.None);

        found.Value!.Code.Should().Be("stub-epp-2");
        none.Reason.Should().Be(RegistrarRefusalReason.Other);
        unknown.Outcome.Should().Be(PanelOperationOutcome.NotFound);
    }

    /// <summary>
    /// The contact is read from the registrant block; an empty organisation or second address line reads as none.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetContact_ReadsTheRegistrant()
    {
        var harness = HarnessWithDomain();
        harness.Server.Find(NameAmSamples.DomainName)!.Contact = new JsonObject
        {
            ["firstName"] = "Ani",
            ["lastName"] = "Hakobyan",
            ["organization"] = string.Empty,
            ["email"] = NameAmSamples.ContactEmail,
            ["address2"] = string.Empty,
            ["zip"] = "0010",
            ["country"] = "AM",
        };

        var result = await harness.Plugin.GetContactAsync(NameAmSamples.DomainContext(), CancellationToken.None);

        result.Value!.FirstName.Should().Be("Ani");
        result.Value.Organization.Should().BeNull();
        result.Value.Address2.Should().BeNull();
        result.Value.PostalCode.Should().Be("0010");
        result.Value.Phone.Should().BeEmpty();
    }

    /// <summary>A domain with no contact block, and a domain that is not held, are both not found.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetContact_WithoutAContact_IsNotFound()
    {
        var harness = HarnessWithDomain();

        var noContact = await harness.Plugin.GetContactAsync(NameAmSamples.DomainContext(), CancellationToken.None);
        var unknown = await harness.Plugin.GetContactAsync(NameAmSamples.DomainContext("ghost.am"),
            CancellationToken.None);

        noContact.Outcome.Should().Be(PanelOperationOutcome.NotFound);
        unknown.Outcome.Should().Be(PanelOperationOutcome.NotFound);
    }

    /// <summary>A change of the contact sends the contact for every role.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SetContact_SendsTheContactForEveryRole()
    {
        var harness = HarnessWithDomain();

        await harness.Plugin.SetContactAsync(
            new RegistrarContactContext(NameAmSamples.Connection(), NameAmSamples.Domain, NameAmSamples.Contact),
                CancellationToken.None);

        var body = Change(harness).Json!;
        foreach (var role in new[] { "registrantContacts", "administrativeContacts", "technicalContacts",
            "billingContacts" })
        {
            ((string)body[role]!["email"]!).Should().Be(NameAmSamples.ContactEmail);
        }
    }

    /// <summary>
    /// An incomplete contact is refused as invalid without a request, and Name.am turning a contact down gives the same
    /// reason.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SetContact_RefusesAnIncompleteContactAndADeclinedOne()
    {
        var incomplete = HarnessWithDomain();
        var incompleteResult = await incomplete.Plugin.SetContactAsync(
            new RegistrarContactContext(NameAmSamples.Connection(), NameAmSamples.Domain,
                NameAmSamples.Contact with { Email = string.Empty }),
            CancellationToken.None);

        var declined = HarnessWithDomain();
        declined.Server.Script(HttpMethod.Put, "/client/domains/example.am",
            StubReply.Json(HttpStatusCode.UnprocessableEntity, "{}"));
        var declinedResult = await declined.Plugin.SetContactAsync(
            new RegistrarContactContext(NameAmSamples.Connection(), NameAmSamples.Domain, NameAmSamples.Contact),
                CancellationToken.None);

        incompleteResult.Reason.Should().Be(RegistrarRefusalReason.ContactInvalid);
        incomplete.Server.Requests.Should().BeEmpty();
        declinedResult.Reason.Should().Be(RegistrarRefusalReason.ContactInvalid);
    }

    /// <summary>
    /// The WHOIS answer names the organisation when there is one, otherwise the person, and carries the dates as UTC.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetWhois_NamesTheRegistrant()
    {
        var harness = HarnessWithDomain();
        var domain = harness.Server.Find(NameAmSamples.DomainName)!;
        domain.Contact = new JsonObject { ["firstName"] = "Ani", ["lastName"] = "Hakobyan" };
        var context = new RegistrarWhoisContext(NameAmSamples.Connection(), NameAmSamples.DomainName);

        var person = await harness.Plugin.GetWhoisAsync(context, CancellationToken.None);
        domain.Contact!["organization"] = "Example LLC";
        var organisation = await harness.Plugin.GetWhoisAsync(context, CancellationToken.None);

        person.Value!.Registrant.Should().Be("Ani Hakobyan");
        person.Value.Registrar.Should().Be("Name.am");
        person.Value.CreatedAt.Should().Be(new DateTimeOffset(2024, 3, 15, 0, 0, 0, TimeSpan.Zero));
        person.Value.ExpiresAt.Should().Be(new DateTimeOffset(2027, 3, 15, 0, 0, 0, TimeSpan.Zero));
        organisation.Value!.Registrant.Should().Be("Example LLC");
    }

    /// <summary>
    /// A WHOIS answer is not made up: a domain without dates throws, and a name the account does not hold is not found.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetWhois_WithoutDates_Throws_AndAnUnknownNameIsNotFound()
    {
        var harness = HarnessWithDomain();
        harness.Server.Find(NameAmSamples.DomainName)!.Expiration = null;

        var act = () => harness.Plugin.GetWhoisAsync(new RegistrarWhoisContext(NameAmSamples.Connection(),
            NameAmSamples.DomainName), CancellationToken.None);
        var unknown = await harness.Plugin.GetWhoisAsync(new RegistrarWhoisContext(NameAmSamples.Connection(),
            "ghost.am"), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
        unknown.Outcome.Should().Be(PanelOperationOutcome.NotFound);
    }
}
