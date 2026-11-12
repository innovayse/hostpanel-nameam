using Innovayse.Hostpanel.Plugins.NameAm.Domain;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Domain;

/// <summary>What a connection prints: it never shows the account or the password.</summary>
public sealed class NameAmConnectionTests
{
    /// <summary>The printed form never shows the account or the password.</summary>
    [Fact]
    public void ToString_MasksTheAccountAndThePassword()
    {
        var text = new NameAmConnection("reseller@example.test", "secret-9", "https://api.name.am.test", false)
            .ToString();

        text.Should().NotContain("reseller").And.NotContain("secret-9").And.Contain("https://api.name.am.test");
    }
}
