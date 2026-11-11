using System.Globalization;
using System.Text.Json;
using Innovayse.Hostpanel.Plugins.NameAm.Domain;
using Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Wire;

namespace Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Json;

/// <summary>
/// Reads the product list of Name.am. A product, or a plan within it, that does not have the expected shape is skipped,
/// so one bad entry does not stop the rest from being priced. A term whose length cannot be read is skipped too:
/// guessing it would put a price on the wrong term.
/// </summary>
internal static class NameAmProductReader
{
    /// <summary>The member of a product that names its top level domain.</summary>
    private const string NameMember = "name";

    /// <summary>The member of a product that lists its plans.</summary>
    private const string PlansMember = "plans";

    /// <summary>Reads the whole list.</summary>
    /// <param name="root">The root element of the answer.</param>
    /// <returns>The products that name a top level domain and list their plans.</returns>
    /// <exception cref="InvalidOperationException">The answer is not a list.</exception>
    public static IReadOnlyList<NameAmProduct> Read(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidOperationException(NameAmJson.NotApi);
        }

        List<NameAmProduct> products = [];
        foreach (var element in root.EnumerateArray())
        {
            var product = ReadProduct(element);
            if (product is not null)
            {
                products.Add(product);
            }
        }

        return products;
    }

    /// <summary>Reads one product.</summary>
    /// <param name="element">The product.</param>
    /// <returns>The product, or <see langword="null"/> when it names no top level domain or lists no plans.</returns>
    private static NameAmProduct? ReadProduct(JsonElement element)
    {
        var tld = NameAmProduct.NormalizeTld(NameAmJson.ReadString(element, NameMember));

        // A product that is not an object has no name, so the member lookup below is only reached for an object.
        if (tld is null || !element.TryGetProperty(PlansMember, out var plans))
        {
            return null;
        }

        if (plans.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        List<NameAmPlanPrice> prices = [];
        foreach (var plan in plans.EnumerateArray())
        {
            var price = ReadPlan(plan);
            if (price is not null)
            {
                prices.Add(price);
            }
        }

        return new NameAmProduct(tld, prices);
    }

    /// <summary>Reads one plan.</summary>
    /// <param name="plan">The plan.</param>
    /// <returns>
    /// The price, or <see langword="null"/> when the behaviour, the term or the price is missing or unusable.
    /// </returns>
    private static NameAmPlanPrice? ReadPlan(JsonElement plan)
    {
        var kind = NameAmWireMapper.KindOfBehavior(NameAmJson.ReadString(plan, "behavior"));
        var years = NameAmJson.ReadInt(plan, "duration");
        var price = plan.ValueKind == JsonValueKind.Object && plan.TryGetProperty("currentPrice", out var priceElement)
            ? ReadPrice(priceElement)
            : null;

        if (kind is null || years is null || years < 1 || price is null || price < 0)
        {
            return null;
        }

        return new NameAmPlanPrice(kind.Value, years.Value, price.Value);
    }

    /// <summary>
    /// Reads a price that Name.am sends either as a JSON number or as
    /// a numeric string. The value is read exactly, never rounded.
    /// </summary>
    /// <param name="element">The price element.</param>
    /// <returns>The price, or <see langword="null"/> when it is neither a number nor a numeric string.</returns>
    private static decimal? ReadPrice(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Number && element.TryGetDecimal(out var number))
        {
            return number;
        }

        if (element.ValueKind == JsonValueKind.String
            && decimal.TryParse(element.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var text))
        {
            return text;
        }

        return null;
    }
}
