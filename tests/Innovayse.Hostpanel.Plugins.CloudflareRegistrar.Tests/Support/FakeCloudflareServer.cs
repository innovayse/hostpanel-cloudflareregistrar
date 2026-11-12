using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Support;

/// <summary>
/// The Cloudflare Registrar and zone APIs written from their documentation, kept in memory behind an HTTP message
/// handler. It holds a few registrations and their zones, checks the token and the account, applies the changes it is
/// sent and records every request, so a test can ask both what the plugin answered and what it sent.
/// </summary>
internal sealed class FakeCloudflareServer : HttpMessageHandler
{
    /// <summary>The token the fake accepts, in the form of the authorization header.</summary>
    private readonly string _authorization;

    /// <summary>The account the fake serves.</summary>
    private readonly string _accountId;

    /// <summary>The registrations of the account, by domain name.</summary>
    private readonly Dictionary<string, FakeRegistration> _registrations = new(StringComparer.Ordinal);

    /// <summary>The records of the zones, by domain name.</summary>
    private readonly Dictionary<string, List<FakeRecord>> _zones = new(StringComparer.Ordinal);

    /// <summary>The identifiers of the zones, by domain name.</summary>
    private readonly Dictionary<string, string> _zoneIds = new(StringComparer.Ordinal);

    /// <summary>The state words of the workflows, by the status address and the domain name.</summary>
    private readonly Dictionary<string, string> _workflows = new(StringComparer.Ordinal);

    /// <summary>The number the next record gets.</summary>
    private int _nextRecord = 1;

    /// <summary>Initializes a new instance of the <see cref="FakeCloudflareServer"/> class.</summary>
    /// <param name="accountId">The identifier of the account the fake serves.</param>
    /// <param name="token">The token the fake accepts.</param>
    public FakeCloudflareServer(string accountId, string token)
    {
        _accountId = accountId;
        _authorization = "Bearer " + token;
    }

    /// <summary>Gets every request received, in order.</summary>
    public List<RecordedRequest> Requests { get; } = [];

    /// <summary>Gets the names a domain check answers as not registrable, with the reason word.</summary>
    public Dictionary<string, string> UnavailableNames { get; } = new(StringComparer.Ordinal);

    /// <summary>Gets the names a domain check answers as registrable at a premium tier.</summary>
    public HashSet<string> PremiumNames { get; } = new(StringComparer.Ordinal);

    /// <summary>Gets the reason words a transfer check gives for a name; a name not listed can move in.</summary>
    public Dictionary<string, string[]> TransferBlocks { get; } = new(StringComparer.Ordinal);

    /// <summary>Gets or sets the state word a registration workflow ends in when a registration is made.</summary>
    public string RegistrationState { get; set; } = "succeeded";

    /// <summary>Gets or sets the state word the workflow of an incoming transfer is in when it is started.</summary>
    public string TransferState { get; set; } = "in_progress";

    /// <summary>Gets or sets the state word an update workflow ends in.</summary>
    public string UpdateState { get; set; } = "succeeded";

