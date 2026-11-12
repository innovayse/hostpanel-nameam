using System.Net;
using Innovayse.Hostpanel.Plugins.NameAm.Domain.Enums;
using Innovayse.Hostpanel.Plugins.NameAm.Infrastructure;
using Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Enums;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Infrastructure;

/// <summary>
/// The one classifier of the statuses of Name.am: what every status means, and which classes leave the result of a call
/// unknown.
/// </summary>
public sealed class NameAmStatusesTests
{
    /// <summary>
    /// Every status the plugin tells apart has its class: 401 and 403 are one refusal of the right, only 400 and 422
    /// refuse the request, and a wrong route (405, 410, 415) is never taken for a refusal.
    /// </summary>
    /// <param name="status">The status.</param>
    /// <param name="expected">The name of the expected class.</param>
    [Theory]
    [InlineData(HttpStatusCode.OK, nameof(NameAmStatusClass.Success))]
    [InlineData(HttpStatusCode.Created, nameof(NameAmStatusClass.Success))]
    [InlineData(HttpStatusCode.NoContent, nameof(NameAmStatusClass.Success))]
    [InlineData(HttpStatusCode.Unauthorized, nameof(NameAmStatusClass.AccessDenied))]
    [InlineData(HttpStatusCode.Forbidden, nameof(NameAmStatusClass.AccessDenied))]
    [InlineData(HttpStatusCode.PaymentRequired, nameof(NameAmStatusClass.PaymentRequired))]
    [InlineData(HttpStatusCode.NotFound, nameof(NameAmStatusClass.NotFound))]
    [InlineData(HttpStatusCode.Conflict, nameof(NameAmStatusClass.Conflict))]
    [InlineData(HttpStatusCode.BadRequest, nameof(NameAmStatusClass.Rejected))]
    [InlineData(HttpStatusCode.UnprocessableEntity, nameof(NameAmStatusClass.Rejected))]
    [InlineData(HttpStatusCode.TooManyRequests, nameof(NameAmStatusClass.RateLimited))]
    [InlineData(HttpStatusCode.RequestTimeout, nameof(NameAmStatusClass.TimedOut))]
    [InlineData(HttpStatusCode.InternalServerError, nameof(NameAmStatusClass.ServerError))]
    [InlineData(HttpStatusCode.BadGateway, nameof(NameAmStatusClass.ServerError))]
    [InlineData(HttpStatusCode.MethodNotAllowed, nameof(NameAmStatusClass.NotUnderstood))]
    [InlineData(HttpStatusCode.Gone, nameof(NameAmStatusClass.NotUnderstood))]
    [InlineData(HttpStatusCode.UnsupportedMediaType, nameof(NameAmStatusClass.NotUnderstood))]
    [InlineData(HttpStatusCode.NotAcceptable, nameof(NameAmStatusClass.NotUnderstood))]
    [InlineData(HttpStatusCode.MovedPermanently, nameof(NameAmStatusClass.NotUnderstood))]
    [InlineData(HttpStatusCode.Continue, nameof(NameAmStatusClass.NotUnderstood))]
    public void Classify_GivesEveryStatusItsClass(HttpStatusCode status, string expected)
    {
        NameAmStatuses.Classify(status).Should().Be(Enum.Parse<NameAmStatusClass>(expected));
    }

    /// <summary>Only a rate limit, a request timeout and a server error leave the result of a call unknown.</summary>
    /// <param name="statusClass">The name of the class.</param>
    /// <param name="expected">The expected kind, or <see langword="null"/> for a class that is an answer.</param>
    [Theory]
    [InlineData(nameof(NameAmStatusClass.RateLimited), NameAmUnavailableKind.RateLimited)]
    [InlineData(nameof(NameAmStatusClass.TimedOut), NameAmUnavailableKind.Timeout)]
    [InlineData(nameof(NameAmStatusClass.ServerError), NameAmUnavailableKind.ServerError)]
    [InlineData(nameof(NameAmStatusClass.Success), null)]
    [InlineData(nameof(NameAmStatusClass.AccessDenied), null)]
    [InlineData(nameof(NameAmStatusClass.PaymentRequired), null)]
    [InlineData(nameof(NameAmStatusClass.NotFound), null)]
    [InlineData(nameof(NameAmStatusClass.Conflict), null)]
    [InlineData(nameof(NameAmStatusClass.Rejected), null)]
    [InlineData(nameof(NameAmStatusClass.NotUnderstood), null)]
    public void UnavailableKind_NamesOnlyTheClassesThatLeaveTheResultUnknown(
        string statusClass,
        NameAmUnavailableKind? expected)
    {
        NameAmStatuses.UnavailableKind(Enum.Parse<NameAmStatusClass>(statusClass)).Should().Be(expected);
    }

    /// <summary>A class the classifier does not know is a fault, not an answer.</summary>
    [Fact]
    public void UnavailableKind_WithAnUnknownClass_Throws()
    {
        var act = () => NameAmStatuses.UnavailableKind((NameAmStatusClass)99);

        act.Should().ThrowExactly<ArgumentOutOfRangeException>();
    }
}
