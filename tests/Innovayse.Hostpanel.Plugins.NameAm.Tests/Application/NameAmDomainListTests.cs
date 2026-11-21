using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.NameAm.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Application;

/// <summary>
/// The domain list of the account, against the stand-in Name.am: the pages walked by cursor, the end of the list, the
/// expiry that is carried and the cursors and accounts that are refused.
/// </summary>
public sealed class NameAmDomainListTests
{
    /// <summary>The cancellation token every call of these tests uses.</summary>
    private static readonly CancellationToken Ct = CancellationToken.None;

    /// <summary>Builds a listing of the sample account.</summary>
    /// <param name="cursor">The cursor, or <see langword="null"/> for the first page.</param>
    /// <returns>The context.</returns>
    private static RegistrarDomainListContext List(string? cursor)
    {
        return new RegistrarDomainListContext(NameAmSamples.Connection(), cursor);
    }

    /// <summary>Builds a harness whose account holds three domains and lists two on a page.</summary>
    /// <returns>The harness.</returns>
    private static NameAmHarness HarnessWithThreeDomains()
    {
        var harness = new NameAmHarness();
        harness.Server.AddDomain("one.am");
        harness.Server.AddDomain("two.am");
        harness.Server.AddDomain("three.am");
        harness.Server.PageSize = 2;
        return harness;
    }

    /// <summary>
    /// Walking the cursors from the start lists every domain once, with the number of the next page as the cursor and
    /// none on the last page.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ListDomains_WalkedByCursor_ListsEveryDomainOnce()
    {
        var harness = HarnessWithThreeDomains();

        var first = await harness.Plugin.ListDomainsAsync(List(null), Ct);
        var second = await harness.Plugin.ListDomainsAsync(List(first.Value.Present().NextCursor), Ct);

        first.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        first.Value.Present().NextCursor.Should().Be("2");
        first.Value.Present().Domains.Select(listed => listed.Domain.Name).Should().Equal("one.am", "two.am");
        second.Value.Present().NextCursor.Should().BeNull();
        second.Value.Present().Domains.Select(listed => listed.Domain.Name).Should().Equal("three.am");
    }

    /// <summary>A listed domain is referred to by its name, since Name.am has no id of its own, and carries its expiry.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ListDomains_CarriesTheNameAsTheReferenceAndTheExpiry()
    {
        var harness = HarnessWithThreeDomains();

        var result = await harness.Plugin.ListDomainsAsync(List(null), Ct);

        var listed = result.Value.Present().Domains[0];
        listed.Domain.RegistrarRef.Should().Be("one.am");
        listed.ExpiresAt.Should().Be(new DateTimeOffset(2027, 3, 15, 0, 0, 0, TimeSpan.Zero));
    }

    /// <summary>An account that holds no domain answers an empty first page and no cursor.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ListDomains_OfAnEmptyAccount_AnswersAnEmptyPage()
    {
        var harness = new NameAmHarness();

        var result = await harness.Plugin.ListDomainsAsync(List(null), Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        result.Value.Present().Domains.Should().BeEmpty();
        result.Value.Present().NextCursor.Should().BeNull();
    }

    /// <summary>A cursor that is not a positive whole number is refused without a request.</summary>
    /// <param name="cursor">The cursor.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("next")]
    [InlineData("1.5")]
    public async Task ListDomains_WithABadCursor_IsRefusedAndSendsNothing(string cursor)
    {
        var harness = HarnessWithThreeDomains();

        var result = await harness.Plugin.ListDomainsAsync(List(cursor), Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(RegistrarRefusalReason.Other);
        harness.Server.Requests.Should().BeEmpty();
    }

    /// <summary>An account that is not saved is refused as access denied and nothing is sent.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ListDomains_WithoutCredentials_IsAccessDenied()
    {
        var harness = HarnessWithThreeDomains();
        var context = new RegistrarDomainListContext(NameAmSamples.Account(null, null), null);

        var result = await harness.Plugin.ListDomainsAsync(context, Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(RegistrarRefusalReason.AccessDenied);
        harness.Server.Requests.Should().BeEmpty();
    }
}
