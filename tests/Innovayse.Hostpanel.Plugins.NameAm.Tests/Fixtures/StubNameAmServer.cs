using System.Globalization;
using System.Net;
using System.Net.Mime;
using System.Text;
using System.Text.Json.Nodes;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Fixtures;

/// <summary>
/// The stand-in for Name.am, at the HTTP boundary and nowhere else: it keeps the domains of an invented account,
/// applies the purchases and changes it receives and lists them back, so a repeat of a call meets the state the first
/// one left, as it does at the real service. A path and method can also be scripted to answer something fixed, to play
/// a failure. Every request is recorded.
/// </summary>
public sealed class StubNameAmServer : HttpMessageHandler
{
    /// <summary>The account e-mail the stand-in accepts. Invented.</summary>
    public const string Email = "reseller@example.test";

    /// <summary>The account password the stand-in accepts. Invented.</summary>
    public const string Password = "stub-password-9041";

    /// <summary>The access token the stand-in issues. Invented.</summary>
    public const string Token = "stub-token-7313";

    /// <summary>The API key the stand-in accepts as the bearer of any request, with no sign in. Invented.</summary>
    public const string ApiKey = "nk_live_stub-key-6027";

    /// <summary>The path of the domains below which a single domain lives.</summary>
    private const string DomainsPrefix = "/client/domains/";

    /// <summary>The scripted replies by method and path.</summary>
    private readonly Dictionary<string, Queue<StubReply>> _scripts = new(StringComparer.Ordinal);

    /// <summary>The requests received, in order.</summary>
    private readonly List<RecordedRequest> _requests = [];

    /// <summary>Gets the domains the account holds.</summary>
    public List<StubDomain> Domains { get; } = [];

    /// <summary>Gets the purchase items received, in order.</summary>
    public List<JsonNode> Purchases { get; } = [];

    /// <summary>Gets or sets how many domains one page of the list holds.</summary>
    public int PageSize { get; set; } = 100;