    /// <summary>
    /// Gets the members the registration schema of an extension defines, by extension; an extension not listed
    /// defines none.
    /// </summary>
    public Dictionary<string, string[]> ExtensionMembers { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// Gets or sets a function that may answer a request itself; it returns null to let the fake answer.
    /// </summary>
    public Func<RecordedRequest, HttpResponseMessage?>? Interceptor { get; set; }

    /// <summary>
    /// Gets or sets a test that picks the requests whose answer is lost: the fake applies the request and then answers
    /// with a server error, as a network that drops the answer would.
    /// </summary>
    public Func<RecordedRequest, bool>? LoseAnswerWhen { get; set; }

    /// <summary>
    /// Gets the requests that change something: everything but a read and the two checks, which are posts that only
    /// read.
    /// </summary>
    public IReadOnlyList<RecordedRequest> Changes => Requests
        .Where(request => request.Method != HttpMethod.Get
            && !request.RoutePath.EndsWith("domain-check", StringComparison.Ordinal)
            && !request.RoutePath.EndsWith("domain-transfer-check", StringComparison.Ordinal))
        .ToList();

    /// <summary>Puts a registration in the account.</summary>
    /// <param name="name">The domain name.</param>
    /// <param name="registration">The registration.</param>
    public void Hold(string name, FakeRegistration registration)
    {
        _registrations[name] = registration;
    }

    /// <summary>Gets a registration of the account.</summary>
    /// <param name="name">The domain name.</param>
    /// <returns>The registration.</returns>
    public FakeRegistration RegistrationOf(string name)
    {
        return _registrations[name];
    }

    /// <summary>Tells whether the account holds a registration.</summary>
    /// <param name="name">The domain name.</param>
    /// <returns>True when it does.</returns>
    public bool Holds(string name)
    {
        return _registrations.ContainsKey(name);
    }

    /// <summary>Puts a workflow in the account, as an earlier attempt would have left it.</summary>
    /// <param name="status">The last segment of the status address, such as <c>registration-status</c>.</param>
    /// <param name="name">The domain name.</param>
    /// <param name="state">The state word.</param>
    public void StartWorkflow(string status, string name, string state)
    {
        _workflows[status + "/" + name] = state;
    }

    /// <summary>Puts an empty zone for a domain in the account.</summary>
    /// <param name="name">The domain name.</param>
    /// <returns>The identifier of the zone.</returns>
    public string AddZone(string name)
    {
        _zones[name] = [];
        _zoneIds[name] = "zone" + (_zoneIds.Count + 1).ToString("D4", CultureInfo.InvariantCulture);
        return _zoneIds[name];
    }

    /// <summary>Gets the records of a zone.</summary>
    /// <param name="name">The domain name.</param>
    /// <returns>The records, which a test may read.</returns>
    public IReadOnlyList<FakeRecord> ZoneOf(string name)
    {
        return _zones[name];
    }

    /// <summary>Puts a record in a zone.</summary>
    /// <param name="name">The domain name.</param>
    /// <param name="type">The type word.</param>
    /// <param name="host">The name relative to the zone, or the apex sign.</param>
    /// <param name="content">The value as Cloudflare writes it.</param>
    /// <param name="ttl">The time to live, where 1 stands for automatic.</param>
    /// <param name="priority">The priority, or null.</param>
    /// <returns>The record.</returns>
    public FakeRecord AddRecord(
        string name,
        string type,
        string host,
        string content,
        int ttl = 1,
        int? priority = null)
    {
        var record = new FakeRecord(NextRecordId(), type, FullName(host, name), content, ttl, priority);
        _zones[name].Add(record);
        return record;
    }

    /// <inheritdoc/>
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var recorded = await RecordedRequest.ReadAsync(request, cancellationToken);
        Requests.Add(recorded);
        var response = Answer(recorded);

        // A real handler tells the response which request it answers.
        response.RequestMessage ??= request;
        return response;
    }

    /// <summary>Builds a JSON answer in the envelope Cloudflare uses.</summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="result">The result.</param>
    /// <param name="info">The result info of a list, or null.</param>
    /// <returns>The response.</returns>
    private static HttpResponseMessage Envelope(HttpStatusCode status, JsonNode? result, JsonNode? info = null)
    {
        var body = new JsonObject
        {
            ["success"] = true,
            ["errors"] = new JsonArray(),
            ["messages"] = new JsonArray(),
            ["result"] = result,
        };
        if (info is not null)
        {
            body["result_info"] = info;
        }

        return Raw(status, body);
    }

    /// <summary>Builds an error answer in the shape Cloudflare uses.</summary>
    /// <param name="status">The HTTP status.</param>
    /// <returns>The response.</returns>
    private static HttpResponseMessage Failure(HttpStatusCode status)
    {
        var body = new JsonObject
        {
            ["success"] = false,
            ["errors"] = new JsonArray(new JsonObject { ["code"] = 10000, ["message"] = "Something is wrong." }),
            ["messages"] = new JsonArray(),
            ["result"] = null,
        };
        return Raw(status, body);
    }

    /// <summary>Builds the answer of an address the API lacks: a 404 that is not the envelope of Cloudflare.</summary>
    /// <returns>The response.</returns>
    private static HttpResponseMessage NoRoute()
    {
        return new HttpResponseMessage(HttpStatusCode.NotFound)
        {
            Content = new StringContent("404 page not found", Encoding.UTF8, "text/plain"),
        };
    }

