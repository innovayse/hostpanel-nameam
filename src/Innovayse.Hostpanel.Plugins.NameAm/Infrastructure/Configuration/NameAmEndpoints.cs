using Innovayse.Hostpanel.Plugins.NameAm.Domain;

namespace Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Configuration;

/// <summary>
/// The paths of the Name.am API and the way an address is put together. No address built here carries a secret.
/// </summary>
internal static class NameAmEndpoints
{
    /// <summary>The sign in.</summary>
    public const string Login = "/auth/login";

    /// <summary>The domain list of the account; a single domain is below it.</summary>
    public const string Domains = "/client/domains";

    /// <summary>The availability check of names.</summary>
    public const string DomainCheck = "/client/domains/check";

    /// <summary>The cart purchase.</summary>
    public const string Purchase = "/client/carts/purchase";

    /// <summary>The product list with the prices.</summary>
    public const string Products = "/client/products";

    /// <summary>The part of a domain's path that holds its authorization code.</summary>
    public const string TransferSuffix = "/transfer";

    /// <summary>The query parameter that selects a page of the domain list.</summary>
    public const string PageParameter = "page";

    /// <summary>The query parameter that puts a request in test mode.</summary>
    public const string TestModeQuery = "testmode=1";

    /// <summary>Builds the path of one domain, with the name escaped so nothing in it can change the path.</summary>
    /// <param name="domainName">The fully qualified domain name.</param>
    /// <returns>The path, for example <c>/client/domains/example.am</c>.</returns>
    /// <exception cref="ArgumentException"><paramref name="domainName"/> is empty or white space.</exception>
    public static string DomainPath(string domainName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(domainName);
        return $"{Domains}/{Uri.EscapeDataString(domainName)}";
    }

    /// <summary>
    /// Builds the absolute address of a request. In test mode every
    /// request, the sign in included, carries the test parameter.
    /// </summary>
    /// <param name="connection">The account and the address of the API.</param>
    /// <param name="pathAndQuery">The path, with its query when it has one.</param>
    /// <returns>The absolute address; it is never logged.</returns>
    public static string Url(NameAmConnection connection, string pathAndQuery)
    {
        var url = connection.ApiUrl + pathAndQuery;
        if (!connection.TestMode)
        {
            return url;
        }

        return url + (url.Contains('?') ? "&" : "?") + TestModeQuery;
    }
}
