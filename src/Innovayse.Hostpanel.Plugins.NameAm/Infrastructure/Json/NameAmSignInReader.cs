using System.Text.Json;

namespace Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Json;

/// <summary>Reads the answer to the sign in: the access token Name.am issues.</summary>
internal static class NameAmSignInReader
{
    /// <summary>The scheme word of an authorization header; Name.am returns the token with it in front.</summary>
    public const string BearerScheme = "Bearer";

    /// <summary>The member that holds the token.</summary>
    private const string TokenMember = "accessToken";

    /// <summary>Reads the access token.</summary>
    /// <param name="root">The root element of the answer.</param>
    /// <returns>
    /// The token without the scheme word, or <see langword="null"/> when the answer holds none, which is how Name.am
    /// answers an account it does not accept.
    /// </returns>
    public static string? ReadToken(JsonElement root)
    {
        var token = NameAmJson.ReadString(root, TokenMember);
        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        var prefix = BearerScheme + " ";
        var bare = token.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? token[prefix.Length..] : token;
        return string.IsNullOrWhiteSpace(bare) ? null : bare.Trim();
    }
}
