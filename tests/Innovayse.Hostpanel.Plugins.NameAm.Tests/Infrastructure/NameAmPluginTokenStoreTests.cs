using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.NameAm.Domain;
using Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Storage;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Infrastructure;

/// <summary>
/// The token store over the plugin data store of the host: a token is kept per connection, under a key that is allowed
/// by the store and does not carry the account.
/// </summary>
public sealed class NameAmPluginTokenStoreTests
{
    /// <summary>The prefix of the keys the store writes.</summary>
    private const string KeyPrefix = "nameam:token:";

    /// <summary>The token the tests keep. Invented.</summary>
    private const string Token = "kept-token-3307";

    /// <summary>Builds a connection with an invented account.</summary>
    /// <param name="email">The account e-mail.</param>
    /// <param name="apiUrl">The address of the API.</param>
    /// <param name="testMode">Whether the connection asks for test mode.</param>
    /// <returns>The connection.</returns>
    private static NameAmConnection Connect(
        string email = "reseller@example.test",
        string apiUrl = "https://api.name.am.test",
        bool testMode = false)
    {
        return new NameAmConnection(email, "stub-password-9041", apiUrl, testMode);
    }

    /// <summary>Lists the keys the store wrote.</summary>
    /// <param name="plugin">The plugin data store.</param>
    /// <returns>The keys.</returns>
    private static Task<IReadOnlyList<string>> KeysAsync(InMemoryPluginStore plugin)
    {
        return plugin.ListKeysAsync(string.Empty, PluginStoreLimits.MaxListLimit, CancellationToken.None);
    }

    /// <summary>A token that was saved is found again, and a connection with none keeps nothing.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SavedToken_IsFoundAgain()
    {
        var store = new NameAmPluginTokenStore(new InMemoryPluginStore());

        (await store.FindAsync(Connect(), CancellationToken.None)).Should().BeNull();
        await store.SaveAsync(Connect(), Token, CancellationToken.None);

        (await store.FindAsync(Connect(), CancellationToken.None)).Should().Be(Token);
    }

    /// <summary>Saving again replaces the token, and forgetting removes it.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SavingReplaces_AndForgettingRemoves()
    {
        var plugin = new InMemoryPluginStore();
        var store = new NameAmPluginTokenStore(plugin);

        await store.SaveAsync(Connect(), Token, CancellationToken.None);
        await store.SaveAsync(Connect(), "newer-token-4410", CancellationToken.None);
        (await store.FindAsync(Connect(), CancellationToken.None)).Should().Be("newer-token-4410");

        await store.ForgetAsync(Connect(), CancellationToken.None);

        (await store.FindAsync(Connect(), CancellationToken.None)).Should().BeNull();
        (await KeysAsync(plugin)).Should().BeEmpty();
    }

    /// <summary>
    /// A token is never offered for another connection: another account, another address and the test mode each keep
    /// their own.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task EveryConnection_KeepsItsOwnToken()
    {
        var store = new NameAmPluginTokenStore(new InMemoryPluginStore());
        await store.SaveAsync(Connect(), Token, CancellationToken.None);

        (await store.FindAsync(Connect("other@example.test"), CancellationToken.None)).Should().BeNull();
        (await store.FindAsync(Connect(apiUrl: "https://other.name.am.test"), CancellationToken.None)).Should().BeNull();
        (await store.FindAsync(Connect(testMode: true), CancellationToken.None)).Should().BeNull();
    }

    /// <summary>
    /// The key is one the host's store accepts and carries a digest, not the account: a key is not a secret place.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Key_IsAllowedByTheStore_AndCarriesNoAccount()
    {
        var plugin = new InMemoryPluginStore();
        var store = new NameAmPluginTokenStore(plugin);

        await store.SaveAsync(Connect(), Token, CancellationToken.None);

        var key = (await KeysAsync(plugin)).Should().ContainSingle().Which;
        key.Should().StartWith(KeyPrefix);
        key.Should().NotContain("reseller").And.NotContain("example");
        key.Length.Should().BeLessThanOrEqualTo(PluginStoreKeys.MaxLength);
        key.Should().MatchRegex("^[A-Za-z0-9.:_-]+$");
    }
}
