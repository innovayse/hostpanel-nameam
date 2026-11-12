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
    /// <param name="expected">The expected class.</param>
    [Theory]
    [InlineData(HttpStatusCode.OK, NameAmStatusClass.Success)]
    [InlineData(HttpStatusCode.Created, NameAmStatusClass.Success)]
    [InlineData(HttpStatusCode.NoContent, NameAmStatusClass.Success)]
    [InlineData(HttpStatusCode.Unauthorized, NameAmStatusClass.AccessDenied)]
    [InlineData(HttpStatusCode.Forbidden, NameAmStatusClass.AccessDenied)]
    [InlineData(HttpStatusCode.PaymentRequired, NameAmStatusClass.PaymentRequired)]
    [InlineData(HttpStatusCode.NotFound, NameAmStatusClass.NotFound)]
    [InlineData(HttpStatusCode.Conflict, NameAmStatusClass.Conflict)]
    [InlineData(HttpStatusCode.BadRequest, NameAmStatusClass.Rejected)]
    [InlineData(HttpStatusCode.UnprocessableEntity, NameAmStatusClass.Rejected)]
    [InlineData(HttpStatusCode.TooManyRequests, NameAmStatusClass.RateLimited)]
    [InlineData(HttpStatusCode.RequestTimeout, NameAmStatusClass.TimedOut)]
    [InlineData(HttpStatusCode.InternalServerError, NameAmStatusClass.ServerError)]
    [InlineData(HttpStatusCode.BadGateway, NameAmStatusClass.ServerError)]
    [InlineData(HttpStatusCode.MethodNotAllowed, NameAmStatusClass.NotUnderstood)]
    [InlineData(HttpStatusCode.Gone, NameAmStatusClass.NotUnderstood)]
    [InlineData(HttpStatusCode.UnsupportedMediaType, NameAmStatusClass.NotUnderstood)]
    [InlineData(HttpStatusCode.NotAcceptable, NameAmStatusClass.NotUnderstood)]
    [InlineData(HttpStatusCode.MovedPermanently, NameAmStatusClass.NotUnderstood)]
    [InlineData(HttpStatusCode.Continue, NameAmStatusClass.NotUnderstood)]
    public void Classify_GivesEveryStatusItsClass(HttpStatusCode status, NameAmStatusClass expected)
    {
        NameAmStatuses.Classify(status).Should().Be(expected);
    }

    /// <summary>Only a rate limit, a request timeout and a server error leave the result of a call unknown.</summary>
    /// <param name="statusClass">The class.</param>
    /// <param name="expected">The expected kind, or <see langword="null"/> for a class that is an answer.</param>
    [Theory]
    [InlineData(NameAmStatusClass.RateLimited, NameAmUnavailableKind.RateLimited)]
    [InlineData(NameAmStatusClass.TimedOut, NameAmUnavailableKind.Timeout)]
    [InlineData(NameAmStatusClass.ServerError, NameAmUnavailableKind.ServerError)]
    [InlineData(NameAmStatusClass.Success, null)]
    [InlineData(NameAmStatusClass.AccessDenied, null)]
    [InlineData(NameAmStatusClass.PaymentRequired, null)]
    [InlineData(NameAmStatusClass.NotFound, null)]
    [InlineData(NameAmStatusClass.Conflict, null)]
    [InlineData(NameAmStatusClass.Rejected, null)]
    [InlineData(NameAmStatusClass.NotUnderstood, null)]
    public void UnavailableKind_NamesOnlyTheClassesThatLeaveTheResultUnknown(
        NameAmStatusClass statusClass,
        NameAmUnavailableKind? expected)
    {
        NameAmStatuses.UnavailableKind(statusClass).Should().Be(expected);
    }

    /// <summary>A class the classifier does not know is a fault, not an answer.</summary>
    [Fact]
    public void UnavailableKind_WithAnUnknownClass_Throws()
    {
        var act = () => NameAmStatuses.UnavailableKind((NameAmStatusClass)99);

        act.Should().ThrowExactly<ArgumentOutOfRangeException>();
    }
}