    /// <summary>Gets the names the availability check marks as premium.</summary>
    public HashSet<string> PremiumNames { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets the names the availability check marks as not valid.</summary>
    public HashSet<string> InvalidNames { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Gets or sets a value indicating whether the availability check answers a map keyed by the name, as the
    /// documentation of Name.am shows, instead of a list.
    /// </summary>
    public bool CheckAnswersAMap { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether a domain that is still pending refuses every change with 404, as a
    /// domain that is not in the account yet does, until it is made active.
    /// </summary>
    public bool PendingDomainsRefuseChanges { get; set; }

    /// <summary>Gets or sets the balance the profile of the account states, or <see langword="null"/> for none.</summary>
    public decimal? Balance { get; set; } = 125000m;

    /// <summary>Gets or sets the currency the profile of the account states, or <see langword="null"/> for none.</summary>
    public string? Currency { get; set; } = "AMD";

    /// <summary>Gets or sets the body of the product list.</summary>
    public string ProductsJson { get; set; } = "[]";

    /// <summary>Gets the requests received, in order.</summary>
    public IReadOnlyList<RecordedRequest> Requests => _requests;

    /// <summary>
    /// Scripts the replies for a method and path, replacing an earlier script for them. The last reply repeats.
    /// </summary>
    /// <param name="method">The HTTP method.</param>
    /// <param name="path">The path, with escapes kept.</param>
    /// <param name="replies">The replies in order.</param>
    public void Script(HttpMethod method, string path, params StubReply[] replies)
    {
        _scripts[Key(method.Method, path)] = new Queue<StubReply>(replies);
    }

    /// <summary>Adds a domain the account holds.</summary>
    /// <param name="name">The whole name.</param>
    /// <returns>The domain, which the caller may change.</returns>
    public StubDomain AddDomain(string name)
    {
        var dot = name.IndexOf('.', StringComparison.Ordinal);
        var domain = new StubDomain { Label = name[..dot], Tld = name[(dot + 1)..] };
        Domains.Add(domain);
        return domain;
    }

    /// <summary>Finds a domain the account holds.</summary>
    /// <param name="name">The whole name.</param>
    /// <returns>The domain, or <see langword="null"/>.</returns>
    public StubDomain? Find(string name)
    {
        return Domains.FirstOrDefault(domain => string.Equals(domain.Name, name, StringComparison.OrdinalIgnoreCase));
    }

    /// <inheritdoc/>
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
        var uri = request.RequestUri ?? throw new InvalidOperationException("The request has no address.");
        var method = request.Method.Method;
        var authorization = request.Headers.Authorization?.ToString();
        _requests.Add(new RecordedRequest(method, uri.AbsoluteUri, uri.AbsolutePath, uri.Query, body, authorization));

        HttpResponseMessage response;
        if (_scripts.TryGetValue(Key(method, uri.AbsolutePath), out var queue))
        {
            var reply = queue.Count > 1 ? queue.Dequeue() : queue.Peek();
            if (reply.Unreachable)
            {
                throw new HttpRequestException("The stand-in server is down.");
            }

            response = Respond(reply.Status, reply.Body, reply.MediaType);
        }
        else
        {
            response = Handle(method, uri.AbsolutePath, uri.Query, body, authorization);
        }

        // A real transport tells the answer which request it answers; the plugin checks that the address is its own.
        response.RequestMessage ??= request;
        return response;
    }

    /// <summary>Builds the key a script is stored under.</summary>
    /// <param name="method">The HTTP method.</param>
    /// <param name="path">The path.</param>
    /// <returns>The key.</returns>
    private static string Key(string method, string path)
    {
        return $"{method} {path}";
    }

    /// <summary>Builds a response.</summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="body">The body.</param>
    /// <param name="mediaType">The content type.</param>
    /// <returns>The response.</returns>
    private static HttpResponseMessage Respond(HttpStatusCode status, string body, string mediaType)
    {
        return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, mediaType) };
    }

    /// <summary>Builds a JSON response.</summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="body">The JSON body.</param>
    /// <returns>The response.</returns>
    private static HttpResponseMessage Json(HttpStatusCode status, JsonNode body)
    {
        return Respond(status, body.ToJsonString(), MediaTypeNames.Application.Json);
    }

    /// <summary>Answers a request the way the service does, from the state it holds.</summary>
    /// <param name="method">The HTTP method.</param>
    /// <param name="path">The path.</param>
    /// <param name="query">The query, with its question mark, or empty.</param>
    /// <param name="body">The body.</param>
    /// <param name="authorization">The authorization header.</param>
    /// <returns>The response.</returns>
    private HttpResponseMessage Handle(string method, string path, string query, string body, string? authorization)
    {
        if (method == "POST" && path == "/auth/login")
        {
            return Login(body);
        }

        if (authorization != $"Bearer {Token}" && authorization != $"Bearer {ApiKey}")
        {
            return Json(HttpStatusCode.Unauthorized, new JsonObject { ["message"] = "Unauthorized" });
        }

        if (method == "GET" && path == "/client/user")
        {
            var profile = new JsonObject { ["email"] = Email };
            if (Balance is { } balance)
            {
                profile["balance"] = balance;
            }

            if (Currency is not null)
            {
                profile["currency"] = Currency;
            }

            return Json(HttpStatusCode.OK, profile);
        }

        if (method == "GET" && path == "/client/domains")
        {
            return List(query);
        }

        if (method == "POST" && path == "/client/domains/check")
        {
            return Check(body);
        }

        if (method == "POST" && path == "/client/carts/purchase")
        {
            return Purchase(body);
        }

        if (method == "GET" && path == "/client/products")
        {
            return Respond(HttpStatusCode.OK, ProductsJson, MediaTypeNames.Application.Json);
        }

        if (path.StartsWith(DomainsPrefix, StringComparison.Ordinal))
        {
            var rest = path[DomainsPrefix.Length..];
            if (method == "GET" && rest.EndsWith("/transfer", StringComparison.Ordinal))
            {
                return TransferCode(Uri.UnescapeDataString(rest[..^"/transfer".Length]));
            }

            if (method == "PUT")
            {
                return Update(Uri.UnescapeDataString(rest), body);
            }
        }

        return Json(HttpStatusCode.NotFound, new JsonObject { ["message"] = "Not found" });
    }

