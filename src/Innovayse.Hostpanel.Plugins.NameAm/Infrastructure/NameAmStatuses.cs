using System.Net;
using Innovayse.Hostpanel.Plugins.NameAm.Domain.Enums;
using Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Enums;

namespace Innovayse.Hostpanel.Plugins.NameAm.Infrastructure;

/// <summary>The one place an HTTP status of Name.am is told what it means.</summary>
internal static class NameAmStatuses
{
    /// <summary>Classifies a status.</summary>
    /// <param name="status">The HTTP status.</param>
    /// <returns>
    /// The class. Only 400 and 422 are a refusal of the request; a wrong route (404, 405, 410, 415) is never taken for
    /// one.
    /// </returns>
    public static NameAmStatusClass Classify(HttpStatusCode status)
    {
        return status switch
        {
            >= HttpStatusCode.OK and < HttpStatusCode.MultipleChoices => NameAmStatusClass.Success,
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => NameAmStatusClass.AccessDenied,
            HttpStatusCode.PaymentRequired => NameAmStatusClass.PaymentRequired,
            HttpStatusCode.NotFound => NameAmStatusClass.NotFound,
            HttpStatusCode.Conflict => NameAmStatusClass.Conflict,
            HttpStatusCode.BadRequest or HttpStatusCode.UnprocessableEntity => NameAmStatusClass.Rejected,
            HttpStatusCode.TooManyRequests => NameAmStatusClass.RateLimited,
            HttpStatusCode.RequestTimeout => NameAmStatusClass.TimedOut,
            >= HttpStatusCode.InternalServerError => NameAmStatusClass.ServerError,
            _ => NameAmStatusClass.NotUnderstood,
        };
    }

    /// <summary>Tells why a class leaves the result of the call unknown.</summary>
    /// <param name="statusClass">The class of the status.</param>
    /// <returns>The kind, or <see langword="null"/> for a class that is an answer.</returns>
    public static NameAmUnavailableKind? UnavailableKind(NameAmStatusClass statusClass)
    {
        return statusClass switch
        {
            NameAmStatusClass.RateLimited => NameAmUnavailableKind.RateLimited,
            NameAmStatusClass.TimedOut => NameAmUnavailableKind.Timeout,
            NameAmStatusClass.ServerError => NameAmUnavailableKind.ServerError,
            NameAmStatusClass.Success
                or NameAmStatusClass.AccessDenied
                or NameAmStatusClass.PaymentRequired
                or NameAmStatusClass.NotFound
                or NameAmStatusClass.Conflict
                or NameAmStatusClass.Rejected
                or NameAmStatusClass.NotUnderstood => null,
            _ => throw new ArgumentOutOfRangeException(nameof(statusClass), statusClass, "The class is not known."),
        };
    }
}
