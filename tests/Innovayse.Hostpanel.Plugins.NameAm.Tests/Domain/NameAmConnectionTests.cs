using Innovayse.Hostpanel.Plugins.NameAm.Domain;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Domain;

/// <summary>What a connection prints, and when its credential is an API key.</summary>
public sealed class NameAmConnectionTests
{
    /// <summary>The printed form never shows the account or the credential.</summary>
    [Fact]
    public void ToString_MasksTheAccountAndTheCredential()
    {
        var text = new NameAmConnection("reseller@example.test", "secret-9", "https://api.name.am.test").ToString();

        text.Should().NotContain("reseller").And.NotContain("secret-9").And.Contain("https://api.name.am.test");
    }

    /// <summary>A credential that starts with the prefix of the keys of Name.am is an API key.</summary>
    [Fact]
    public void UsesApiKey_IsTrueOnlyForTheKeyPrefix()
    {
        var key = new NameAmConnection(string.Empty, "nk_live_abc", "https://api.name.am.test");
        var password = new NameAmConnection("reseller@example.test", "secret-9", "https://api.name.am.test");
        var lookalike = password with { Credential = "NK_LIVE_abc" };

        key.UsesApiKey.Should().BeTrue();
        password.UsesApiKey.Should().BeFalse();
        lookalike.UsesApiKey.Should().BeFalse("the prefix is compared exactly");
    }

    /// <summary>An API key is never printed, whatever the connection shows.</summary>
    [Fact]
    public void ToString_MasksAnApiKey()
    {
        var text = new NameAmConnection(string.Empty, "nk_live_abc", "https://api.name.am.test").ToString();

        text.Should().NotContain("nk_live_abc");
    }
}
