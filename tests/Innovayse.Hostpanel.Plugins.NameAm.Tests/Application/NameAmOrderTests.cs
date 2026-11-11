using System.Net;
using System.Text.Json.Nodes;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.NameAm.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Application;

/// <summary>
/// The operations that sell and renew domains, against the stand-in Name.am: what is sent, what each answer of Name.am
/// becomes, and what is never done.
/// </summary>
public sealed class NameAmOrderTests
{
    /// <summary>The path of the domain list.</summary>
    private const string ListPath = "/client/domains";

    /// <summary>The path of the purchase.</summary>
    private const string PurchasePath = "/client/carts/purchase";

    /// <summary>A list page that holds the sample domain, still pending.</summary>
    private const string PendingListing =
        """{"docs":[{"domain":"example","tld":"am","status":"pending","records":[]}]}""";

    /// <summary>A list page that holds nothing.</summary>
    private const string EmptyListing = """{"docs":[],"page":1,"totalPages":1,"hasNextPage":false}""";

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

    /// <summary>The answer of Name.am to an order for a name that is taken.</summary>
    private static readonly StubReply TakenReply = StubReply.Json(HttpStatusCode.Conflict, """{"message":"taken"}""");

    /// <summary>Builds a request for the price list.</summary>
    /// <returns>The context.</returns>
    private static RegistrarPricingContext Pricing()
    {
        return new RegistrarPricingContext(NameAmSamples.Connection());
    }

    /// <summary>Counts the requests that went to a path.</summary>
    /// <param name="harness">The harness.</param>
    /// <param name="path">The path.</param>
    /// <returns>The number of requests.</returns>
    private static int Count(NameAmHarness harness, string path)
    {
        return harness.Server.Requests.Count(request => request.Path == path);
    }

    /// <summary>Builds an availability check of a name.</summary>
    /// <param name="name">The name.</param>
    /// <returns>The context.</returns>
    private static RegistrarAvailabilityContext Availability(string name)
    {
        return new RegistrarAvailabilityContext(NameAmSamples.Connection(), name);
    }

