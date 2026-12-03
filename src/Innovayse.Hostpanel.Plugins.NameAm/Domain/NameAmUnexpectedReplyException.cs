using Innovayse.Hostpanel.Plugins.NameAm.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.NameAm.Domain;

/// <summary>
/// An answer of Name.am arrived but the plugin may not act on it: it is not the API, it is too long, it came from
/// another address, or it does not prove what the call needed. The plugin throws, because it does not know what
/// happened. The message is a fixed phrase for the kind, with the status number when there was one, and never repeats
/// anything Name.am said.
/// </summary>
public sealed class NameAmUnexpectedReplyException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="NameAmUnexpectedReplyException"/> class.</summary>
    /// <param name="kind">Why the answer cannot be acted on.</param>
    /// <param name="status">The HTTP status, or <see langword="null"/> when it does not matter.</param>
    public NameAmUnexpectedReplyException(NameAmUnexpectedKind kind, int? status = null)
        : base(Describe(kind, status))
    {
        Kind = kind;
        Status = status;
    }

    /// <summary>Gets why the answer cannot be acted on.</summary>
    public NameAmUnexpectedKind Kind { get; }

    /// <summary>Gets the HTTP status, or <see langword="null"/> when it does not matter.</summary>
    public int? Status { get; }

    /// <summary>Writes the message.</summary>
    /// <param name="kind">Why the answer cannot be acted on.</param>
    /// <param name="status">The status, or <see langword="null"/>.</param>
    /// <returns>The phrase of the kind, followed by the status when there is one.</returns>
    private static string Describe(NameAmUnexpectedKind kind, int? status)
    {
        var phrase = kind switch
        {
            NameAmUnexpectedKind.NotApi => "Name.am answered something that is not its API.",
            NameAmUnexpectedKind.TooLarge => "Name.am answered more than the plugin reads.",
            NameAmUnexpectedKind.WrongHost => "The answer did not come from the address of the API.",
            NameAmUnexpectedKind.UnexpectedStatus => "Name.am answered a status that settles nothing for this call.",
            NameAmUnexpectedKind.NoProofOfPurchase => "Name.am did not confirm the purchase.",
            NameAmUnexpectedKind.ListNeverEnds => "The domain list of Name.am did not end.",
            NameAmUnexpectedKind.UnreadableWhois => "Name.am gave no usable dates for the domain.",
            NameAmUnexpectedKind.UnreadableZone =>
                "The DNS zone holds a record that could not be read, so it was not rewritten.",
            NameAmUnexpectedKind.UnreadableDnssec =>
                "The domain lists a DNSSEC record that could not be read, so the set is not complete.",
            NameAmUnexpectedKind.AccessRefused => "Name.am refused the credential of the account for this call.",
            NameAmUnexpectedKind.SettingsNotApplied => "Name.am did not take the switches that came with the order.",
            NameAmUnexpectedKind.UnreadableBalance =>
                "The profile of the account states no balance the plugin can read.",
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "The kind is not known."),
        };

        return status is { } code ? $"{phrase} HTTP {code}." : phrase;
    }
}
