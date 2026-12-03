using Innovayse.Hostpanel.Plugins.NameAm.Domain;
using Innovayse.Hostpanel.Plugins.NameAm.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Domain;

/// <summary>
/// The two typed failures of Name.am: each kind has its own fixed phrase, the status number is the only detail, and a
/// kind that does not exist is a fault.
/// </summary>
public sealed class NameAmFailureExceptionTests
{
    /// <summary>Every kind of unavailable failure has a fixed phrase, and a status is appended as a number.</summary>
    /// <param name="kind">The kind.</param>
    /// <param name="status">The status, or <see langword="null"/>.</param>
    /// <param name="expected">The expected message.</param>
    [Theory]
    [InlineData(NameAmUnavailableKind.RateLimited, 429, "Name.am limited the rate of the calls. HTTP 429.")]
    [InlineData(NameAmUnavailableKind.ServerError, 502, "Name.am failed to serve the call. HTTP 502.")]
    [InlineData(NameAmUnavailableKind.Timeout, null, "Name.am did not answer in time.")]
    [InlineData(NameAmUnavailableKind.Unreachable, null, "Name.am could not be reached.")]
    public void Unavailable_HasAFixedPhrasePerKind(NameAmUnavailableKind kind, int? status, string expected)
    {
        var exception = new NameAmUnavailableException(kind, status);

        exception.Message.Should().Be(expected);
        exception.Kind.Should().Be(kind);
        exception.Status.Should().Be(status);
        exception.InnerException.Should().BeNull();
    }

    /// <summary>Every kind of unexpected answer has a fixed phrase, and a status is appended as a number.</summary>
    /// <param name="kind">The kind.</param>
    [Theory]
    [InlineData(NameAmUnexpectedKind.NotApi)]
    [InlineData(NameAmUnexpectedKind.TooLarge)]
    [InlineData(NameAmUnexpectedKind.WrongHost)]
    [InlineData(NameAmUnexpectedKind.UnexpectedStatus)]
    [InlineData(NameAmUnexpectedKind.NoProofOfPurchase)]
    [InlineData(NameAmUnexpectedKind.ListNeverEnds)]
    [InlineData(NameAmUnexpectedKind.UnreadableWhois)]
    [InlineData(NameAmUnexpectedKind.UnreadableZone)]
    [InlineData(NameAmUnexpectedKind.UnreadableDnssec)]
    [InlineData(NameAmUnexpectedKind.AccessRefused)]
    [InlineData(NameAmUnexpectedKind.SettingsNotApplied)]
    [InlineData(NameAmUnexpectedKind.UnreadableBalance)]
    public void Unexpected_HasAFixedPhrasePerKind(NameAmUnexpectedKind kind)
    {
        var plain = new NameAmUnexpectedReplyException(kind);
        var withStatus = new NameAmUnexpectedReplyException(kind, 405);

        plain.Message.Should().NotBeNullOrWhiteSpace().And.NotContain("HTTP");
        withStatus.Message.Should().Be($"{plain.Message} HTTP 405.");
        withStatus.Kind.Should().Be(kind);
        withStatus.Status.Should().Be(405);
    }

    /// <summary>A kind that does not exist is a fault of the plugin, not a message.</summary>
    [Fact]
    public void AKindThatDoesNotExist_Throws()
    {
        var unavailable = () => new NameAmUnavailableException((NameAmUnavailableKind)99);
        var unexpected = () => new NameAmUnexpectedReplyException((NameAmUnexpectedKind)99);

        unavailable.Should().ThrowExactly<ArgumentOutOfRangeException>();
        unexpected.Should().ThrowExactly<ArgumentOutOfRangeException>();
    }
}
