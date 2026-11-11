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
    /// <see langword="true"/> when Name.am says the name is available;
    /// <see langword="false"/> when it is taken or not offered.
    /// </returns>
    /// <exception cref="HttpRequestException">The request failed or Name.am answered an error status.</exception>
    /// <exception cref="InvalidOperationException">The answer was not the API of Name.am.</exception>
    Task<bool> CheckAvailabilityAsync(NameAmDomainName domain, CancellationToken ct);

    /// <summary>
    /// Looks a domain up in the list of the account, following the pages of the list until it is found or the last page
    /// is read. Read only.
    /// </summary>
    /// <param name="domainName">The fully qualified domain name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The domain, or <see langword="null"/> when the account does not hold it.</returns>
    /// <exception cref="HttpRequestException">The request failed or Name.am answered an error status.</exception>
    /// <exception cref="InvalidOperationException">
    /// The answer was not the API of Name.am, or the list never ended.
    /// </exception>
    Task<NameAmDomain?> FindDomainAsync(string domainName, CancellationToken ct);

    /// <summary>Buys an item. Only an answer that lists the purchased item counts as bought.</summary>
    /// <param name="purchase">The item.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>How Name.am answered.</returns>
    /// <exception cref="HttpRequestException">
    /// The request failed or Name.am answered an error status that does not settle the order, so it is not known
    /// whether anything was bought.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// The answer was not the API of Name.am, or was an answer that proves no purchase.
    /// </exception>
    Task<NameAmWriteOutcome> PurchaseAsync(NameAmPurchase purchase, CancellationToken ct);

    /// <summary>Changes one thing of a domain.</summary>
    /// <param name="domainName">The fully qualified domain name.</param>
    /// <param name="change">What to change.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>How Name.am answered.</returns>
    /// <exception cref="HttpRequestException">
    /// The request failed or Name.am answered an error status that does not settle the change.
    /// </exception>
    /// <exception cref="InvalidOperationException">The answer was not the API of Name.am.</exception>
    Task<NameAmWriteOutcome> UpdateDomainAsync(string domainName, NameAmDomainChange change, CancellationToken ct);

    /// <summary>Reads the authorization code of a domain. Read only.</summary>
    /// <param name="domainName">The fully qualified domain name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Whether the domain is held and the code Name.am gave for it.</returns>
    /// <exception cref="HttpRequestException">The request failed or Name.am answered an error status.</exception>
    /// <exception cref="InvalidOperationException">The answer was not the API of Name.am.</exception>
    Task<NameAmTransferCode> GetTransferCodeAsync(string domainName, CancellationToken ct);

    /// <summary>Reads the product list with the prices of every top level domain. Read only.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The products Name.am names.</returns>
    /// <exception cref="HttpRequestException">The request failed or Name.am answered an error status.</exception>
    /// <exception cref="InvalidOperationException">The answer was not the API of Name.am.</exception>
    Task<IReadOnlyList<NameAmProduct>> GetProductsAsync(CancellationToken ct);
}
