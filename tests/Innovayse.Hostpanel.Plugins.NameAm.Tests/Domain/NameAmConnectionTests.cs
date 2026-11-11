using Innovayse.Hostpanel.Plugins.NameAm.Domain;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Domain;

/// <summary>The rules for the account and the address a password may be sent to.</summary>
public sealed class NameAmConnectionTests
{
    /// <summary>A complete account with no saved address uses the public API.</summary>
    [Fact]
    public void Create_WithoutAnAddress_UsesThePublicApi()
    {
        var connection = NameAmConnection.Create(" reseller@example.test ", " secret ", null, true);

        var expected = new NameAmConnection(
            "reseller@example.test",
            "secret",
            NameAmConnection.DefaultApiUrl,
            true);
        connection.Should().Be(expected);
    }

    /// <summary>A saved https address is kept without its trailing slash.</summary>
    [Fact]
    public void Create_WithAnHttpsAddress_TrimsTheTrailingSlash()
    {
        var connection = NameAmConnection.Create("a@example.test", "secret", "https://api.name.am.test/v2/", false);

        connection!.ApiUrl.Should().Be("https://api.name.am.test/v2");
    }

    /// <summary>An account that is not complete cannot be used.</summary>
    /// <param name="email">The e-mail.</param>
    /// <param name="password">The password.</param>
    [Theory]
    [InlineData(null, "secret")]
    [InlineData("", "secret")]
    [InlineData("a@example.test", null)]
    [InlineData("a@example.test", "   ")]
    public void Create_WithAnIncompleteAccount_IsNull(string? email, string? password)
    {
        NameAmConnection.Create(email, password, null, false).Should().BeNull();
    }

    /// <summary>
    /// An address a password must not be sent to cannot be used: plain http, a relative address, embedded login, a
    /// query or a fragment.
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
        NameAmConnection.Create("a@example.test", "secret", address, false).Should().BeNull();
    }

    /// <summary>The printed form never shows the account or the password.</summary>
    [Fact]
    public void ToString_MasksTheAccountAndThePassword()
    {
        var text = new NameAmConnection("reseller@example.test", "secret-9", "https://api.name.am.test", false)
            .ToString();

        text.Should().NotContain("reseller").And.NotContain("secret-9").And.Contain("https://api.name.am.test");
    }
}
