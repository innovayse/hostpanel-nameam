using Innovayse.Hostpanel.Plugins.NameAm.Domain;
using Innovayse.Hostpanel.Plugins.NameAm.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.NameAm.Application.Interfaces;

/// <summary>
/// One signed in session with Name.am: the requests of a single operation. An answer that settles the matter (a
/// refusal, a domain that is not held) is a typed value. An exception means the outcome is not known: the request
/// failed, Name.am answered an error status that settles nothing, or the answer was not the API of Name.am.
/// </summary>
public interface INameAmSession
{
    /// <summary>Asks whether a domain name can be registered. Read only.</summary>
    /// <param name="domain">The name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// What Name.am says about the name: available or not, premium or not, valid or not. A name the answer does not
    /// mention is not available.
    /// </returns>
    /// <exception cref="NameAmUnavailableException">Name.am gave no answer the plugin can use.</exception>
    /// <exception cref="NameAmUnexpectedReplyException">The answer is not the API or proves nothing.</exception>
    Task<NameAmAvailability> CheckAvailabilityAsync(NameAmDomainName domain, CancellationToken ct);

    /// <summary>
    /// Looks a domain up in the list of the account, following the pages of the list until it is found or the last page
    /// is read. Read only.
    /// </summary>
    /// <param name="domain">The domain name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The domain, or <see langword="null"/> when the account does not hold it.</returns>
    /// <exception cref="NameAmUnavailableException">Name.am gave no answer the plugin can use.</exception>
    /// <exception cref="NameAmUnexpectedReplyException">The answer is not the API or proves nothing.</exception>
    Task<NameAmDomain?> FindDomainAsync(NameAmDomainName domain, CancellationToken ct);

    /// <summary>Reads one page of the domain list of the account. Read only.</summary>
    /// <param name="page">The number of the page, starting at 1.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The domains the page names, and whether another page follows.</returns>
    /// <exception cref="NameAmUnavailableException">Name.am gave no answer the plugin can use.</exception>
    /// <exception cref="NameAmUnexpectedReplyException">The answer is not the API or proves nothing.</exception>
    Task<NameAmDomainPage> ListDomainsPageAsync(int page, CancellationToken ct);

    /// <summary>Buys an item. Only an answer that lists the purchased item counts as bought.</summary>
    /// <param name="purchase">The item.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>How Name.am answered.</returns>
    /// <exception cref="NameAmUnavailableException">Name.am gave no answer the plugin can use.</exception>
    /// <exception cref="NameAmUnexpectedReplyException">The answer is not the API or proves nothing.</exception>
    Task<NameAmWriteOutcome> PurchaseAsync(NameAmPurchase purchase, CancellationToken ct);

    /// <summary>Changes one thing of a domain.</summary>
    /// <param name="domain">The domain name.</param>
    /// <param name="change">What to change.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>How Name.am answered.</returns>
    /// <exception cref="NameAmUnavailableException">Name.am gave no answer the plugin can use.</exception>
    /// <exception cref="NameAmUnexpectedReplyException">The answer is not the API or proves nothing.</exception>
    Task<NameAmWriteOutcome> UpdateDomainAsync(NameAmDomainName domain, NameAmDomainChange change, CancellationToken ct);

    /// <summary>Reads the authorization code of a domain. Read only.</summary>
    /// <param name="domain">The domain name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Whether the domain is held and the code Name.am gave for it.</returns>
    /// <exception cref="NameAmUnavailableException">Name.am gave no answer the plugin can use.</exception>
    /// <exception cref="NameAmUnexpectedReplyException">The answer is not the API or proves nothing.</exception>
    Task<NameAmTransferCode> GetTransferCodeAsync(NameAmDomainName domain, CancellationToken ct);

    /// <summary>Reads the balance of the account from its profile. Read only.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The balance and its currency.</returns>
    /// <exception cref="NameAmUnavailableException">Name.am gave no answer the plugin can use.</exception>
    /// <exception cref="NameAmUnexpectedReplyException">The answer is not the API, or states no balance the plugin can read.</exception>
    Task<NameAmBalance> GetBalanceAsync(CancellationToken ct);

    /// <summary>Reads the product list with the prices of every top level domain. Read only.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The products Name.am names.</returns>
    /// <exception cref="NameAmUnavailableException">Name.am gave no answer the plugin can use.</exception>
    /// <exception cref="NameAmUnexpectedReplyException">The answer is not the API or proves nothing.</exception>
    Task<IReadOnlyList<NameAmProduct>> GetProductsAsync(CancellationToken ct);
}