    /// <summary>Builds a JSON response.</summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="body">The body.</param>
    /// <returns>The response.</returns>
    private static HttpResponseMessage Raw(HttpStatusCode status, JsonNode body)
    {
        return new HttpResponseMessage(status)
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
        };
    }

    /// <summary>Reads a value out of a query string.</summary>
    /// <param name="route">The path and query below the path of the API.</param>
    /// <param name="key">The key.</param>
    /// <returns>The unescaped value, or null.</returns>
    private static string? QueryValue(string route, string key)
    {
        var parts = route.Split('?', 2);
        if (parts.Length < 2)
        {
            return null;
        }

        foreach (var pair in parts[1].Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var keyValue = pair.Split('=', 2);
            if (keyValue[0] == key)
            {
                return Uri.UnescapeDataString(keyValue.Length > 1 ? keyValue[1] : string.Empty);
            }
        }

        return null;
    }

    /// <summary>Parses the body of a request.</summary>
    /// <param name="request">The request.</param>
    /// <returns>The body as an object, or an empty object when there is none.</returns>
    private static JsonObject BodyOf(RecordedRequest request)
    {
        return request.Body.Length == 0
            ? new JsonObject()
            : JsonNode.Parse(request.Body)?.AsObject() ?? new JsonObject();
    }

    /// <summary>Builds the JSON of a registration.</summary>
    /// <param name="name">The domain name.</param>
    /// <param name="registration">The registration.</param>
    /// <returns>The JSON object.</returns>
    private static JsonObject RegistrationJson(string name, FakeRegistration registration)
    {
        var expiresAt = registration.ExpiresAt?.UtcDateTime.ToString(
            "yyyy-MM-dd'T'HH:mm:ss'Z'",
            CultureInfo.InvariantCulture);
        return new JsonObject
        {
            ["domain_name"] = name,
            ["status"] = registration.Status,
            ["created_at"] = "2026-01-01T00:00:00Z",
            ["expires_at"] = expiresAt,
            ["auto_renew"] = registration.AutoRenew,
            ["privacy_mode"] = registration.Privacy ? "redaction" : "off",
            ["locked"] = registration.Locked,
        };
    }

    /// <summary>Builds the JSON of a workflow.</summary>
    /// <param name="name">The domain name.</param>
    /// <param name="state">The state word.</param>
    /// <param name="registration">The finished registration, or null.</param>
    /// <returns>The JSON object.</returns>
    private static JsonObject WorkflowJson(string name, string state, JsonObject? registration)
    {
        var workflow = new JsonObject
        {
            ["domain_name"] = name,
            ["state"] = state,
            ["completed"] = state is "succeeded" or "failed",
            ["created_at"] = "2026-01-01T00:00:00Z",
            ["updated_at"] = "2026-01-01T00:00:03Z",
            ["links"] = new JsonObject { ["self"] = "/accounts/abc/registrar/registrations/" + name },
        };
        if (registration is not null)
        {
            workflow["context"] = new JsonObject { ["registration"] = registration };
        }

        return workflow;
    }

    /// <summary>Builds the JSON of a record.</summary>
    /// <param name="record">The record.</param>
    /// <returns>The JSON object, with members the plugin does not read.</returns>
    private static JsonObject RecordJson(FakeRecord record)
    {
        var json = new JsonObject
        {
            ["id"] = record.Id,
            ["type"] = record.Type,
            ["name"] = record.Name,
            ["content"] = record.Content,
            ["ttl"] = record.Ttl,
            ["proxied"] = false,
            ["comment"] = null,
        };
        if (record.Priority is { } priority)
        {
            json["priority"] = priority;
        }

        return json;
    }

    /// <summary>Builds the complete name of a record.</summary>
    /// <param name="host">The name relative to the zone, or the apex sign.</param>
    /// <param name="zone">The zone name.</param>
    /// <returns>The complete name.</returns>
    private static string FullName(string host, string zone)
    {
        return host == "@" ? zone : host + "." + zone;
    }

    /// <summary>Answers a request the way the fake Cloudflare does, or the way a test scripted.</summary>
    /// <param name="request">The request as recorded.</param>
    /// <returns>The response.</returns>
    private HttpResponseMessage Answer(RecordedRequest request)
    {
        if (Interceptor?.Invoke(request) is { } scripted)
        {
            return scripted;
        }

        if (request.Authorization != _authorization)
        {
            return Failure(HttpStatusCode.Unauthorized);
        }

        var answer = Route(request);
        return LoseAnswerWhen?.Invoke(request) == true
            ? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
            : answer;
    }

    /// <summary>Sends a request to the part of the API it is for.</summary>
    /// <param name="request">The request as recorded.</param>
    /// <returns>The response.</returns>
    private HttpResponseMessage Route(RecordedRequest request)
    {
        var segments = request.RoutePath.Split('/');
        return segments[0] switch
        {
            "accounts" => RouteAccount(request, segments),
            "zones" => RouteZones(request, segments),
            _ => NoRoute(),
        };
    }

    /// <summary>Answers a call of the Registrar API.</summary>
    /// <param name="request">The request as recorded.</param>
    /// <param name="segments">The segments of its path.</param>
    /// <returns>The response.</returns>
    private HttpResponseMessage RouteAccount(RecordedRequest request, string[] segments)
    {
        if (segments.Length < 4 || segments[1] != _accountId)
        {
            return Failure(HttpStatusCode.Forbidden);
        }

        var rest = segments[3..];
        var isSandbox = segments[2] == "registrar-sandbox";
        if (rest is ["domain-check"])
        {
            return CheckDomain(request);
        }

        if (rest is ["domain-transfer-check"])
        {
            return isSandbox ? NoRoute() : CheckTransfer(request);
        }

        switch (rest)
        {
            case ["registrations"]:
                return RouteRegistrations(request);
            case ["registrations", var name]:
                return RouteRegistration(request, name);
            case ["registrations", var name, "transfer-in"]:
                return isSandbox ? NoRoute() : TransferIn(name);
            case ["registrations", var name, "transfer-in-status"]:
                return isSandbox ? NoRoute() : Status(segments[^1], name);
            case ["registrations", var name, "registration-status" or "update-status"]:
                return Status(segments[^1], name);
            case ["extensions", var extension]:
                return ReadExtension(extension);
            default:
                return NoRoute();
        }
    }

    /// <summary>Answers a call on the registrations of the account: the list, or a new registration.</summary>
    /// <param name="request">The request.</param>
    /// <returns>The response.</returns>
    private HttpResponseMessage RouteRegistrations(RecordedRequest request)
    {
        return request.Method == HttpMethod.Get ? ListRegistrations() : Register(request);
    }

    /// <summary>Answers a call on one registration: the read, or an update.</summary>
    /// <param name="request">The request.</param>
    /// <param name="name">The domain name.</param>
    /// <returns>The response.</returns>
    private HttpResponseMessage RouteRegistration(RecordedRequest request, string name)
    {
        return request.Method == HttpMethod.Get ? ReadRegistration(name) : UpdateRegistration(request, name);
    }

    /// <summary>Answers the list of registrations.</summary>
    /// <returns>The response.</returns>
    private HttpResponseMessage ListRegistrations()
    {
        var result = new JsonArray();
        foreach (var (name, registration) in _registrations)
        {
            result.Add(RegistrationJson(name, registration));
        }

        var info = new JsonObject { ["count"] = result.Count, ["cursor"] = string.Empty, ["per_page"] = 20 };
        return Envelope(HttpStatusCode.OK, result, info);
    }

    /// <summary>Answers a read of one registration.</summary>
    /// <param name="name">The domain name.</param>
    /// <returns>The response.</returns>
    private HttpResponseMessage ReadRegistration(string name)
    {
        return _registrations.TryGetValue(name, out var registration)
            ? Envelope(HttpStatusCode.OK, RegistrationJson(name, registration))
            : Failure(HttpStatusCode.NotFound);
    }

    /// <summary>Answers the status of the latest workflow of a kind.</summary>
    /// <param name="status">The last segment of the status address.</param>
    /// <param name="name">The domain name.</param>
    /// <returns>The response; a not found envelope when the domain never had such a workflow.</returns>
    private HttpResponseMessage Status(string status, string name)
    {
        return _workflows.TryGetValue(status + "/" + name, out var state)
            ? Envelope(HttpStatusCode.OK, WorkflowJson(name, state, null))
            : Failure(HttpStatusCode.NotFound);
    }

    /// <summary>Answers the description of an extension.</summary>
    /// <param name="extension">The extension, such as <c>com</c> or <c>co.uk</c>.</param>
    /// <returns>The response, whose registration schema defines the members a test listed for the extension.</returns>
    private HttpResponseMessage ReadExtension(string extension)
    {
        var properties = new JsonObject();
        foreach (var member in ExtensionMembers.GetValueOrDefault(extension, []))
        {
            properties[member] = new JsonObject { ["type"] = "object" };
        }

        var result = new JsonObject
        {
            ["metadata"] = new JsonObject { ["name"] = extension, ["tld"] = extension.Split('.')[^1] },
            ["registration_schema"] = new JsonObject { ["type"] = "object", ["properties"] = properties },
            ["transfer_schema"] = new JsonObject { ["type"] = "object" },
        };
        return Envelope(HttpStatusCode.OK, result);
    }

    /// <summary>Answers a domain check.</summary>
    /// <param name="request">The request.</param>
    /// <returns>The response.</returns>
    private HttpResponseMessage CheckDomain(RecordedRequest request)
    {
        var domains = new JsonArray();
        foreach (var node in BodyOf(request)["domains"]?.AsArray() ?? new JsonArray())
        {
            var name = node?.GetValue<string>() ?? string.Empty;
            domains.Add(CheckedJson(name));
        }

        return Envelope(HttpStatusCode.OK, new JsonObject { ["domains"] = domains });
    }

    /// <summary>Builds the answer of a domain check for one name.</summary>
    /// <param name="name">The domain name.</param>
    /// <returns>The JSON object.</returns>
    private JsonObject CheckedJson(string name)
    {
        if (_registrations.ContainsKey(name))
        {
            return new JsonObject { ["name"] = name, ["registrable"] = false, ["reason"] = "domain_unavailable" };
        }

        if (UnavailableNames.TryGetValue(name, out var reason))
        {
            return new JsonObject { ["name"] = name, ["registrable"] = false, ["reason"] = reason };
        }

        var pricing = new JsonObject
        {
            ["currency"] = "USD",
            ["registration_cost"] = "10.11",
            ["renewal_cost"] = "10.11",
        };
        return new JsonObject
        {
            ["name"] = name,
            ["registrable"] = true,
            ["tier"] = PremiumNames.Contains(name) ? "premium" : "standard",
            ["pricing"] = pricing,
        };
    }

    /// <summary>Answers a transfer check.</summary>
    /// <param name="request">The request.</param>
    /// <returns>The response.</returns>
    private HttpResponseMessage CheckTransfer(RecordedRequest request)
    {
        var domains = new JsonObject();
        foreach (var node in BodyOf(request)["domains"]?.AsArray() ?? new JsonArray())
        {
            var name = node?["domain_name"]?.GetValue<string>() ?? string.Empty;
            var reasons = new JsonArray();
            foreach (var code in TransferBlocks.GetValueOrDefault(name, []))
            {
                reasons.Add(new JsonObject { ["code"] = code });
            }

            domains[name] = new JsonObject
            {
                ["name"] = name,
                ["transferable"] = reasons.Count == 0,
                ["reasons"] = reasons,
            };
        }

        return Envelope(HttpStatusCode.OK, new JsonObject { ["domains"] = domains });
    }

    /// <summary>Answers a registration.</summary>
    /// <param name="request">The request.</param>
    /// <returns>The response.</returns>
    private HttpResponseMessage Register(RecordedRequest request)
    {
        var body = BodyOf(request);
        var name = body["domain_name"]?.GetValue<string>() ?? string.Empty;
        var done = RegistrationState == "succeeded";
        var registration = new FakeRegistration
        {
            Status = done ? "active" : "registration_pending",
            ExpiresAt = done ? new DateTimeOffset(2027, 11, 12, 0, 0, 0, TimeSpan.Zero) : null,
            AutoRenew = body["auto_renew"]?.GetValue<bool>() ?? false,
            Privacy = body["privacy_mode"]?.GetValue<string>() == "redaction",
        };
        if (RegistrationState != "failed")
        {
            _registrations[name] = registration;
        }

        _workflows["registration-status/" + name] = RegistrationState;
        var workflow = WorkflowJson(name, RegistrationState, done ? RegistrationJson(name, registration) : null);
        var completed = done || RegistrationState == "failed";
        return Envelope(completed ? HttpStatusCode.Created : HttpStatusCode.Accepted, workflow);
    }

    /// <summary>Answers the start of an incoming transfer.</summary>
    /// <param name="name">The domain name.</param>
    /// <returns>The response.</returns>
    private HttpResponseMessage TransferIn(string name)
    {
        if (TransferState != "failed")
        {
            _registrations[name] = new FakeRegistration { Status = "transfer_pending", ExpiresAt = null };
        }

        _workflows["transfer-in-status/" + name] = TransferState;
        return Envelope(HttpStatusCode.Accepted, WorkflowJson(name, TransferState, null));
    }

    /// <summary>Answers an update of a registration.</summary>
    /// <param name="request">The request.</param>
    /// <param name="name">The domain name.</param>
    /// <returns>The response.</returns>
    private HttpResponseMessage UpdateRegistration(RecordedRequest request, string name)
    {
        if (!_registrations.TryGetValue(name, out var registration))
        {
            return Failure(HttpStatusCode.NotFound);
        }

        var done = UpdateState == "succeeded";
        if (done)
        {
            registration.AutoRenew = BodyOf(request)["auto_renew"]?.GetValue<bool>() ?? registration.AutoRenew;
        }

        _workflows["update-status/" + name] = UpdateState;
        var completed = done || UpdateState == "failed";
        var workflow = WorkflowJson(name, UpdateState, null);
        return Envelope(completed ? HttpStatusCode.OK : HttpStatusCode.Accepted, workflow);
    }

    /// <summary>Answers a call of the zone API.</summary>
    /// <param name="request">The request as recorded.</param>
    /// <param name="segments">The segments of its path.</param>
    /// <returns>The response.</returns>
    private HttpResponseMessage RouteZones(RecordedRequest request, string[] segments)
    {
        switch (segments)
        {
            case ["zones"]:
                return ListZones(request);
            case ["zones", var zone, "dns_records"]:
                return RouteRecords(request, zone);
            case ["zones", var zone, "dns_records", var id]:
                return RouteRecord(request, zone, id);
            default:
                return NoRoute();
        }
    }

    /// <summary>Answers a call on the records of a zone: the read, or a new record.</summary>
    /// <param name="request">The request.</param>
    /// <param name="zoneId">The identifier of the zone.</param>
    /// <returns>The response.</returns>
    private HttpResponseMessage RouteRecords(RecordedRequest request, string zoneId)
    {
        return request.Method == HttpMethod.Get ? ListRecords(request, zoneId) : CreateRecord(request, zoneId);
    }

    /// <summary>Answers a call on one record of a zone: the removal, or a change.</summary>
    /// <param name="request">The request.</param>
    /// <param name="zoneId">The identifier of the zone.</param>
    /// <param name="id">The identifier of the record.</param>
    /// <returns>The response.</returns>
    private HttpResponseMessage RouteRecord(RecordedRequest request, string zoneId, string id)
    {
        return request.Method == HttpMethod.Delete ? DeleteRecord(zoneId, id) : UpdateRecord(request, zoneId, id);
    }

    /// <summary>Answers a search for zones.</summary>
    /// <param name="request">The request.</param>
    /// <returns>The response.</returns>
    private HttpResponseMessage ListZones(RecordedRequest request)
    {
        var name = QueryValue(request.Route, "name");
        var account = QueryValue(request.Route, "account.id");
        var result = new JsonArray();
        foreach (var (domain, id) in _zoneIds)
        {
            if ((name is null || name == domain) && account == _accountId)
            {
                result.Add(new JsonObject { ["id"] = id, ["name"] = domain, ["status"] = "active" });
            }
        }

        return Envelope(HttpStatusCode.OK, result, PageInfo(1, 20, result.Count));
    }

    /// <summary>Answers a read of the records of a zone.</summary>
    /// <param name="request">The request.</param>
    /// <param name="zoneId">The identifier of the zone.</param>
    /// <returns>The response.</returns>
    private HttpResponseMessage ListRecords(RecordedRequest request, string zoneId)
    {
        if (DomainOfZone(zoneId) is not { } domain)
        {
            return Failure(HttpStatusCode.NotFound);
        }

        var type = QueryValue(request.Route, "type");
        var name = QueryValue(request.Route, "name");
        var page = int.Parse(QueryValue(request.Route, "page") ?? "1", CultureInfo.InvariantCulture);
        var perPage = int.Parse(QueryValue(request.Route, "per_page") ?? "100", CultureInfo.InvariantCulture);
        var matching = _zones[domain]
            .Where(record => (type is null || record.Type == type)
                && (name is null || string.Equals(record.Name, name, StringComparison.OrdinalIgnoreCase)))
            .ToList();
        var result = new JsonArray();
        foreach (var record in matching.Skip((page - 1) * perPage).Take(perPage))
        {
            result.Add(RecordJson(record));
        }

        return Envelope(HttpStatusCode.OK, result, PageInfo(page, perPage, matching.Count));
    }

    /// <summary>Answers the creation of a record.</summary>
    /// <param name="request">The request.</param>
    /// <param name="zoneId">The identifier of the zone.</param>
    /// <returns>The response.</returns>
    private HttpResponseMessage CreateRecord(RecordedRequest request, string zoneId)
    {
        if (DomainOfZone(zoneId) is not { } domain)
        {
            return Failure(HttpStatusCode.NotFound);
        }

        var record = FromBody(NextRecordId(), BodyOf(request));
        _zones[domain].Add(record);
        return Envelope(HttpStatusCode.OK, RecordJson(record));
    }

    /// <summary>Answers the change of a record.</summary>
    /// <param name="request">The request.</param>
    /// <param name="zoneId">The identifier of the zone.</param>
    /// <param name="id">The identifier of the record.</param>
    /// <returns>The response.</returns>
    private HttpResponseMessage UpdateRecord(RecordedRequest request, string zoneId, string id)
    {
        if (DomainOfZone(zoneId) is not { } domain)
        {
            return Failure(HttpStatusCode.NotFound);
        }

        var index = _zones[domain].FindIndex(held => held.Id == id);
        if (index < 0)
        {
            return Failure(HttpStatusCode.NotFound);
        }

        var record = FromBody(id, BodyOf(request));
        _zones[domain][index] = record;
        return Envelope(HttpStatusCode.OK, RecordJson(record));
    }

    /// <summary>Answers the removal of a record.</summary>
    /// <param name="zoneId">The identifier of the zone.</param>
    /// <param name="id">The identifier of the record.</param>
    /// <returns>The response.</returns>
    private HttpResponseMessage DeleteRecord(string zoneId, string id)
    {
        if (DomainOfZone(zoneId) is not { } domain || _zones[domain].RemoveAll(record => record.Id == id) == 0)
        {
            return Failure(HttpStatusCode.NotFound);
        }

        return Envelope(HttpStatusCode.OK, new JsonObject { ["id"] = id });
    }

    /// <summary>Builds a record from the body of a request.</summary>
    /// <param name="id">The identifier of the record.</param>
    /// <param name="body">The body.</param>
    /// <returns>The record.</returns>
    private static FakeRecord FromBody(string id, JsonObject body)
    {
        return new FakeRecord(
            id,
            body["type"]?.GetValue<string>() ?? string.Empty,
            body["name"]?.GetValue<string>() ?? string.Empty,
            body["content"]?.GetValue<string>() ?? string.Empty,
            body["ttl"]?.GetValue<int>() ?? 1,
            body["priority"]?.GetValue<int>());
    }

    /// <summary>Builds the result info of a page.</summary>
    /// <param name="page">The number of the page.</param>
    /// <param name="perPage">The size of a page.</param>
    /// <param name="total">The number of results of the whole list.</param>
    /// <returns>The JSON object.</returns>
    private static JsonObject PageInfo(int page, int perPage, int total)
    {
        return new JsonObject
        {
            ["page"] = page,
            ["per_page"] = perPage,
            ["count"] = Math.Min(perPage, Math.Max(0, total - ((page - 1) * perPage))),
            ["total_count"] = total,
            ["total_pages"] = (total + perPage - 1) / perPage,
        };
    }

    /// <summary>Finds the domain of a zone.</summary>
    /// <param name="zoneId">The identifier of the zone.</param>
    /// <returns>The domain name, or null when there is no such zone.</returns>
    private string? DomainOfZone(string zoneId)
    {
        return _zoneIds.FirstOrDefault(pair => pair.Value == zoneId).Key;
    }

    /// <summary>Makes the identifier of the next record.</summary>
    /// <returns>The identifier, made of letters and digits.</returns>
    private string NextRecordId()
    {
        return "rec" + (_nextRecord++).ToString("D4", CultureInfo.InvariantCulture);
    }
}