    /// <summary>A registration with no account saved is refused as access denied and nothing is sent.</summary>
    /// <param name="email">The e-mail, or <see langword="null"/>.</param>
    /// <param name="password">The password, or <see langword="null"/>.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData(null, "secret")]
    [InlineData("reseller@example.test", null)]
    [InlineData(" ", "secret")]
    public async Task Register_WithoutAnAccount_IsRefusedAndSendsNothing(string? email, string? password)
    {
        var harness = new NameAmHarness();
        var context = NameAmSamples.Register() with { Connection = NameAmSamples.Account(email, password) };

        var result = await harness.Plugin.RegisterAsync(context, CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(RegistrarRefusalReason.AccessDenied);
        harness.Server.Requests.Should().BeEmpty();
    }

    /// <summary>An address that is not https is never sent a password.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Register_WithAnHttpAddress_IsRefusedAndSendsNothing()
    {
        var harness = new NameAmHarness();
        var account = NameAmSamples.Account("a@example.test", "secret", "http://api.name.am.test");
        var context = NameAmSamples.Register() with { Connection = account };

        var result = await harness.Plugin.RegisterAsync(context, CancellationToken.None);

        result.Reason.Should().Be(RegistrarRefusalReason.AccessDenied);
        harness.Server.Requests.Should().BeEmpty();
    }

    /// <summary>
    /// A password Name.am rejects is refused as access denied after the sign in, with nothing bought.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Register_WithARejectedPassword_IsRefusedAfterTheSignIn()
    {
        var harness = new NameAmHarness();
        var account = NameAmSamples.Account(StubNameAmServer.Email, "wrong");
        var context = NameAmSamples.Register() with { Connection = account };

        var result = await harness.Plugin.RegisterAsync(context, CancellationToken.None);

        result.Reason.Should().Be(RegistrarRefusalReason.AccessDenied);
        harness.Server.Requests.Should().ContainSingle().Which.Path.Should().Be("/auth/login");
    }

    /// <summary>An incomplete contact is refused as invalid without a request.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Register_WithAnIncompleteContact_IsRefusedAndSendsNothing()
    {
        var harness = new NameAmHarness();
        var context = NameAmSamples.Register() with { Contact = NameAmSamples.Contact with { Phone = " " } };

        var result = await harness.Plugin.RegisterAsync(context, CancellationToken.None);

        result.Reason.Should().Be(RegistrarRefusalReason.ContactInvalid);
        harness.Server.Requests.Should().BeEmpty();
    }

    /// <summary>A name without a suffix is refused as a top level domain the registrar does not sell.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Register_WithANameWithoutASuffix_IsRefused()
    {
        var harness = new NameAmHarness();
        var context = NameAmSamples.Register() with { DomainName = "nodots" };

        var result = await harness.Plugin.RegisterAsync(context, CancellationToken.None);

        result.Reason.Should().Be(RegistrarRefusalReason.TldNotSupported);
        harness.Server.Requests.Should().BeEmpty();
    }

    /// <summary>
    /// A registration sends the contact for every role, the plan of
    /// its term and the nameservers, and leaves the transfer code out.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Register_SendsTheContactForEveryRoleTheTermAndTheNameservers()
    {
        var harness = new NameAmHarness();
        var context = NameAmSamples.Register() with { Years = 2 };

        await harness.Plugin.RegisterAsync(context, CancellationToken.None);

        var item = harness.Server.Purchases.Should().ContainSingle().Which;
        ((string)item["type"]!).Should().Be("domain_registration");
        ((string)item["plan"]!["_id"]!).Should().Be("2_year_register");
        ((string)item["name"]!).Should().Be("am");
        foreach (var role in ContactRoles)
        {
            ((string)item[role]!["firstName"]!).Should().Be("Ani");
            ((string)item[role]!["zip"]!).Should().Be("0010");
            ((string)item[role]!["fullName"]!).Should().Be("Ani Hakobyan");
        }

        var nameservers = item["nameServers"]!.AsArray().Select(server => (string)server!["hostname"]!);
        nameservers.Should().Equal("ns1.example.test", "ns2.example.test");
        item.AsObject().ContainsKey("transferCode").Should().BeFalse();
    }

    /// <summary>
    /// A registration asks the host to poll, except in test mode where Name.am never activates the domain.
    /// </summary>
    /// <param name="testMode">Whether the account asks for test mode.</param>
    /// <param name="polls">Whether the order asks the host to poll.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task Register_PollsExceptInTestMode(bool testMode, bool polls)
    {
        var harness = new NameAmHarness();

        var result = await harness.Plugin.RegisterAsync(NameAmSamples.Register(testMode), CancellationToken.None);

        result.Value!.RequiresPolling.Should().Be(polls);
        result.Value.ExpiresAt.Should().BeNull("the purchase answer carries no expiry and none is invented");
    }

    /// <summary>
    /// In test mode every request, the sign in included, carries the test parameter, and outside it none does.
    /// </summary>
    /// <param name="testMode">Whether the account asks for test mode.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Requests_CarryTheTestParameterOnlyInTestMode(bool testMode)
    {
        var harness = new NameAmHarness();

        await harness.Plugin.RegisterAsync(NameAmSamples.Register(testMode), CancellationToken.None);

        harness.Server.Requests.Should().NotBeEmpty();
        harness.Server.Requests.Should().OnlyContain(request => request.Url.Contains("testmode=1") == testMode);
    }

    /// <summary>A refusal for insufficient balance is reported as such and the account is not read again.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Register_WhenPaymentIsRequired_IsRefusedForFundsWithoutReadingTheAccountAgain()
    {
        var harness = new NameAmHarness();
        var reply = StubReply.Json(HttpStatusCode.PaymentRequired, """{"message":"Insufficient balance"}""");
        harness.Server.Script(HttpMethod.Post, PurchasePath, reply);

        var result = await harness.Plugin.RegisterAsync(NameAmSamples.Register(), CancellationToken.None);

        result.Reason.Should().Be(RegistrarRefusalReason.InsufficientFunds);
        Count(harness, ListPath).Should().Be(1);
    }

    /// <summary>A name that is taken and not held by the account is refused as unavailable.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Register_WhenTheNameIsTaken_IsRefusedAsUnavailable()
    {
        var harness = new NameAmHarness();
        harness.Server.Script(HttpMethod.Post, PurchasePath, TakenReply);

        var result = await harness.Plugin.RegisterAsync(NameAmSamples.Register(), CancellationToken.None);

        result.Reason.Should().Be(RegistrarRefusalReason.DomainUnavailable);
        Count(harness, ListPath).Should().Be(2, "the account is read again to see if an earlier attempt took it");
    }

    /// <summary>
    /// A refusal that turns out to be an earlier attempt of the same order is a success the account already holds.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Register_WhenRefusedButTheAccountNowHoldsTheName_IsAlreadyApplied()
    {
        var harness = new NameAmHarness();
        harness.Server.Script(HttpMethod.Post, PurchasePath, TakenReply);
        harness.Server.Script(HttpMethod.Get, ListPath, StubReply.Ok(EmptyListing), StubReply.Ok(PendingListing));

        var result = await harness.Plugin.RegisterAsync(NameAmSamples.Register(), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
        result.Value!.RegistrarRef.Should().Be(NameAmSamples.DomainName);
        result.Value.RequiresPolling.Should().BeTrue();
    }

    /// <summary>
    /// An error object in a 200 answer declines the order as other. Its words are never read, so none of them changes
    /// the reason, and none is returned.
    /// </summary>
    /// <param name="message">The message of Name.am.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData("Domain already registered")]
    [InlineData("Not enough: insufficient funds")]
    [InlineData("Invalid plan")]
    public async Task Register_WhenTheBodyReportsAnError_IsRefusedAsOther(string message)
    {
        var harness = new NameAmHarness();
        harness.Server.Script(HttpMethod.Post, PurchasePath, StubReply.Ok($$"""{"message":"{{message}}"}"""));

        var result = await harness.Plugin.RegisterAsync(NameAmSamples.Register(), CancellationToken.None);

        result.Reason.Should().Be(RegistrarRefusalReason.Other);
        result.ToString().Should().NotContain(message);
    }

    /// <summary>A 4xx status that names no cause is refused as other, and a 403 as access denied.</summary>
    /// <param name="status">The status.</param>
    /// <param name="reason">The expected reason.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData(HttpStatusCode.BadRequest, RegistrarRefusalReason.Other)]
    [InlineData(HttpStatusCode.UnprocessableEntity, RegistrarRefusalReason.Other)]
    [InlineData(HttpStatusCode.Forbidden, RegistrarRefusalReason.AccessDenied)]
    public async Task Register_WhenNameAmDeclines_IsRefusedForItsStatus(
        HttpStatusCode status,
        RegistrarRefusalReason reason)
    {
        var harness = new NameAmHarness();
        harness.Server.Script(HttpMethod.Post, PurchasePath, StubReply.Json(status, "{}"));

        var result = await harness.Plugin.RegisterAsync(NameAmSamples.Register(), CancellationToken.None);

        result.Reason.Should().Be(reason);
    }

    /// <summary>
    /// An answer that does not list a purchased item proves nothing, so the outcome is unknown and the call throws.
    /// </summary>
    /// <param name="body">The answer.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData("""{"success":true}""")]
    [InlineData("[]")]
    public async Task Register_WhenTheBodyProvesNoPurchase_Throws(string body)
    {
        var harness = new NameAmHarness();
        harness.Server.Script(HttpMethod.Post, PurchasePath, StubReply.Ok(body));

        var act = () => harness.Plugin.RegisterAsync(NameAmSamples.Register(), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    /// <summary>
    /// A server error and a failed connection leave the outcome unknown,
    /// so each throws its own exception type and nothing is refused.
    /// </summary>
    /// <param name="status">The status Name.am answers the purchase with, or 0 for a connection that fails.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData(502)]
    [InlineData(0)]
    public async Task Register_WhenTheTransportOrTheServerFails_ThrowsAnHttpRequestException(int status)
    {
        var harness = new NameAmHarness();
        var reply = status == 0 ? StubReply.Down() : StubReply.Json((HttpStatusCode)status, "{}");
        harness.Server.Script(HttpMethod.Post, PurchasePath, reply);

        var act = () => harness.Plugin.RegisterAsync(NameAmSamples.Register(), CancellationToken.None);

        await act.Should().ThrowExactlyAsync<HttpRequestException>();
    }

    /// <summary>
    /// A page that is not the API leaves the outcome unknown, so the call throws and nothing is refused.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Register_WhenTheAnswerIsNotTheApi_ThrowsAnInvalidOperationException()
    {
        var harness = new NameAmHarness();
        harness.Server.Script(HttpMethod.Post, PurchasePath, StubReply.Html("<html>maintenance</html>"));

        var act = () => harness.Plugin.RegisterAsync(NameAmSamples.Register(), CancellationToken.None);

        await act.Should().ThrowExactlyAsync<InvalidOperationException>();
    }

    /// <summary>A transfer sends the code and the one year transfer plan, and always asks the host to poll.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Transfer_SendsTheCodeAndThePlan_AndPollsEvenInTestMode()
    {
        var harness = new NameAmHarness();
        var context = NameAmSamples.Transfer() with { Connection = NameAmSamples.Connection(true) };

        var result = await harness.Plugin.TransferAsync(context, CancellationToken.None);

        var item = harness.Server.Purchases.Should().ContainSingle().Which;
        ((string)item["type"]!).Should().Be("domain_transfer");
        ((string)item["plan"]!["_id"]!).Should().Be("1_year_transfer");
        ((string)item["transferCode"]!).Should().Be(NameAmSamples.EppCode);
        result.Value!.RequiresPolling.Should().BeTrue();
    }

    /// <summary>
    /// A transfer without a code is refused as a bad code without a request, and a taken name as not allowed.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Transfer_RefusesABlankCodeAndATakenName()
    {
        var blank = new NameAmHarness();
        var noCode = NameAmSamples.Transfer() with { EppCode = " " };
        var blankResult = await blank.Plugin.TransferAsync(noCode, CancellationToken.None);

        var taken = new NameAmHarness();
        taken.Server.Script(HttpMethod.Post, PurchasePath, StubReply.Json(HttpStatusCode.Conflict, "{}"));
        var takenResult = await taken.Plugin.TransferAsync(NameAmSamples.Transfer(), CancellationToken.None);

        blankResult.Reason.Should().Be(RegistrarRefusalReason.EppCodeInvalid);
        blank.Server.Requests.Should().BeEmpty();
        takenResult.Reason.Should().Be(RegistrarRefusalReason.TransferNotAllowed);
    }

    /// <summary>
    /// A renewal is bought on the renew plan of its term, reports no invented expiry and is a success.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Renew_BuysTheRenewPlan_AndReportsNoExpiry()
    {
        var harness = new NameAmHarness();
        harness.Server.AddDomain(NameAmSamples.DomainName);

        var result = await harness.Plugin.RenewAsync(NameAmSamples.Renew(2, null), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        result.Value!.ExpiresAt.Should().BeNull();
        result.Value.RequiresPolling.Should().BeFalse();
        var item = harness.Server.Purchases.Should().ContainSingle().Which;
        ((string)item["type"]!).Should().Be("domain_renew");
        ((string)item["plan"]!["_id"]!).Should().Be("2_year_renew");
        item.AsObject().ContainsKey("registrantContacts").Should().BeFalse();
    }

    /// <summary>A renewal of a domain the account does not hold is not found and buys nothing.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Renew_OfAnUnknownDomain_IsNotFound()
    {
        var harness = new NameAmHarness();

        var result = await harness.Plugin.RenewAsync(NameAmSamples.Renew(1, null), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.NotFound);
        harness.Server.Purchases.Should().BeEmpty();
    }

    /// <summary>
    /// A refused renewal is never turned into a success because the account holds the domain, and the account is not
    /// read a second time.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Renew_WhenRefused_StaysRefused()
    {
        var harness = new NameAmHarness();
        harness.Server.AddDomain(NameAmSamples.DomainName);
        harness.Server.Script(HttpMethod.Post, PurchasePath, StubReply.Json(HttpStatusCode.Conflict, "{}"));

        var result = await harness.Plugin.RenewAsync(NameAmSamples.Renew(1, null), CancellationToken.None);

        result.Reason.Should().Be(RegistrarRefusalReason.DomainUnavailable);
        Count(harness, ListPath).Should().Be(1);
    }

    /// <summary>
    /// A renewal whose listed expiry is already at or past the held expiry plus the years is not bought again.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Renew_WhenTheExpiryAlreadyCoversTheTerm_IsAlreadyApplied()
    {
        var harness = new NameAmHarness();
        var domain = harness.Server.AddDomain(NameAmSamples.DomainName);
        domain.Expiration = new DateTime(2028, 3, 15, 0, 0, 0, DateTimeKind.Utc);
        var held = new DateTimeOffset(2027, 3, 15, 0, 0, 0, TimeSpan.Zero);

        var result = await harness.Plugin.RenewAsync(NameAmSamples.Renew(1, held), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
        result.Value!.ExpiresAt.Should().Be(new DateTimeOffset(2028, 3, 15, 0, 0, 0, TimeSpan.Zero));
        harness.Server.Purchases.Should().BeEmpty();
    }

    /// <summary>
    /// A domain still pending asks the host to keep polling, and one that is live reports its expiry as UTC.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CheckDomainActive_ReportsPendingAndLive()
    {
        var harness = new NameAmHarness();
        var domain = harness.Server.AddDomain(NameAmSamples.DomainName);
        domain.Status = "pending";
        domain.Expiration = null;

        var pending = await harness.Plugin.CheckDomainActiveAsync(NameAmSamples.DomainContext(), Ct);
        domain.Status = "ACTIVE";
        domain.Expiration = new DateTime(2031, 3, 15, 0, 0, 0, DateTimeKind.Utc);
        var live = await harness.Plugin.CheckDomainActiveAsync(NameAmSamples.DomainContext(), CancellationToken.None);

        pending.Value!.RequiresPolling.Should().BeTrue();
        pending.Value.ExpiresAt.Should().BeNull();
        live.Value!.RequiresPolling.Should().BeFalse();
        live.Value.ExpiresAt.Should().Be(new DateTimeOffset(2031, 3, 15, 0, 0, 0, TimeSpan.Zero));
    }

    /// <summary>A live domain without a readable expiry reports none, and no date is invented.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CheckDomainActive_WithoutAnExpiry_ReportsNone()
    {
        var harness = new NameAmHarness();
        harness.Server.AddDomain(NameAmSamples.DomainName).Expiration = null;

        var result = await harness.Plugin.CheckDomainActiveAsync(NameAmSamples.DomainContext(), CancellationToken.None);

        result.Value!.RequiresPolling.Should().BeFalse();
        result.Value.ExpiresAt.Should().BeNull();
    }

    /// <summary>
    /// A domain on the second page of the list is found, and one on no page is not found after the last page.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CheckDomainActive_FollowsThePagesOfTheList()
    {
        var harness = new NameAmHarness { Server = { PageSize = 1 } };
        harness.Server.AddDomain("other.am");
        harness.Server.AddDomain(NameAmSamples.DomainName);

        var found = await harness.Plugin.CheckDomainActiveAsync(NameAmSamples.DomainContext(), Ct);
        var missing = await harness.Plugin.CheckDomainActiveAsync(NameAmSamples.DomainContext("ghost.am"), Ct);

        found.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        missing.Outcome.Should().Be(PanelOperationOutcome.NotFound);
        harness.Server.Requests.Where(request => request.Path == ListPath && request.Query.Contains("page=2")).Should()
            .HaveCount(2);
    }

    /// <summary>
    /// A list that is not the shape of Name.am is not read as "no such domain", because a domain wrongly reported
    /// missing would be bought twice.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Register_WhenTheListIsNotTheApi_ThrowsInsteadOfBuying()
    {
        var harness = new NameAmHarness();
        harness.Server.Script(HttpMethod.Get, ListPath, StubReply.Ok("""{"unexpected":true}"""));

        var act = () => harness.Plugin.RegisterAsync(NameAmSamples.Register(), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
        harness.Server.Purchases.Should().BeEmpty();
    }

    /// <summary>
    /// The availability check says a free name is available and
    /// a held name is not, and refuses a name without a suffix.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CheckAvailability_AnswersFromNameAm()
    {
        var harness = new NameAmHarness();
        harness.Server.AddDomain("taken.am");

        var free = await harness.Plugin.CheckAvailabilityAsync(Availability("free.am"), CancellationToken.None);
        var taken = await harness.Plugin.CheckAvailabilityAsync(Availability("taken.am"), CancellationToken.None);
        var bad = await harness.Plugin.CheckAvailabilityAsync(Availability("nodots"), CancellationToken.None);

        free.Value!.IsAvailable.Should().BeTrue();
        taken.Value!.IsAvailable.Should().BeFalse();
        bad.Reason.Should().Be(RegistrarRefusalReason.TldNotSupported);
        var check = harness.Server.Requests.First(request => request.Path == "/client/domains/check").Json!;
        ((string)check[0]!["tld"]!).Should().Be("am");
    }

    /// <summary>An availability answer that is not a list throws instead of reporting the name taken.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CheckAvailability_WhenTheAnswerIsNotAList_Throws()
    {
        var harness = new NameAmHarness();
        harness.Server.Script(HttpMethod.Post, "/client/domains/check", StubReply.Ok("{}"));

        var act = () => harness.Plugin.CheckAvailabilityAsync(Availability("free.am"), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    /// <summary>
    /// The price list reads both price shapes, skips what cannot be read and states each price exactly.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetTldPricing_ReadsExactPricesAndSkipsWhatCannotBeRead()
    {
        var harness = new NameAmHarness();
        harness.Server.ProductsJson = """
            [
              {"name": 123, "plans": []},
              {"name": "bad", "plans": "none"},
              {"name": "odd", "plans": [{"behavior": "register", "duration": "one", "currentPrice": 100}]},
              {"name": ".AM", "plans": [
                {"behavior": "register", "duration": 1, "currentPrice": "5000.50"},
                {"behavior": "renew", "duration": 2, "currentPrice": 9000},
                {"behavior": "transfer", "duration": 1, "currentPrice": "oops"},
                {"behavior": "renew", "duration": 3, "currentPrice": 100},
                {"behavior": "renew", "duration": 3, "currentPrice": 200}
              ]}
            ]
            """;

        var result = await harness.Plugin.GetTldPricingAsync(Pricing(), Ct);

        var am = result.Value!.Should().ContainSingle().Which;
        am.Tld.Should().Be("am");
        am.Currency.Should().Be("AMD");
        am.Register.Should().Equal(new Dictionary<int, decimal> { [1] = 5000.50m });
        am.Renew.Should().Equal(new Dictionary<int, decimal> { [2] = 9000m });
        am.Transfer.Should().BeEmpty();
    }

    /// <summary>A product list that is not a list throws instead of answering an empty price list.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetTldPricing_WhenTheAnswerIsNotAList_Throws()
    {
        var harness = new NameAmHarness();
        harness.Server.ProductsJson = "{}";

        var act = () => harness.Plugin.GetTldPricingAsync(Pricing(), Ct);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    /// <summary>A purchase item is sent as one JSON list, as Name.am expects.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Purchase_IsSentAsAOneItemList()
    {
        var harness = new NameAmHarness();

        await harness.Plugin.RegisterAsync(NameAmSamples.Register(), CancellationToken.None);

        var body = harness.Server.Requests.Single(request => request.Path == PurchasePath).Json!;
        body.Should().BeOfType<JsonArray>().Which.Should().ContainSingle();
    }
}
