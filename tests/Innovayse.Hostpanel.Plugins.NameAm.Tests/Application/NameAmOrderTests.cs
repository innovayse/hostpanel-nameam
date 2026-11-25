using System.Net;
using System.Text.Json.Nodes;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.NameAm.Domain;
using Innovayse.Hostpanel.Plugins.NameAm.Domain.Enums;
using Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Configuration;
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

    /// <summary>A list page that never ends: it names no domain and always says another page follows.</summary>
    private const string EndlessListing = """{"docs":[],"hasNextPage":true}""";

    /// <summary>The expiry the host holds before a renewal of the sample domain.</summary>
    private static readonly DateTimeOffset HeldExpiry = new(2027, 3, 15, 0, 0, 0, TimeSpan.Zero);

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

    /// <summary>Builds a list page that holds the sample domain, live, with an expiry in a year.</summary>
    /// <param name="year">The year the domain expires, on the fifteenth of March.</param>
    /// <returns>The JSON of the page.</returns>
    private static string ExpiringListing(int year)
    {
        return $$"""
            {"docs":[{"domain":"example","tld":"am","status":"active",
            "expiration":"{{year}}-03-15T00:00:00","records":[]}]}
            """;
    }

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
    /// A registration sends the contact for every role, the plan of its term and the nameservers, and leaves the
    /// transfer code out.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Register_SendsTheContactForEveryRoleTheTermAndTheNameservers()
    {
        var harness = new NameAmHarness();
        var context = NameAmSamples.Register() with { Years = 2 };

        await harness.Plugin.RegisterAsync(context, CancellationToken.None);

        var item = harness.Server.Purchases.Should().ContainSingle().Which;
        ((string?)item["type"]).Should().Be("domain_registration");
        ((string?)item["plan"].Present()["_id"]).Should().Be("2_year_register");
        ((string?)item["name"]).Should().Be("am");
        foreach (var role in ContactRoles)
        {
            ((string?)item[role].Present()["firstName"]).Should().Be("Ani");
            ((string?)item[role].Present()["zip"]).Should().Be("0010");
            ((string?)item[role].Present()["fullName"]).Should().Be("Ani Hakobyan");
        }

        var servers = item["nameServers"].Present().AsArray();
        var nameservers = servers.Select(server => (string?)server.Present()["hostname"]);
        nameservers.Should().Equal("ns1.example.test", "ns2.example.test");
        item.AsObject().ContainsKey("transferCode").Should().BeFalse();
    }

    /// <summary>A registration asks the host to poll, and states no expiry the purchase answer did not carry.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Register_AsksTheHostToPoll()
    {
        var harness = new NameAmHarness();

        var result = await harness.Plugin.RegisterAsync(NameAmSamples.Register(), CancellationToken.None);

        result.Value.Present().RequiresPolling.Should().BeTrue();
        result.Value.Present().ExpiresAt.Should().BeNull("the purchase answer carries no expiry and none is invented");
    }

    /// <summary>
    /// No request carries a test parameter: the documentation of Name.am shows none, so the plugin never claims a mode
    /// in which nothing is bought.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Requests_CarryNoTestParameter()
    {
        var harness = new NameAmHarness();

        await harness.Plugin.RegisterAsync(NameAmSamples.Register(), CancellationToken.None);

        harness.Server.Requests.Should().NotBeEmpty();
        harness.Server.Requests.Should().OnlyContain(request => !request.Url.Contains("testmode"));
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
        result.Value.Present().RegistrarRef.Should().Be(NameAmSamples.DomainName);
        result.Value.Present().RequiresPolling.Should().BeTrue();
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
        harness.Log.Messages.Should().NotBeEmpty().And.NotContain(line => line.Contains(message));
    }

    /// <summary>
    /// A 400 and a 422 are refused as other, and a 401 and a 403 as access denied. These four are the only 4xx statuses
    /// that settle a purchase with a refusal of the request.
    /// </summary>
    /// <param name="status">The status.</param>
    /// <param name="reason">The expected reason.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData(HttpStatusCode.BadRequest, RegistrarRefusalReason.Other)]
    [InlineData(HttpStatusCode.UnprocessableEntity, RegistrarRefusalReason.Other)]
    [InlineData(HttpStatusCode.Unauthorized, RegistrarRefusalReason.AccessDenied)]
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

        var thrown = await act.Should().ThrowExactlyAsync<NameAmUnexpectedReplyException>();
        thrown.Which.Kind.Should().Be(NameAmUnexpectedKind.NoProofOfPurchase);
    }

    /// <summary>
    /// A rate limit, a request timeout and a server error leave the outcome unknown, so each throws as unavailable with
    /// its own kind and nothing is refused.
    /// </summary>
    /// <param name="status">The status Name.am answers the purchase with.</param>
    /// <param name="kind">The kind of failure the exception names.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData(HttpStatusCode.BadGateway, NameAmUnavailableKind.ServerError)]
    [InlineData(HttpStatusCode.InternalServerError, NameAmUnavailableKind.ServerError)]
    [InlineData(HttpStatusCode.TooManyRequests, NameAmUnavailableKind.RateLimited)]
    [InlineData(HttpStatusCode.RequestTimeout, NameAmUnavailableKind.Timeout)]
    public async Task Register_WhenTheServerCannotSettleTheOrder_ThrowsUnavailable(
        HttpStatusCode status,
        NameAmUnavailableKind kind)
    {
        var harness = new NameAmHarness();
        harness.Server.Script(HttpMethod.Post, PurchasePath, StubReply.Json(status, "{}"));

        var act = () => harness.Plugin.RegisterAsync(NameAmSamples.Register(), CancellationToken.None);

        var thrown = await act.Should().ThrowExactlyAsync<NameAmUnavailableException>();
        thrown.Which.Kind.Should().Be(kind);
        thrown.Which.Status.Should().Be((int)status);
    }

    /// <summary>A connection that fails leaves the outcome unknown, so the call throws as unreachable.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Register_WhenTheConnectionFails_ThrowsUnreachable()
    {
        var harness = new NameAmHarness();
        harness.Server.Script(HttpMethod.Post, PurchasePath, StubReply.Down());

        var act = () => harness.Plugin.RegisterAsync(NameAmSamples.Register(), CancellationToken.None);

        var thrown = await act.Should().ThrowExactlyAsync<NameAmUnavailableException>();
        thrown.Which.Kind.Should().Be(NameAmUnavailableKind.Unreachable);
        thrown.Which.Status.Should().BeNull();
    }

    /// <summary>
    /// A status that is a wrong route, not an answer about the order, leaves the outcome unknown: it is never read as a
    /// refusal of the order, and the exception holds a fixed phrase with the status number only.
    /// </summary>
    /// <param name="status">The status Name.am answers the purchase with.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.MethodNotAllowed)]
    [InlineData(HttpStatusCode.Gone)]
    [InlineData(HttpStatusCode.UnsupportedMediaType)]
    public async Task Register_WhenTheRouteIsWrong_Throws(HttpStatusCode status)
    {
        var harness = new NameAmHarness();
        harness.Server.Script(HttpMethod.Post, PurchasePath, StubReply.Json(status, """{"message":"no such route"}"""));

        var act = () => harness.Plugin.RegisterAsync(NameAmSamples.Register(), CancellationToken.None);

        var thrown = await act.Should().ThrowExactlyAsync<NameAmUnexpectedReplyException>();
        thrown.Which.Kind.Should().Be(NameAmUnexpectedKind.UnexpectedStatus);
        thrown.Which.Status.Should().Be((int)status);
        thrown.Which.Message.Should().NotContain("no such route");
    }

    /// <summary>
    /// A sign in refused for the account (400, 401, 403, 422) is access denied, and a wrong route (404, 405, 410, 415)
    /// throws, because it says nothing about the account.
    /// </summary>
    /// <param name="status">The status Name.am answers the sign in with.</param>
    /// <param name="denied">Whether the account is refused; otherwise the call throws.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData(HttpStatusCode.BadRequest, true)]
    [InlineData(HttpStatusCode.Unauthorized, true)]
    [InlineData(HttpStatusCode.Forbidden, true)]
    [InlineData(HttpStatusCode.UnprocessableEntity, true)]
    [InlineData(HttpStatusCode.NotFound, false)]
    [InlineData(HttpStatusCode.MethodNotAllowed, false)]
    [InlineData(HttpStatusCode.Gone, false)]
    [InlineData(HttpStatusCode.UnsupportedMediaType, false)]
    public async Task Register_WhenTheSignInAnswersAStatus_OnlyARefusalOfTheAccountIsAccessDenied(
        HttpStatusCode status,
        bool denied)
    {
        var harness = new NameAmHarness();
        harness.Server.Script(HttpMethod.Post, "/auth/login", StubReply.Json(status, "{}"));

        var act = () => harness.Plugin.RegisterAsync(NameAmSamples.Register(), CancellationToken.None);

        if (denied)
        {
            var result = await act();
            result.Reason.Should().Be(RegistrarRefusalReason.AccessDenied);
        }
        else
        {
            var thrown = await act.Should().ThrowExactlyAsync<NameAmUnexpectedReplyException>();
            thrown.Which.Kind.Should().Be(NameAmUnexpectedKind.UnexpectedStatus);
        }

        harness.Server.Purchases.Should().BeEmpty();
    }

    /// <summary>
    /// A page that is not the API leaves the outcome unknown, so the call throws and nothing is refused.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Register_WhenTheAnswerIsNotTheApi_ThrowsUnexpectedReply()
    {
        var harness = new NameAmHarness();
        harness.Server.Script(HttpMethod.Post, PurchasePath, StubReply.Html("<html>maintenance</html>"));

        var act = () => harness.Plugin.RegisterAsync(NameAmSamples.Register(), CancellationToken.None);

        var thrown = await act.Should().ThrowExactlyAsync<NameAmUnexpectedReplyException>();
        thrown.Which.Kind.Should().Be(NameAmUnexpectedKind.NotApi);
    }

    /// <summary>A transfer sends the code and the one year transfer plan, and always asks the host to poll.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Transfer_SendsTheCodeAndThePlan_AndAsksTheHostToPoll()
    {
        var harness = new NameAmHarness();

        var result = await harness.Plugin.TransferAsync(NameAmSamples.Transfer(), CancellationToken.None);

        var item = harness.Server.Purchases.Should().ContainSingle().Which;
        ((string?)item["type"]).Should().Be("domain_transfer");
        ((string?)item["plan"].Present()["_id"]).Should().Be("1_year_transfer");
        ((string?)item["transferCode"]).Should().Be(NameAmSamples.EppCode);
        result.Value.Present().RequiresPolling.Should().BeTrue();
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
        result.Value.Present().ExpiresAt.Should().BeNull();
        result.Value.Present().RequiresPolling.Should().BeFalse();
        var item = harness.Server.Purchases.Should().ContainSingle().Which;
        ((string?)item["type"]).Should().Be("domain_renew");
        ((string?)item["plan"].Present()["_id"]).Should().Be("2_year_renew");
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
    /// A refused renewal is never turned into a success because the account holds the domain: the account is read
    /// again, and only an expiry that now covers the term shows an earlier attempt went through.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Renew_WhenRefusedAndTheExpiryStillShortOfTheTerm_StaysRefused()
    {
        var harness = new NameAmHarness();
        harness.Server.AddDomain(NameAmSamples.DomainName);
        harness.Server.Script(HttpMethod.Post, PurchasePath, StubReply.Json(HttpStatusCode.Conflict, "{}"));

        var result = await harness.Plugin.RenewAsync(NameAmSamples.Renew(1, HeldExpiry), CancellationToken.None);

        result.Reason.Should().Be(RegistrarRefusalReason.DomainUnavailable);
        Count(harness, ListPath).Should().Be(2, "the account is read again to see if an earlier attempt renewed it");
    }

    /// <summary>
    /// A refusal, whether a 409 or an error object in a 200 answer, that follows a renewal which did go through is a
    /// success already applied, because the listed expiry now covers the term.
    /// </summary>
    /// <param name="status">The status of the refusal.</param>
    /// <param name="body">The body of the refusal.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData(HttpStatusCode.Conflict, "{}")]
    [InlineData(HttpStatusCode.OK, """{"message":"already renewed"}""")]
    public async Task Renew_WhenRefusedButTheExpiryNowCoversTheTerm_IsAlreadyApplied(HttpStatusCode status, string body)
    {
        var harness = new NameAmHarness();
        harness.Server.AddDomain(NameAmSamples.DomainName);
        harness.Server.Script(HttpMethod.Post, PurchasePath, StubReply.Json(status, body));
        harness.Server.Script(
            HttpMethod.Get,
            ListPath,
            StubReply.Ok(ExpiringListing(2027)),
            StubReply.Ok(ExpiringListing(2028)));

        var result = await harness.Plugin.RenewAsync(NameAmSamples.Renew(1, HeldExpiry), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
        result.Value.Present().ExpiresAt.Should().Be(new DateTimeOffset(2028, 3, 15, 0, 0, 0, TimeSpan.Zero));
    }

    /// <summary>
    /// Out of funds and not allowed say nothing about an earlier attempt, so the account is not read again.
    /// </summary>
    /// <param name="status">The status of the refusal.</param>
    /// <param name="reason">The reason the renewal is refused for.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData(HttpStatusCode.PaymentRequired, RegistrarRefusalReason.InsufficientFunds)]
    [InlineData(HttpStatusCode.Forbidden, RegistrarRefusalReason.AccessDenied)]
    public async Task Renew_WhenFundsOrRightsAreLacking_IsRefusedWithoutReadingTheAccountAgain(
        HttpStatusCode status,
        RegistrarRefusalReason reason)
    {
        var harness = new NameAmHarness();
        harness.Server.AddDomain(NameAmSamples.DomainName);
        harness.Server.Script(HttpMethod.Post, PurchasePath, StubReply.Json(status, "{}"));

        var result = await harness.Plugin.RenewAsync(NameAmSamples.Renew(1, HeldExpiry), CancellationToken.None);

        result.Reason.Should().Be(reason);
        Count(harness, ListPath).Should().Be(1);
    }

    /// <summary>
    /// A host that sends no expiry gives the plugin nothing to compare, so the renewal is bought at once and a repeat
    /// buys again. This is the documented contract, and only a host that sends the expiry it held is protected.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Renew_WithoutTheExpiryTheHostHeld_IsBoughtAgainByARepeat()
    {
        var harness = new NameAmHarness();
        harness.Server.AddDomain(NameAmSamples.DomainName);

        var first = await harness.Plugin.RenewAsync(NameAmSamples.Renew(1, null), CancellationToken.None);
        var repeat = await harness.Plugin.RenewAsync(NameAmSamples.Renew(1, null), CancellationToken.None);

        first.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        repeat.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        harness.Server.Purchases.Should().HaveCount(2);
    }

    /// <summary>
    /// A host that sends the expiry it held is protected: the repeat of a renewal that went through buys nothing.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Renew_WithTheExpiryTheHostHeld_IsNotBoughtAgainByARepeat()
    {
        var harness = new NameAmHarness();
        harness.Server.AddDomain(NameAmSamples.DomainName);

        var first = await harness.Plugin.RenewAsync(NameAmSamples.Renew(1, HeldExpiry), CancellationToken.None);
        var repeat = await harness.Plugin.RenewAsync(NameAmSamples.Renew(1, HeldExpiry), CancellationToken.None);

        first.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        repeat.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
        harness.Server.Purchases.Should().ContainSingle();
    }

    /// <summary>
    /// A host that holds an expiry while the account lists none cannot have a repeat recognised, so the renewal is
    /// refused and nothing is bought blind. A refusal is an answer, so the host does not retry for ever.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Renew_WhenTheHostHoldsAnExpiryButTheListShowsNone_IsRefusedAndBuysNothing()
    {
        var harness = new NameAmHarness();
        harness.Server.AddDomain(NameAmSamples.DomainName).Expiration = null;

        var result = await harness.Plugin.RenewAsync(NameAmSamples.Renew(1, HeldExpiry), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(RegistrarRefusalReason.Other);
        harness.Server.Purchases.Should().BeEmpty();
    }

    /// <summary>
    /// A host that holds no expiry renews at once even when the list shows none: there is nothing to compare, and the
    /// refusal above is only for a comparison that cannot be made.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Renew_WhenTheHostHoldsNoExpiryAndTheListShowsNone_RenewsAtOnce()
    {
        var harness = new NameAmHarness();
        harness.Server.AddDomain(NameAmSamples.DomainName).Expiration = null;

        var result = await harness.Plugin.RenewAsync(NameAmSamples.Renew(1, null), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        harness.Server.Purchases.Should().ContainSingle();
    }

    /// <summary>
    /// A registration that asks for WHOIS privacy buys the domain and then turns the privacy on: the cart has no field
    /// for it, so it is a change of the domain, sent after the purchase and carrying only that switch.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Register_WithWhoisPrivacy_BuysThenTurnsThePrivacyOn()
    {
        var harness = new NameAmHarness();
        var context = NameAmSamples.Register() with { WhoisPrivacy = true };

        var result = await harness.Plugin.RegisterAsync(context, CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        var calls = harness.Server.Requests.Select(request => $"{request.Method} {request.Path}").ToList();
        calls.Should().ContainInOrder($"POST {PurchasePath}", "PUT /client/domains/example.am");
        var change = harness.Server.Requests.Single(request => request.Method == "PUT");
        change.Body.Should().Be("""{"whoIsPrivacyStatus":true}""");
        harness.Server.Find(NameAmSamples.DomainName).Present().WhoisPrivacy.Should().BeTrue();
    }

    /// <summary>
    /// A registration that asks for automatic renewal does not switch on the renewal of Name.am: the host raises the
    /// renewal invoice itself and renews through the plugin once it is paid, so a renewal by Name.am as well would
    /// charge twice. Only the privacy is turned on, and the renewal stays as Name.am has it.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Register_WithAutoRenewAndPrivacy_TurnsOnOnlyThePrivacy()
    {
        var harness = new NameAmHarness();
        var context = NameAmSamples.Register() with { AutoRenew = true, WhoisPrivacy = true };

        var result = await harness.Plugin.RegisterAsync(context, CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        var change = harness.Server.Requests.Single(request => request.Method == "PUT");
        change.Body.Should().Be("""{"whoIsPrivacyStatus":true}""");
        harness.Server.Find(NameAmSamples.DomainName).Present().AutoRenew.Should().BeFalse();
    }

    /// <summary>A registration that asks for automatic renewal alone sends no change at all.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Register_WithAutoRenewOnly_SendsNoChange()
    {
        var harness = new NameAmHarness();
        var context = NameAmSamples.Register() with { AutoRenew = true };

        var result = await harness.Plugin.RegisterAsync(context, CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        harness.Server.Requests.Should().NotContain(request => request.Method == "PUT");
        harness.Server.Find(NameAmSamples.DomainName).Present().AutoRenew.Should().BeFalse();
    }

    /// <summary>A registration that asks for neither switch sends no change after the purchase.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Register_WithoutSwitches_SendsNoChange()
    {
        var harness = new NameAmHarness();

        var result = await harness.Plugin.RegisterAsync(NameAmSamples.Register(), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        harness.Server.Requests.Should().NotContain(request => request.Method == "PUT");
    }

    /// <summary>
    /// While the new domain is still pending Name.am refuses the change that sets the privacy. The domain is bought, but
    /// the host creates no row for a refusal, so the call throws instead: the host repeats it, and once the domain
    /// takes changes the repeat finds it, buys nothing and sets the privacy.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Register_WhenThePendingDomainRefusesTheSwitches_Throws_AndTheRepeatBuysNothingAndSetsThem()
    {
        var harness = new NameAmHarness();
        harness.Server.PendingDomainsRefuseChanges = true;
        var context = NameAmSamples.Register() with { WhoisPrivacy = true };

        var first = () => harness.Plugin.RegisterAsync(context, CancellationToken.None);

        var thrown = await first.Should().ThrowExactlyAsync<NameAmUnexpectedReplyException>();
        thrown.Which.Kind.Should().Be(NameAmUnexpectedKind.SettingsNotApplied);
        harness.Server.Purchases.Should().ContainSingle();
        harness.Server.Find(NameAmSamples.DomainName).Present().WhoisPrivacy.Should().BeFalse();

        harness.Server.PendingDomainsRefuseChanges = false;
        var repeat = await harness.Plugin.RegisterAsync(context, CancellationToken.None);

        repeat.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
        repeat.Value.Present().RequiresPolling.Should().BeTrue("the domain is still pending");
        harness.Server.Purchases.Should().ContainSingle("the repeat found the domain and bought nothing");
        harness.Server.Find(NameAmSamples.DomainName).Present().WhoisPrivacy.Should().BeTrue();
    }

    /// <summary>
    /// A refusal of the change for another reason, here a rejected body, also throws: the domain is bought either way,
    /// so the order is never answered as refused.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Register_WhenTheSwitchesAreDeclined_Throws()
    {
        var harness = new NameAmHarness();
        var context = NameAmSamples.Register() with { WhoisPrivacy = true };
        const string path = "/client/domains/example.am";
        harness.Server.Script(HttpMethod.Put, path, StubReply.Json(HttpStatusCode.UnprocessableEntity, "{}"));

        var act = () => harness.Plugin.RegisterAsync(context, CancellationToken.None);

        var thrown = await act.Should().ThrowExactlyAsync<NameAmUnexpectedReplyException>();
        thrown.Which.Kind.Should().Be(NameAmUnexpectedKind.SettingsNotApplied);
        harness.Server.Purchases.Should().ContainSingle();
    }

    /// <summary>
    /// A transfer that asks for WHOIS privacy is refused without a request: a transfer takes days and the domain is not
    /// in the account to change until it ends, so the privacy cannot be set and must not be dropped.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Transfer_WithWhoisPrivacy_IsRefusedAndSendsNothing()
    {
        var harness = new NameAmHarness();
        var context = NameAmSamples.Transfer() with { WhoisPrivacy = true };

        var result = await harness.Plugin.TransferAsync(context, CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(RegistrarRefusalReason.Other);
        harness.Server.Requests.Should().BeEmpty();
    }

    /// <summary>
    /// A registration that carries extended attributes is refused without a request: no field of Name.am that carries
    /// them is known, and an order without them would register a domain without what the registry asked for.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Register_WithExtendedAttributes_IsRefusedAndSendsNothing()
    {
        var harness = new NameAmHarness();
        var context = NameAmSamples.Register() with { ExtendedAttributes = NameAmSamples.ExtendedAttributes };

        var result = await harness.Plugin.RegisterAsync(context, CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(RegistrarRefusalReason.Other);
        harness.Server.Requests.Should().BeEmpty();
    }

    /// <summary>
    /// A registration sends the contact the host gives for the administrative role, and the registrant for the roles
    /// it gives none for.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Register_SendsTheRoleContactsTheHostGives_AndTheRegistrantForTheRest()
    {
        var harness = new NameAmHarness();
        var context = NameAmSamples.Register() with { RoleContacts = NameAmSamples.RoleContacts };

        await harness.Plugin.RegisterAsync(context, CancellationToken.None);

        var item = harness.Server.Purchases.Should().ContainSingle().Which;
        ((string?)item["registrantContacts"].Present()["firstName"]).Should().Be("Ani");
        ((string?)item["administrativeContacts"].Present()["firstName"]).Should().Be("Other");
        ((string?)item["technicalContacts"].Present()["firstName"]).Should().Be("Ani");
        ((string?)item["billingContacts"].Present()["firstName"]).Should().Be("Ani");
    }

    /// <summary>A transfer sends the role contacts the host gives, like a registration.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Transfer_SendsTheRoleContactsTheHostGives()
    {
        var harness = new NameAmHarness();
        var other = NameAmSamples.Contact with { FirstName = "Tech" };
        var context = NameAmSamples.Transfer() with { RoleContacts = new RegistrarRoleContacts(null, other, null) };

        await harness.Plugin.TransferAsync(context, CancellationToken.None);

        var item = harness.Server.Purchases.Should().ContainSingle().Which;
        ((string?)item["administrativeContacts"].Present()["firstName"]).Should().Be("Ani");
        ((string?)item["technicalContacts"].Present()["firstName"]).Should().Be("Tech");
    }

    /// <summary>
    /// A role contact that is not complete is refused as an invalid contact without a request, for a registration and
    /// a transfer alike.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Order_WithAnIncompleteRoleContact_IsRefusedAndSendsNothing()
    {
        var broken = NameAmSamples.Contact with { Email = string.Empty };
        var roles = new RegistrarRoleContacts(null, null, broken);
        var registration = new NameAmHarness();
        var transfer = new NameAmHarness();

        var registered = await registration.Plugin.RegisterAsync(
            NameAmSamples.Register() with { RoleContacts = roles },
            CancellationToken.None);
        var transferred = await transfer.Plugin.TransferAsync(
            NameAmSamples.Transfer() with { RoleContacts = roles },
            CancellationToken.None);

        registered.Reason.Should().Be(RegistrarRefusalReason.ContactInvalid);
        transferred.Reason.Should().Be(RegistrarRefusalReason.ContactInvalid);
        registration.Server.Requests.Should().BeEmpty();
        transfer.Server.Requests.Should().BeEmpty();
    }

    /// <summary>A transfer that carries extended attributes is refused without a request, for the same reason.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Transfer_WithExtendedAttributes_IsRefusedAndSendsNothing()
    {
        var harness = new NameAmHarness();
        var context = NameAmSamples.Transfer() with { ExtendedAttributes = NameAmSamples.ExtendedAttributes };

        var result = await harness.Plugin.TransferAsync(context, CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(RegistrarRefusalReason.Other);
        harness.Server.Requests.Should().BeEmpty();
    }

    /// <summary>
    /// A name in capitals is bought in lower case, and an Armenian name is sent in its ASCII form, the one the
    /// registrar lists.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Register_WithAnArmenianName_SendsTheNormalizedName()
    {
        var harness = new NameAmHarness();
        var context = NameAmSamples.Register() with { DomainName = "Example.\u0570\u0561\u0575" };

        var result = await harness.Plugin.RegisterAsync(context, CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        var item = harness.Server.Purchases.Should().ContainSingle().Which;
        ((string?)item["domain"]).Should().Be("example.xn--y9a3aq");
        ((string?)item["name"]).Should().Be("xn--y9a3aq");
    }

    /// <summary>A repeat of an Armenian registration meets the domain the list shows and buys nothing twice.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Register_OfAnArmenianNameTwice_BuysOnce()
    {
        var harness = new NameAmHarness();
        var context = NameAmSamples.Register() with { DomainName = "example.\u0570\u0561\u0575" };

        await harness.Plugin.RegisterAsync(context, CancellationToken.None);
        var repeat = await harness.Plugin.RegisterAsync(context, CancellationToken.None);

        repeat.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
        harness.Server.Purchases.Should().ContainSingle();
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
        result.Value.Present().ExpiresAt.Should().Be(new DateTimeOffset(2028, 3, 15, 0, 0, 0, TimeSpan.Zero));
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

        pending.Value.Present().RequiresPolling.Should().BeTrue();
        pending.Value.Present().ExpiresAt.Should().BeNull();
        live.Value.Present().RequiresPolling.Should().BeFalse();
        live.Value.Present().ExpiresAt.Should().Be(new DateTimeOffset(2031, 3, 15, 0, 0, 0, TimeSpan.Zero));
    }

    /// <summary>A live domain without a readable expiry reports none, and no date is invented.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CheckDomainActive_WithoutAnExpiry_ReportsNone()
    {
        var harness = new NameAmHarness();
        harness.Server.AddDomain(NameAmSamples.DomainName).Expiration = null;

        var result = await harness.Plugin.CheckDomainActiveAsync(NameAmSamples.DomainContext(), CancellationToken.None);

        result.Value.Present().RequiresPolling.Should().BeFalse();
        result.Value.Present().ExpiresAt.Should().BeNull();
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
    /// A list that never reaches its last page is read up to the page limit and then throws, so it cannot hold a call
    /// for ever and is not read as "no such domain".
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CheckDomainActive_WhenTheListNeverEnds_ThrowsAtThePageLimit()
    {
        var harness = new NameAmHarness();
        harness.Server.Script(HttpMethod.Get, ListPath, StubReply.Ok(EndlessListing));

        var act = () => harness.Plugin.CheckDomainActiveAsync(NameAmSamples.DomainContext(), Ct);

        var thrown = await act.Should().ThrowExactlyAsync<NameAmUnexpectedReplyException>();
        thrown.Which.Kind.Should().Be(NameAmUnexpectedKind.ListNeverEnds);
        Count(harness, ListPath).Should().Be(NameAmLimits.MaxListPages);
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

        var thrown = await act.Should().ThrowExactlyAsync<NameAmUnexpectedReplyException>();
        thrown.Which.Kind.Should().Be(NameAmUnexpectedKind.NotApi);
        harness.Server.Purchases.Should().BeEmpty();
    }

    /// <summary>
    /// The availability check says a free name is available and a held name is not, and refuses a name without a
    /// suffix.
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

        free.Value.Present().IsAvailable.Should().BeTrue();
        taken.Value.Present().IsAvailable.Should().BeFalse();
        bad.Reason.Should().Be(RegistrarRefusalReason.TldNotSupported);
        var check = harness.Server.Requests.First(request => request.Path == "/client/domains/check").Json.Present();
        ((string?)check[0].Present()["tld"]).Should().Be("am");
    }

    /// <summary>
    /// The availability check reads the map keyed by the name that the documentation of Name.am shows, as well as a
    /// list.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CheckAvailability_ReadsAMapKeyedByTheName()
    {
        var harness = new NameAmHarness();
        harness.Server.CheckAnswersAMap = true;
        harness.Server.AddDomain("taken.am");

        var free = await harness.Plugin.CheckAvailabilityAsync(Availability("free.am"), CancellationToken.None);
        var taken = await harness.Plugin.CheckAvailabilityAsync(Availability("taken.am"), CancellationToken.None);

        free.Value.Present().IsAvailable.Should().BeTrue();
        taken.Value.Present().IsAvailable.Should().BeFalse();
    }

    /// <summary>
    /// An available premium name is reported as not available with the reason premium and no price, because the check
    /// answer states no currency for its price; a name that is not valid carries the reason invalid; a plain taken name
    /// states no reason, because Name.am states none.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CheckAvailability_StatesTheReasonOnlyWhenNameAmStatesIt()
    {
        var harness = new NameAmHarness();
        harness.Server.PremiumNames.Add("gold.am");
        harness.Server.InvalidNames.Add("bad.am");
        harness.Server.AddDomain("taken.am");

        var premium = await harness.Plugin.CheckAvailabilityAsync(Availability("gold.am"), CancellationToken.None);
        var invalid = await harness.Plugin.CheckAvailabilityAsync(Availability("bad.am"), CancellationToken.None);
        var taken = await harness.Plugin.CheckAvailabilityAsync(Availability("taken.am"), CancellationToken.None);

        premium.Value.Present().IsAvailable.Should().BeFalse();
        premium.Value.Present().Reason.Should().Be(RegistrarAvailabilityReason.Premium);
        premium.Value.Present().PremiumPrice.Should().BeNull();
        invalid.Value.Present().IsAvailable.Should().BeFalse();
        invalid.Value.Present().Reason.Should().Be(RegistrarAvailabilityReason.InvalidName);
        taken.Value.Present().IsAvailable.Should().BeFalse();
        taken.Value.Present().Reason.Should().BeNull();
    }

    /// <summary>An availability answer that is neither a list nor a map throws instead of reporting the name taken.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CheckAvailability_WhenTheAnswerIsNeitherAListNorAMap_Throws()
    {
        var harness = new NameAmHarness();
        harness.Server.Script(HttpMethod.Post, "/client/domains/check", StubReply.Ok("\"none\""));

        var act = () => harness.Plugin.CheckAvailabilityAsync(Availability("free.am"), CancellationToken.None);

        await act.Should().ThrowExactlyAsync<NameAmUnexpectedReplyException>();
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

        var am = result.Value.Present().Should().ContainSingle().Which;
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

        await act.Should().ThrowExactlyAsync<NameAmUnexpectedReplyException>();
    }

    /// <summary>A purchase item is sent as one JSON list, as Name.am expects.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Purchase_IsSentAsAOneItemList()
    {
        var harness = new NameAmHarness();

        await harness.Plugin.RegisterAsync(NameAmSamples.Register(), CancellationToken.None);

        var body = harness.Server.Requests.Single(request => request.Path == PurchasePath).Json.Present();
        body.Should().BeOfType<JsonArray>().Which.Should().ContainSingle();
    }
}
