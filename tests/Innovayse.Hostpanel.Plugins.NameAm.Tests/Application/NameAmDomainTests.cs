using System.Net;
using System.Text.Json.Nodes;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.NameAm.Domain;
using Innovayse.Hostpanel.Plugins.NameAm.Domain.Enums;
using Innovayse.Hostpanel.Plugins.NameAm.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Application;

/// <summary>
/// The operations on a domain the account holds, against the stand-in Name.am: the request each one sends and what each
/// answer becomes.
/// </summary>
public sealed class NameAmDomainTests
{
    /// <summary>The path of the sample domain.</summary>
    private const string DomainPath = "/client/domains/example.am";

    /// <summary>The cancellation token every call of these tests uses.</summary>
    private static readonly CancellationToken Ct = CancellationToken.None;

    /// <summary>The roles Name.am keeps a contact for.</summary>
    private static readonly string[] ContactRoles =
    [
        "registrantContacts",
        "administrativeContacts",
        "technicalContacts",
        "billingContacts",
    ];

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

    /// <summary>Builds a change of the nameservers of the sample domain.</summary>
    /// <param name="nameservers">The complete list.</param>
    /// <returns>The context.</returns>
    private static RegistrarNameserversContext Nameservers(IReadOnlyList<string> nameservers)
    {
        return new RegistrarNameserversContext(NameAmSamples.Connection(), NameAmSamples.Domain, nameservers);
    }

    /// <summary>Builds a change of the contact of the sample domain.</summary>
    /// <param name="contact">The contact.</param>
    /// <returns>The context.</returns>
    private static RegistrarContactContext ContactChange(RegistrarContact contact)
    {
        return new RegistrarContactContext(NameAmSamples.Connection(), NameAmSamples.Domain, contact);
    }

    /// <summary>Builds a change of the DNSSEC records of the sample domain.</summary>
    /// <param name="records">The complete set.</param>
    /// <returns>The context.</returns>
    private static RegistrarDnssecContext DnssecChange(IReadOnlyList<RegistrarDsRecord> records)
    {
        return new RegistrarDnssecContext(NameAmSamples.Connection(), NameAmSamples.Domain, records);
    }

    /// <summary>Builds a WHOIS lookup of a name.</summary>
    /// <param name="name">The name.</param>
    /// <returns>The context.</returns>
    private static RegistrarWhoisContext Whois(string name)
    {
        return new RegistrarWhoisContext(NameAmSamples.Connection(), name);
    }

