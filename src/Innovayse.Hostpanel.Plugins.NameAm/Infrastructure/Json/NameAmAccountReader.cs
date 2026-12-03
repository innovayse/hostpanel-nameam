using System.Text.Json;
using Innovayse.Hostpanel.Plugins.NameAm.Domain;

namespace Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Json;

/// <summary>Reads the profile of the account (<c>GET /client/user</c>).</summary>
internal static class NameAmAccountReader
{
    /// <summary>The length of an ISO 4217 currency code.</summary>
    private const int CurrencyCodeLength = 3;

    /// <summary>Reads the balance and the currency of the account.</summary>
    /// <param name="root">The root element of the answer.</param>
    /// <returns>
    /// The balance, or <see langword="null"/> when the answer has no balance that is a number of zero or more, or no
    /// currency that is a three letter code. Nothing is guessed: a balance without its currency, or a negative one, is
    /// not reported, because the host would read it as money the account can spend.
    /// </returns>
    public static NameAmBalance? ReadBalance(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty(NameAmMembers.Balance, out var member)
            || member.ValueKind != JsonValueKind.Number
            || !member.TryGetDecimal(out var amount)
            || amount < 0m)
        {
            return null;
        }

        var currency = NameAmJson.ReadString(root, NameAmMembers.Currency)?.Trim();
        if (currency is not { Length: CurrencyCodeLength } || !currency.All(char.IsAsciiLetter))
        {
            return null;
        }

        return new NameAmBalance(currency.ToUpperInvariant(), amount);
    }
}
