using System.Text.Json;
using Innovayse.Hostpanel.Plugins.NameAm.Domain;
using Innovayse.Hostpanel.Plugins.NameAm.Domain.Enums;
using Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Json;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Infrastructure;

/// <summary>
/// Reading the product list: an entry or a plan that does not have the expected shape is skipped, so one bad entry does
/// not stop the rest from being priced, and a price is read exactly.
/// </summary>
public sealed class NameAmProductReaderTests
{
    /// <summary>Reads a sample list.</summary>
    /// <param name="json">The JSON text.</param>
    /// <returns>The products the reader finds.</returns>
    private static IReadOnlyList<NameAmProduct> Read(string json)
    {
        using var document = JsonDocument.Parse(json);
        return NameAmProductReader.Read(document.RootElement);
    }

    /// <summary>A product names its top level domain without a dot and in lower case, with its priced plans.</summary>
    [Fact]
    public void Read_ReadsTheNameAndThePlans()
    {
        var products = Read("""
            [{"name":".AM","plans":[
              {"behavior":"register","duration":1,"currentPrice":4000},
              {"behavior":"renew","duration":2,"currentPrice":"7500.50"},
              {"behavior":"transfer","duration":1,"currentPrice":4000}]}]
            """);

        var product = products.Should().ContainSingle().Which;
        product.Tld.Should().Be("am");
        product.Plans.Should().Equal(
            new NameAmPlanPrice(NameAmPurchaseKind.Registration, 1, 4000m),
            new NameAmPlanPrice(NameAmPurchaseKind.Renewal, 2, 7500.50m),
            new NameAmPlanPrice(NameAmPurchaseKind.Transfer, 1, 4000m));
    }

    /// <summary>A plan with an unknown behaviour, a missing or bad term, or an unusable price is skipped.</summary>
    [Fact]
    public void Read_SkipsAPlanThatCannotBeRead()
    {
        var products = Read("""
            [{"name":"am","plans":[
              {"behavior":"restore","duration":1,"currentPrice":10},
              {"behavior":"register","currentPrice":10},
              {"behavior":"register","duration":0,"currentPrice":10},
              {"behavior":"register","duration":1,"currentPrice":-1},
              {"behavior":"register","duration":1,"currentPrice":"free"},
              {"behavior":"register","duration":1},
              "not a plan",
              {"behavior":"register","duration":3,"currentPrice":12}]}]
            """);

        products.Should().ContainSingle().Which.Plans.Should().Equal(
            new NameAmPlanPrice(NameAmPurchaseKind.Registration, 3, 12m));
    }

    /// <summary>A product with no name, no plan list or a plan list that is not a list is skipped.</summary>
    [Fact]
    public void Read_SkipsAProductThatCannotBeRead()
    {
        var products = Read("""
            [{"plans":[]},{"name":" ","plans":[]},{"name":"com"},{"name":"org","plans":{}},"text",
             {"name":"net","plans":[]}]
            """);

        products.Should().ContainSingle().Which.Tld.Should().Be("net");
    }

    /// <summary>An answer that is not a list throws, so it is never read as an empty price list.</summary>
    [Fact]
    public void Read_WithAnAnswerThatIsNotAList_Throws()
    {
        using var document = JsonDocument.Parse("""{"docs":[]}""");

        var act = () => NameAmProductReader.Read(document.RootElement);

        act.Should().ThrowExactly<NameAmUnexpectedReplyException>().Which.Kind.Should().Be(NameAmUnexpectedKind.NotApi);
    }
}