    /// <summary>The registrar lock sends exactly the lock and nothing else.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SetRegistrarLock_SendsOnlyTheLock()
    {
        var harness = HarnessWithDomain();

        var result = await harness.Plugin.SetRegistrarLockAsync(NameAmSamples.Flag(true), Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        Change(harness).Body.Should().Be("""{"transferLock":true}""");
    }

    /// <summary>The WHOIS privacy sends exactly the switch and nothing else.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SetWhoisPrivacy_SendsOnlyTheSwitch()
    {
        var harness = HarnessWithDomain();

        await harness.Plugin.SetWhoisPrivacyAsync(NameAmSamples.Flag(true), Ct);

        Change(harness).Body.Should().Be("""{"whoIsPrivacyStatus":true}""");
    }

    /// <summary>Preparing an outgoing transfer unlocks the domain.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task InitiateOutgoingTransfer_UnlocksTheDomain()
    {
        var harness = HarnessWithDomain();

        await harness.Plugin.InitiateOutgoingTransferAsync(NameAmSamples.DomainContext(), Ct);

        Change(harness).Body.Should().Be("""{"transferLock":false}""");
    }

    /// <summary>
    /// A name with a character that could change the path is not a domain name: it is answered as not found and nothing
    /// is sent to Name.am.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Change_WithANameThatCouldChangeThePath_IsNotFound_AndSendsNothing()
    {
        var harness = new NameAmHarness();
        var domain = new RegistrarDomain("a/b.am", "a/b.am");
        var context = new RegistrarFlagContext(NameAmSamples.Connection(), domain, true);

        var result = await harness.Plugin.SetRegistrarLockAsync(context, Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.NotFound);
        harness.Server.Requests.Should().BeEmpty();
    }

    /// <summary>The nameservers are sent as a complete ordered list.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SetNameservers_SendsTheCompleteList()
    {
        var harness = HarnessWithDomain();

        await harness.Plugin.SetNameserversAsync(Nameservers(["ns1.example.test", " ns2.example.test "]), Ct);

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

        var result = await harness.Plugin.SetNameserversAsync(Nameservers(list), Ct);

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
        var declinedReply = StubReply.Json(HttpStatusCode.BadRequest, "{}");
        var forbiddenReply = StubReply.Json(HttpStatusCode.Forbidden, "{}");
        harness.Server.Script(HttpMethod.Put, DomainPath, declinedReply, forbiddenReply);

        var declined = await harness.Plugin.SetNameserversAsync(Nameservers(["ns1.example.test"]), Ct);
        var forbidden = await harness.Plugin.SetRegistrarLockAsync(NameAmSamples.Flag(true), Ct);

        declined.Reason.Should().Be(RegistrarRefusalReason.NameserverInvalid);
        forbidden.Reason.Should().Be(RegistrarRefusalReason.AccessDenied);
    }

    /// <summary>
    /// A 402 and a 409 on a change are a refusal with the reason that fits the thing changed, not a purchase outcome
    /// such as insufficient funds or an unavailable name.
    /// </summary>
    /// <param name="status">The status Name.am answers the change with.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData(HttpStatusCode.PaymentRequired)]
    [InlineData(HttpStatusCode.Conflict)]
    public async Task Change_WhenPaymentIsRequiredOrTheStateConflicts_IsRefusedWithTheFittingReason(
        HttpStatusCode status)
    {
        var harness = HarnessWithDomain();
        harness.Server.Script(HttpMethod.Put, DomainPath, StubReply.Json(status, "{}"));

        var result = await harness.Plugin.SetNameserversAsync(Nameservers(["ns1.example.test"]), Ct);

        result.Reason.Should().Be(RegistrarRefusalReason.NameserverInvalid);
    }

    /// <summary>
    /// A 200 answer that holds an error object is a refusal, not a change that went through, and its words are never
    /// logged.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Change_WhenTheBodyReportsAnError_IsRefusedAndNeverReportedDone()
    {
        var harness = HarnessWithDomain();
        harness.Server.Script(HttpMethod.Put, DomainPath, StubReply.Ok("""{"message":"Domain is locked"}"""));

        var result = await harness.Plugin.SetWhoisPrivacyAsync(NameAmSamples.Flag(true), Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        harness.Log.Messages.Should().NotBeEmpty().And.NotContain(line => line.Contains("Domain is locked"));
    }

    /// <summary>A 200 answer that is not an object proves no change, so the call throws.</summary>
    /// <param name="body">The body Name.am answers the change with.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData("null")]
    [InlineData("\"done\"")]
    [InlineData("42")]
    public async Task Change_WhenTheBodyIsNotAnObject_Throws(string body)
    {
        var harness = HarnessWithDomain();
        harness.Server.Script(HttpMethod.Put, DomainPath, StubReply.Ok(body));

        var act = () => harness.Plugin.SetWhoisPrivacyAsync(NameAmSamples.Flag(true), Ct);

        var thrown = await act.Should().ThrowExactlyAsync<NameAmUnexpectedReplyException>();
        thrown.Which.Kind.Should().Be(NameAmUnexpectedKind.NotApi);
    }

    /// <summary>A change that Name.am fails with a server error throws as unavailable and refuses nothing.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Change_WhenTheServerFails_ThrowsUnavailable()
    {
        var harness = HarnessWithDomain();
        harness.Server.Script(HttpMethod.Put, DomainPath, StubReply.Json(HttpStatusCode.InternalServerError, "{}"));

        var act = () => harness.Plugin.SetWhoisPrivacyAsync(NameAmSamples.Flag(true), Ct);

        var thrown = await act.Should().ThrowExactlyAsync<NameAmUnavailableException>();
        thrown.Which.Kind.Should().Be(NameAmUnavailableKind.ServerError);
    }

    /// <summary>A status that is a wrong route proves no change, so the call throws.</summary>
    /// <param name="status">The status Name.am answers the change with.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData(HttpStatusCode.MethodNotAllowed)]
    [InlineData(HttpStatusCode.Gone)]
    [InlineData(HttpStatusCode.UnsupportedMediaType)]
    public async Task Change_WhenTheRouteIsWrong_Throws(HttpStatusCode status)
    {
        var harness = HarnessWithDomain();
        harness.Server.Script(HttpMethod.Put, DomainPath, StubReply.Json(status, "{}"));

        var act = () => harness.Plugin.SetWhoisPrivacyAsync(NameAmSamples.Flag(true), Ct);

        var thrown = await act.Should().ThrowExactlyAsync<NameAmUnexpectedReplyException>();
        thrown.Which.Kind.Should().Be(NameAmUnexpectedKind.UnexpectedStatus);
        thrown.Which.Status.Should().Be((int)status);
    }

    /// <summary>A 200 that is a page of some other service proves no change, so the call throws.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Change_WhenTheAnswerIsNotTheApi_ThrowsUnexpectedReply()
    {
        var harness = HarnessWithDomain();
        harness.Server.Script(HttpMethod.Put, DomainPath, StubReply.Html("<html>maintenance</html>"));

        var act = () => harness.Plugin.SetWhoisPrivacyAsync(NameAmSamples.Flag(true), Ct);

        var thrown = await act.Should().ThrowExactlyAsync<NameAmUnexpectedReplyException>();
        thrown.Which.Kind.Should().Be(NameAmUnexpectedKind.NotApi);
    }

    /// <summary>The automatic renewal sends exactly the switch and nothing else, and the domain keeps it.</summary>
    /// <param name="enabled">The wanted state.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SetAutoRenew_SendsOnlyTheSwitch(bool enabled)
    {
        var harness = HarnessWithDomain();
        harness.Server.Find(NameAmSamples.DomainName).Present().AutoRenew = !enabled;

        var result = await harness.Plugin.SetAutoRenewAsync(NameAmSamples.Flag(enabled), Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        Change(harness).Path.Should().Be(DomainPath);
        Change(harness).Body.Should().Be(enabled ? """{"autoRenew":true}""" : """{"autoRenew":false}""");
        harness.Server.Find(NameAmSamples.DomainName).Present().AutoRenew.Should().Be(enabled);
    }

    /// <summary>
    /// The automatic renewal of a domain the account does not hold is not found, and Name.am turning the change down is
    /// a refusal.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SetAutoRenew_OfAnUnknownDomain_IsNotFound_AndADeclinedChangeIsRefused()
    {
        var harness = HarnessWithDomain();
        var ghost = new RegistrarFlagContext(NameAmSamples.Connection(), new RegistrarDomain("ghost.am", "ghost.am"), true);
        var unknown = await harness.Plugin.SetAutoRenewAsync(ghost, Ct);

        var declined = HarnessWithDomain();
        declined.Server.Script(HttpMethod.Put, DomainPath, StubReply.Json(HttpStatusCode.UnprocessableEntity, "{}"));
        var declinedResult = await declined.Plugin.SetAutoRenewAsync(NameAmSamples.Flag(true), Ct);

        unknown.Outcome.Should().Be(PanelOperationOutcome.NotFound);
        declinedResult.Outcome.Should().Be(PanelOperationOutcome.Refused);
        declinedResult.Reason.Should().Be(RegistrarRefusalReason.Other);
    }

    /// <summary>Cancelling a transfer is not supported and sends nothing.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CancelTransfer_IsNotSupported()
    {
        var harness = HarnessWithDomain();

        var cancel = await harness.Plugin.CancelTransferAsync(NameAmSamples.DomainContext(), Ct);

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
        var domain = harness.Server.Find(NameAmSamples.DomainName).Present();
        domain.TransferCode = "stub-epp-2";

        var found = await harness.Plugin.GetEppCodeAsync(NameAmSamples.DomainContext(), Ct);
        domain.TransferCode = null;
        var none = await harness.Plugin.GetEppCodeAsync(NameAmSamples.DomainContext(), Ct);
        var unknown = await harness.Plugin.GetEppCodeAsync(NameAmSamples.DomainContext("ghost.am"), Ct);

        found.Value.Present().Code.Should().Be("stub-epp-2");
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
        harness.Server.Find(NameAmSamples.DomainName).Present().Contact = new JsonObject
        {
            ["firstName"] = "Ani",
            ["lastName"] = "Hakobyan",
            ["organization"] = string.Empty,
            ["email"] = NameAmSamples.ContactEmail,
            ["address2"] = string.Empty,
            ["zip"] = "0010",
            ["country"] = "AM",
        };

        var result = await harness.Plugin.GetContactAsync(NameAmSamples.DomainContext(), Ct);

        result.Value.Present().FirstName.Should().Be("Ani");
        result.Value.Present().Organization.Should().BeNull();
        result.Value.Present().Address2.Should().BeNull();
        result.Value.Present().PostalCode.Should().Be("0010");
        result.Value.Present().Phone.Should().BeEmpty();
    }

    /// <summary>A domain with no contact block, and a domain that is not held, are both not found.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetContact_WithoutAContact_IsNotFound()
    {
        var harness = HarnessWithDomain();

        var noContact = await harness.Plugin.GetContactAsync(NameAmSamples.DomainContext(), Ct);
        var unknown = await harness.Plugin.GetContactAsync(NameAmSamples.DomainContext("ghost.am"), Ct);

        noContact.Outcome.Should().Be(PanelOperationOutcome.NotFound);
        unknown.Outcome.Should().Be(PanelOperationOutcome.NotFound);
    }

    /// <summary>A change of the contact sends the contact for every role.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SetContact_SendsTheContactForEveryRole()
    {
        var harness = HarnessWithDomain();

        await harness.Plugin.SetContactAsync(ContactChange(NameAmSamples.Contact), Ct);

        var body = Change(harness).Json.Present();
        foreach (var role in ContactRoles)
        {
            ((string?)body[role].Present()["email"]).Should().Be(NameAmSamples.ContactEmail);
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
        var noEmail = NameAmSamples.Contact with { Email = string.Empty };
        var incompleteResult = await incomplete.Plugin.SetContactAsync(ContactChange(noEmail), Ct);

        var declined = HarnessWithDomain();
        declined.Server.Script(HttpMethod.Put, DomainPath, StubReply.Json(HttpStatusCode.UnprocessableEntity, "{}"));
        var declinedResult = await declined.Plugin.SetContactAsync(ContactChange(NameAmSamples.Contact), Ct);

        incompleteResult.Reason.Should().Be(RegistrarRefusalReason.ContactInvalid);
        incomplete.Server.Requests.Should().BeEmpty();
        declinedResult.Reason.Should().Be(RegistrarRefusalReason.ContactInvalid);
    }

    /// <summary>
    /// A change of the contact that carries extended attributes is refused without a request, because no field of
    /// Name.am that carries them is known and they must not be dropped.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SetContact_WithExtendedAttributes_IsRefusedAndSendsNothing()
    {
        var harness = HarnessWithDomain();
        var context = ContactChange(NameAmSamples.Contact) with { ExtendedAttributes = NameAmSamples.ExtendedAttributes };

        var result = await harness.Plugin.SetContactAsync(context, Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(RegistrarRefusalReason.Other);
        harness.Server.Requests.Should().BeEmpty();
    }

    /// <summary>
    /// A change of the contact sends the contact the host gives for each role, and the registrant for a role it gives
    /// none for; the domain keeps each one.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SetContact_SendsEachRoleItsOwnContact()
    {
        var harness = HarnessWithDomain();
        var context = ContactChange(NameAmSamples.Contact) with { RoleContacts = NameAmSamples.RoleContacts };

        var result = await harness.Plugin.SetContactAsync(context, Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        var body = Change(harness).Json.Present();
        ((string?)body["registrantContacts"].Present()["firstName"]).Should().Be("Ani");
        ((string?)body["administrativeContacts"].Present()["firstName"]).Should().Be("Other");
        ((string?)body["technicalContacts"].Present()["firstName"]).Should().Be("Ani");
        ((string?)body["billingContacts"].Present()["firstName"]).Should().Be("Ani");
        var domain = harness.Server.Find(NameAmSamples.DomainName).Present();
        ((string?)domain.AdministrativeContact.Present()["firstName"]).Should().Be("Other");
    }

    /// <summary>
    /// A change of the contact whose role contact is not complete is refused as invalid without a request.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SetContact_WithAnIncompleteRoleContact_IsRefusedAndSendsNothing()
    {
        var harness = HarnessWithDomain();
        var broken = NameAmSamples.Contact with { Phone = string.Empty };
        var context = ContactChange(NameAmSamples.Contact) with { RoleContacts = new RegistrarRoleContacts(null, broken, null) };

        var result = await harness.Plugin.SetContactAsync(context, Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(RegistrarRefusalReason.ContactInvalid);
        harness.Server.Requests.Should().BeEmpty();
    }

    /// <summary>The DNSSEC records the domain lists are read as the records of the host.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetDnssec_ReadsTheListedRecords()
    {
        var harness = HarnessWithDomain();
        harness.Server.Find(NameAmSamples.DomainName).Present().DnsSec = JsonNode.Parse(
            """[{"validity":true,"tag":12345,"algorithm":13,"digestType":2,"digest":"49FD46E6C4B45C55D4AC69E9"}]""")
            .Present().AsArray();

        var result = await harness.Plugin.GetDnssecAsync(NameAmSamples.DomainContext(), Ct);

        result.Value.Present().Should().Equal(new RegistrarDsRecord(12345, 13, 2, "49FD46E6C4B45C55D4AC69E9"));
    }

    /// <summary>
    /// A domain that lists no DNSSEC records, or a null list, has DNSSEC off; a domain the account does not hold is not
    /// found.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetDnssec_WithoutRecords_IsEmpty_AndAnUnknownDomainIsNotFound()
    {
        var harness = HarnessWithDomain();
        var listed = HarnessWithDomain();
        listed.Server.Find(NameAmSamples.DomainName).Present().DnsSec = new JsonArray();

        var absent = await harness.Plugin.GetDnssecAsync(NameAmSamples.DomainContext(), Ct);
        var empty = await listed.Plugin.GetDnssecAsync(NameAmSamples.DomainContext(), Ct);
        var unknown = await harness.Plugin.GetDnssecAsync(NameAmSamples.DomainContext("ghost.am"), Ct);

        absent.Value.Present().Should().BeEmpty();
        empty.Value.Present().Should().BeEmpty();
        unknown.Outcome.Should().Be(PanelOperationOutcome.NotFound);
    }

    /// <summary>
    /// A DNSSEC record that cannot be read throws instead of being left out, because a record left out would read as
    /// DNSSEC being off.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetDnssec_WithAnUnreadableRecord_Throws()
    {
        var harness = HarnessWithDomain();
        harness.Server.Find(NameAmSamples.DomainName).Present().DnsSec = JsonNode.Parse(
            """[{"validity":true,"tag":"twelve","algorithm":13,"digestType":2,"digest":"49FD"}]""").Present().AsArray();

        var act = () => harness.Plugin.GetDnssecAsync(NameAmSamples.DomainContext(), Ct);

        var thrown = await act.Should().ThrowExactlyAsync<NameAmUnexpectedReplyException>();
        thrown.Which.Kind.Should().Be(NameAmUnexpectedKind.UnreadableDnssec);
    }

    /// <summary>
    /// A set of DNSSEC records is sent as the complete list and the domain keeps it; an empty set switches DNSSEC off.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SetDnssec_SendsTheCompleteList_AndAnEmptySetSwitchesItOff()
    {
        var harness = HarnessWithDomain();
        var record = new RegistrarDsRecord(12345, 13, 2, "49FD46E6C4B45C55D4AC69E9");

        var set = await harness.Plugin.SetDnssecAsync(DnssecChange([record]), Ct);
        var cleared = await harness.Plugin.SetDnssecAsync(DnssecChange([]), Ct);

        set.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        cleared.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        var bodies = harness.Server.Requests.Where(request => request.Method == "PUT").Select(request => request.Body);
        bodies.Should().Equal(
            """{"dnsSec":[{"validity":true,"tag":12345,"algorithm":13,"digestType":2,"digest":"49FD46E6C4B45C55D4AC69E9"}]}""",
            """{"dnsSec":[]}""");
        harness.Server.Find(NameAmSamples.DomainName).Present().DnsSec.Present().Should().BeEmpty();
    }

    /// <summary>The DNSSEC set of a domain the account does not hold is not found.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SetDnssec_OfAnUnknownDomain_IsNotFound()
    {
        var harness = HarnessWithDomain();
        var context = new RegistrarDnssecContext(NameAmSamples.Connection(), new RegistrarDomain("ghost.am", "ghost.am"), []);

        var result = await harness.Plugin.SetDnssecAsync(context, Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.NotFound);
    }

    /// <summary>
    /// The WHOIS answer names the organisation when there is one, otherwise the person, and carries the dates as UTC.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetWhois_NamesTheRegistrant()
    {
        var harness = HarnessWithDomain();
        var domain = harness.Server.Find(NameAmSamples.DomainName).Present();
        var contact = new JsonObject { ["firstName"] = "Ani", ["lastName"] = "Hakobyan" };
        domain.Contact = contact;

        var person = await harness.Plugin.GetWhoisAsync(Whois(NameAmSamples.DomainName), Ct);
        contact["organization"] = "Example LLC";
        var organisation = await harness.Plugin.GetWhoisAsync(Whois(NameAmSamples.DomainName), Ct);

        person.Value.Present().Registrant.Should().Be("Ani Hakobyan");
        person.Value.Present().Registrar.Should().Be("Name.am");
        person.Value.Present().CreatedAt.Should().Be(new DateTimeOffset(2024, 3, 15, 0, 0, 0, TimeSpan.Zero));
        person.Value.Present().ExpiresAt.Should().Be(new DateTimeOffset(2027, 3, 15, 0, 0, 0, TimeSpan.Zero));
        organisation.Value.Present().Registrant.Should().Be("Example LLC");
    }

    /// <summary>A WHOIS answer is not made up: a domain without dates throws.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetWhois_WithoutDates_Throws()
    {
        var harness = HarnessWithDomain();
        harness.Server.Find(NameAmSamples.DomainName).Present().Expiration = null;

        var act = () => harness.Plugin.GetWhoisAsync(Whois(NameAmSamples.DomainName), Ct);

        var thrown = await act.Should().ThrowExactlyAsync<NameAmUnexpectedReplyException>();
        thrown.Which.Kind.Should().Be(NameAmUnexpectedKind.UnreadableWhois);
    }

    /// <summary>A name the account does not hold is not found.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetWhois_OfAnUnknownName_IsNotFound()
    {
        var harness = HarnessWithDomain();

        var result = await harness.Plugin.GetWhoisAsync(Whois("ghost.am"), Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.NotFound);
    }
}
