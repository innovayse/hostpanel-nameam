using Innovayse.Hostpanel.Plugins.NameAm.Application;
using Innovayse.Hostpanel.Plugins.NameAm.Domain;
using Innovayse.Hostpanel.Plugins.NameAm.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Application;

/// <summary>The rules for the account and the address a credential may be sent to.</summary>
public sealed class NameAmConnectionFactoryTests
{
    /// <summary>A complete account with no saved address uses the public API.</summary>
    [Fact]
    public void Create_WithoutAnAddress_UsesThePublicApi()
    {
        var connection = NameAmConnectionFactory.Create(" reseller@example.test ", " secret ", null);

        var expected = new NameAmConnection("reseller@example.test", "secret", NameAmConnectionFactory.DefaultApiUrl);
        connection.Should().Be(expected);
        connection.Present().UsesApiKey.Should().BeFalse();
    }

    /// <summary>A saved https address is kept without its trailing slash.</summary>
    [Fact]
    public void Create_WithAnHttpsAddress_TrimsTheTrailingSlash()
    {
        var address = "https://api.name.am.test/v2/";

        var connection = NameAmConnectionFactory.Create("a@example.test", "secret", address);

        connection.Present().ApiUrl.Should().Be("https://api.name.am.test/v2");
    }

    /// <summary>A password without an e-mail, and an e-mail without a credential, cannot be used.</summary>
    /// <param name="email">The e-mail.</param>
    /// <param name="credential">The password.</param>
    [Theory]
    [InlineData(null, "secret")]
    [InlineData("", "secret")]
    [InlineData("   ", "secret")]
    [InlineData("a@example.test", null)]
    [InlineData("a@example.test", "   ")]
    public void Create_WithAnIncompleteAccount_IsNull(string? email, string? credential)
    {
        NameAmConnectionFactory.Create(email, credential, null).Should().BeNull();
    }

    /// <summary>
    /// An API key stands for the whole account: it is used with no e-mail, and an e-mail saved beside it is ignored.
    /// </summary>
    /// <param name="email">The saved e-mail, which a key does not need.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("a@example.test")]
    public void Create_WithAnApiKey_NeedsNoEmail(string? email)
    {
        var connection = NameAmConnectionFactory.Create(email, " nk_live_abc ", null);

        var expected = new NameAmConnection(string.Empty, "nk_live_abc", NameAmConnectionFactory.DefaultApiUrl);
        connection.Should().Be(expected);
        connection.Present().UsesApiKey.Should().BeTrue();
    }

    /// <summary>
    /// An address a credential must not be sent to cannot be used, a key included: plain http, a relative address,
    /// embedded login, a query or a fragment.
    /// </summary>
    /// <param name="address">The address.</param>
    [Theory]
    [InlineData("http://api.name.am.test")]
    [InlineData("api.name.am.test")]
    [InlineData("https://user:pass@api.name.am.test")]
    [InlineData("https://api.name.am.test/?a=1")]
    [InlineData("https://api.name.am.test/#x")]
    [InlineData("ftp://api.name.am.test")]
    public void Create_WithAnUnsafeAddress_IsNull(string address)
    {
        NameAmConnectionFactory.Create("a@example.test", "secret", address).Should().BeNull();
        NameAmConnectionFactory.Create(null, "nk_live_abc", address).Should().BeNull();
    }
}
