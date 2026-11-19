using System.Security.Cryptography;
using System.Text;
using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.NameAm.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.NameAm.Domain;

namespace Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Storage;

/// <summary>
/// The token store over the plugin data store of the host (<see cref="IPluginStore"/>): one key per connection, so a
/// restart and every instance of the host share the token one of them obtained.
/// </summary>
/// <remarks>
/// The key carries a digest of the address, the account and the test mode, never the account itself, because a key is
/// not a secret place. The token is the value and is never logged. The host keeps the plugin data until the plugin's
/// data is purged.
/// </remarks>
internal sealed class NameAmPluginTokenStore : INameAmTokenStore
{
    /// <summary>The prefix of every key the store writes; the rest is the digest of the connection.</summary>
    private const string KeyPrefix = "nameam:token:";

    /// <summary>The host's plugin-wide store.</summary>
    private readonly IPluginStore _store;

    /// <summary>Initializes a new instance of the <see cref="NameAmPluginTokenStore"/> class.</summary>
    /// <param name="store">The plugin-wide data store of the host.</param>
    public NameAmPluginTokenStore(IPluginStore store)
    {
        _store = store;
    }

    /// <inheritdoc/>
    public Task<string?> FindAsync(NameAmConnection connection, CancellationToken ct)
    {
        return _store.GetAsync(KeyFor(connection), ct);
    }

    /// <inheritdoc/>
    public Task SaveAsync(NameAmConnection connection, string token, CancellationToken ct)
    {
        return _store.SetAsync(KeyFor(connection), token, ct);
    }

    /// <inheritdoc/>
    public async Task ForgetAsync(NameAmConnection connection, CancellationToken ct)
    {
        await _store.RemoveAsync(KeyFor(connection), ct);
    }

    /// <summary>Builds the key of a connection: the digest of its address, account and test mode.</summary>
    /// <param name="connection">The connection.</param>
    /// <returns>The key, within the characters and the length the store allows.</returns>
    private static string KeyFor(NameAmConnection connection)
    {
        var identity = $"{connection.ApiUrl}|{connection.Email}|{connection.TestMode}";
        var digest = SHA256.HashData(Encoding.UTF8.GetBytes(identity));
        return KeyPrefix + Convert.ToHexString(digest).ToLowerInvariant();
    }
}