    /// <summary>Answers the sign in.</summary>
    /// <param name="body">The body.</param>
    /// <returns>The token for the known account, otherwise 401.</returns>
    private static HttpResponseMessage Login(string body)
    {
        var login = JsonNode.Parse(body);
        if ((string?)login?["email"] == Email && (string?)login?["password"] == Password)
        {
            return Json(HttpStatusCode.OK, new JsonObject { ["accessToken"] = $"Bearer {Token}" });
        }

        return Json(HttpStatusCode.Unauthorized, new JsonObject { ["message"] = "Invalid credentials" });
    }

    /// <summary>Answers one page of the domain list.</summary>
    /// <param name="query">The query with the page number.</param>
    /// <returns>The page.</returns>
    private HttpResponseMessage List(string query)
    {
        var page = 1;
        foreach (var pair in query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            if (pair.StartsWith("page=", StringComparison.Ordinal))
            {
                page = int.Parse(pair["page=".Length..], CultureInfo.InvariantCulture);
            }
        }

        var pages = Math.Max(1, (int)Math.Ceiling(Domains.Count / (double)PageSize));
        var docs = new JsonArray();
        foreach (var domain in Domains.Skip((page - 1) * PageSize).Take(PageSize))
        {
            docs.Add(domain.ToListEntry());
        }

        var answer = new JsonObject
        {
            ["docs"] = docs,
            ["page"] = page,
            ["totalPages"] = pages,
            ["hasNextPage"] = page < pages,
        };
        return Json(HttpStatusCode.OK, answer);
    }

    /// <summary>Answers the availability check: a name is available when the account does not hold it.</summary>
    /// <param name="body">The body.</param>
    /// <returns>The answers, as a list or as a map keyed by the name.</returns>
    private HttpResponseMessage Check(string body)
    {
        var answers = new JsonArray();
        var map = new JsonObject();
        foreach (var item in JsonNode.Parse(body).Present().AsArray())
        {
            var name = (string?)item.Present()["domain"] ?? string.Empty;
            JsonNode answer = new JsonObject
            {
                ["domain"] = name,
                ["available"] = Find(name) is null,
                ["premium"] = PremiumNames.Contains(name),
                ["valid"] = !InvalidNames.Contains(name),
            };
            answers.Add(answer.DeepClone());
            map[name] = answer;
        }

        return CheckAnswersAMap ? Json(HttpStatusCode.OK, map) : Json(HttpStatusCode.OK, answers);
    }

