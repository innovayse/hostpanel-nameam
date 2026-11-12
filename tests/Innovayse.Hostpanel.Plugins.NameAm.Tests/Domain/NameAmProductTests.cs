using Innovayse.Hostpanel.Plugins.NameAm.Domain;
using Innovayse.Hostpanel.Plugins.NameAm.Domain.Enums;
using Innovayse.Hostpanel.Plugins.NameAm.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Domain;

/// <summary>
/// Reading the prices of a product exactly, with no guess where Name.am states two prices for one term.
/// </summary>
public sealed class NameAmProductTests
{
    /// <summary>The name of a top level domain is written without a dot and in lower case.</summary>
    /// <param name="raw">The name as given.</param>
    /// <param name="expected">The normalized name.</param>
    [Theory]
    [InlineData("am", "am")]
    [InlineData(".AM", "am")]
    [InlineData(" .Com.Am ", "com.am")]
    [InlineData("", null)]
    [InlineData("...", null)]
    [InlineData(null, null)]
    public void NormalizeTld_WritesTheStoredForm(string? raw, string? expected)
    {
        NameAmProduct.NormalizeTld(raw).Should().Be(expected);
    }

    /// <summary>Prices are collected by kind and term without rounding.</summary>
    [Fact]
    public void ToPrices_CollectsTheExactPrices()
    {
        var product = new NameAmProduct("am",
        [
            new NameAmPlanPrice(NameAmPurchaseKind.Registration, 1, 5000.505m),
            new NameAmPlanPrice(NameAmPurchaseKind.Registration, 2, 9000m),
            new NameAmPlanPrice(NameAmPurchaseKind.Transfer, 1, 4000m),
            new NameAmPlanPrice(NameAmPurchaseKind.Renewal, 1, 4500m),
        ]);

        var prices = product.ToPrices().Present();

        prices.Tld.Should().Be("am");
        prices.Register.Should().Equal(new Dictionary<int, decimal> { [1] = 5000.505m, [2] = 9000m });
        prices.Transfer.Should().Equal(new Dictionary<int, decimal> { [1] = 4000m });
        prices.Renew.Should().Equal(new Dictionary<int, decimal> { [1] = 4500m });
    }

    /// <summary>A term stated twice with the same price counts once, and with different prices is left out.</summary>
    [Fact]
    public void ToPrices_LeavesOutATermWithConflictingPrices()
    {
        var product = new NameAmProduct("am",
        [
            new NameAmPlanPrice(NameAmPurchaseKind.Renewal, 1, 100m),
            new NameAmPlanPrice(NameAmPurchaseKind.Renewal, 1, 100.0m),
            new NameAmPlanPrice(NameAmPurchaseKind.Renewal, 2, 200m),
            new NameAmPlanPrice(NameAmPurchaseKind.Renewal, 2, 250m),
        ]);

        product.ToPrices().Present().Renew.Should().Equal(new Dictionary<int, decimal> { [1] = 100m });
    }

    /// <summary>A product with no plan has no prices.</summary>
    [Fact]
    public void ToPrices_WithoutPlans_IsNull()
    {
        new NameAmProduct("am", []).ToPrices().Should().BeNull();
    }
}
