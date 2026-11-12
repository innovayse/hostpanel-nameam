using System.Net;
using System.Net.Mime;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Fixtures;

/// <summary>
/// An in-process HTTP handler whose answer a test writes as a function, to play what the stand-in Name.am cannot: a
/// transport that fails with an exception, a call that never answers, a body that never ends or a redirect.
/// </summary>
public sealed class ScriptedHandler : HttpMessageHandler
{
    /// <summary>The function that answers a request.</summary>
    private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _script;

    /// <summary>Initializes a new instance of the <see cref="ScriptedHandler"/> class.</summary>
    /// <param name="script">The function that answers a request.</param>
    public ScriptedHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> script)
    {
        _script = script;
    }

    /// <summary>Gets the number of requests the handler received.</summary>
    public int Calls { get; private set; }

    /// <summary>Builds a JSON answer.</summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="body">The JSON body.</param>
    /// <returns>The answer.</returns>
    public static HttpResponseMessage Reply(HttpStatusCode status, string body)
    {
        return new HttpResponseMessage(status)
        {
            Content = new StringContent(body, Encoding.UTF8, MediaTypeNames.Application.Json),
        };
    }

    /// <summary>Builds a handler that answers the same JSON to every request.</summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="body">The JSON body.</param>
    /// <returns>The handler.</returns>
    public static ScriptedHandler Always(HttpStatusCode status, string body)
    {
        return new ScriptedHandler((_, _) => Task.FromResult(Reply(status, body)));
    }

    /// <summary>Builds a handler that never answers, until the request is cancelled.</summary>
    /// <returns>The handler.</returns>
    public static ScriptedHandler Silent()
    {
        return new ScriptedHandler(async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return Reply(HttpStatusCode.OK, "{}");
        });
    }

    /// <summary>Builds a handler that answers with a body read from a stream.</summary>
    /// <param name="stream">The stream of the body.</param>
    /// <returns>The handler.</returns>
    public static ScriptedHandler Streaming(Stream stream)
    {
        return new ScriptedHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StreamContent(stream),
        }));
    }

    /// <inheritdoc/>
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        Calls++;
        var response = await _script(request, cancellationToken);

        // A real transport tells the answer which request it answers, so the plugin can see where it came from.
        response.RequestMessage ??= request;
        return response;
    }
}