    /// <summary>
    /// Applies a purchase: a registration or a transfer adds the domain as pending, a renewal adds the years to the
    /// expiry.
    /// </summary>
    /// <param name="body">The body.</param>
    /// <returns>The purchased items, or a refusal when the name is taken or the domain to renew is not held.</returns>
    private HttpResponseMessage Purchase(string body)
    {
        var item = JsonNode.Parse(body).Present().AsArray()[0].Present();
        Purchases.Add(item.DeepClone());

        var name = (string?)item["domain"] ?? string.Empty;
        var type = (string?)item["type"];
        var held = Find(name);
        if (type == "domain_renew")
        {
            if (held is null)
            {
                return Json(HttpStatusCode.BadRequest, new JsonObject { ["message"] = "Domain not found" });
            }

            var plan = (string?)item["plan"].Present()["_id"] ?? string.Empty;
            var years = int.Parse(plan.Split('_')[0], CultureInfo.InvariantCulture);
            held.Expiration = held.Expiration?.AddYears(years);
            return Json(HttpStatusCode.OK, new JsonArray(item.DeepClone()));
        }

        if (held is not null)
        {
            return Json(HttpStatusCode.Conflict, new JsonObject { ["message"] = "Domain is taken" });
        }

        var domain = AddDomain(name);
        domain.Status = "pending";
        domain.Expiration = null;
        domain.TransferLock = false;
        domain.Contact = item["registrantContacts"]?.DeepClone().AsObject();
        domain.AdministrativeContact = item["administrativeContacts"]?.DeepClone().AsObject();
        domain.TechnicalContact = item["technicalContacts"]?.DeepClone().AsObject();
        domain.BillingContact = item["billingContacts"]?.DeepClone().AsObject();
        domain.TransferCode = (string?)item["transferCode"];
        return Json(HttpStatusCode.OK, new JsonArray(item.DeepClone()));
    }

    /// <summary>Answers the read of an authorization code.</summary>
    /// <param name="name">The domain name.</param>
    /// <returns>The code, an empty object when the domain has none, or 404.</returns>
    private HttpResponseMessage TransferCode(string name)
    {
        var domain = Find(name);
        if (domain is null)
        {
            return Json(HttpStatusCode.NotFound, new JsonObject { ["message"] = "Not found" });
        }

        var answer = new JsonObject();
        if (domain.TransferCode is not null)
        {
            answer["transferCode"] = domain.TransferCode;
        }

        return Json(HttpStatusCode.OK, answer);
    }

    /// <summary>Applies a change of a domain.</summary>
    /// <param name="name">The domain name.</param>
    /// <param name="body">The body.</param>
    /// <returns>
    /// The domain, or 404 when it is not held, or when it is pending and pending domains refuse changes.
    /// </returns>
    private HttpResponseMessage Update(string name, string body)
    {
        var domain = Find(name);
        if (domain is null)
        {
            return Json(HttpStatusCode.NotFound, new JsonObject { ["message"] = "Not found" });
        }

        if (PendingDomainsRefuseChanges && domain.Status == "pending")
        {
            return Json(HttpStatusCode.NotFound, new JsonObject { ["message"] = "Not found" });
        }

        var change = JsonNode.Parse(body).Present().AsObject();
        if (change["whoIsPrivacyStatus"] is { } privacy)
        {
            domain.WhoisPrivacy = (bool)privacy;
        }

        if (change["transferLock"] is { } locked)
        {
            domain.TransferLock = (bool)locked;
        }

        if (change["autoRenew"] is { } autoRenew)
        {
            domain.AutoRenew = (bool)autoRenew;
        }

        if (change["dnsSec"] is JsonArray dnsSec)
        {
            domain.DnsSec = dnsSec.DeepClone().AsArray();
        }

        if (change["nameServers"] is JsonArray nameServers)
        {
            domain.NameServers.Clear();
            var hostnames = nameServers.Select(server => (string?)server.Present()["hostname"] ?? string.Empty);
            domain.NameServers.AddRange(hostnames);
        }

        if (change["records"] is JsonArray records)
        {
            domain.Records = records.Select(record => record.Present().DeepClone().AsObject()).ToList();
        }

        if (change["registrantContacts"] is JsonObject contact)
        {
            domain.Contact = contact.DeepClone().AsObject();
        }

        if (change["administrativeContacts"] is JsonObject administrative)
        {
            domain.AdministrativeContact = administrative.DeepClone().AsObject();
        }

        if (change["technicalContacts"] is JsonObject technical)
        {
            domain.TechnicalContact = technical.DeepClone().AsObject();
        }

        if (change["billingContacts"] is JsonObject billing)
        {
            domain.BillingContact = billing.DeepClone().AsObject();
        }

        return Json(HttpStatusCode.OK, domain.ToListEntry());
    }
}
