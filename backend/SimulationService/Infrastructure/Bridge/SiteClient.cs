using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using SimulationService.Contracts;
using SimulationService.Domain;

namespace SimulationService.Infrastructure.Bridge;

public sealed record SiteResponse(int Code, JsonNode Body, Dictionary<string, string> Headers)
{
    public bool Ok => Code is >= 200 and < 300;
    public string? Header(string key) => Headers.GetValueOrDefault(key);
}
public sealed record Login(string Email, string Password);
public sealed class TokenCache
{
    public ConcurrentDictionary<Guid, string> Tokens { get; } = new();
}
public sealed class SiteFailure(string code, bool unknown = false) : Exception(code)
{
    public bool Unknown => unknown;
}

public sealed class SiteClient(Step step, HttpClient http, TokenCache cache)
{
    static readonly string[] Headers = ["X-Match-Session", "X-Has-More", "X-Next-Before-CreatedAt", "X-Next-Before-ActivityAt", "X-Next-Before-Id"];
    public Guid LastEvent { get; private set; }
    public string Tool { get; set; } = "";
    public string Prefix { get; set; } = "";
    public string Operation(string part) => $"{step.Id:N}:{Prefix}:{part}";
    public Guid MessageKey => new(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Operation("send"))).AsSpan(0, 16));

    public async Task<ApiCallLog?> Previous(string part)
    {
        var key = Operation(part);
        await using var db = step.Store.Open();
        return await db.ApiCallLogs.AsNoTracking().Where(a => a.OperationId == key).OrderByDescending(a => a.AttemptNo).FirstOrDefaultAsync(step.Ct);
    }

    public async Task<SiteResponse> Call(string part, string url, HttpMethod? method = null, object? body = null,
        string? matchSession = null, bool fresh = false, bool acceptMissing = false)
    {
        method ??= HttpMethod.Get;
        var previous = await Previous(part);
        if (!fresh && previous?.Status is "succeeded" or "reconciled")
        {
            var details = JsonNode.Parse(previous.DetailsJson)!;
            LastEvent = details["result_event"]!.GetValue<Guid>();
            return Wire.Read<SiteResponse>(details["response"]!.ToJsonString());
        }
        if (previous?.Status is "started" or "unknown" && method != HttpMethod.Get)
        {
            await step.Record(Operation(part) + ":check", "reconciliation", new { Tool, previous.OperationId }, previous.EventId);
            if (part == "send")
            {
                var sent = await Call("lookup", url + "/operations/" + MessageKey, fresh: true, acceptMissing: true);
                if (sent.Ok) return await Reconciled(previous, sent);
                // The old send was not confirmed. Re-evaluate the chat before any new send.
                throw new SiteFailure("unconfirmed_message", true);
            }
            if (part == "reaction")
            {
                var actual = await Call("recheck", url, fresh: true);
                if (actual.Body["state"]?.ToString() == Wire.Node(body!)["state"]?.ToString()) return await Reconciled(previous, actual);
                throw new SiteFailure("unconfirmed_reaction", true);
            }
            if (part == "read_chat") throw new SiteFailure("unconfirmed_read", true);
            // viewed is an upsert; notification read removes just this notification.
        }
        var count = method == HttpMethod.Get ? 3 : 2;
        for (int attempt = 0; attempt < count; attempt++)
        {
            var token = await Token();
            var log = await Begin(part, new { method = method.Method, url, body, matchSession });
            using var request = new HttpRequestMessage(method, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            if (matchSession != null) request.Headers.Add("X-Match-Session", matchSession);
            if (body != null) request.Content = JsonContent.Create(body);
            var result = await Send(request);
            var uncertain = result.Code == 0 || result.Code >= 500 || result.Code == 408;
            await End(log, result, result.Ok ? "succeeded" : uncertain && method != HttpMethod.Get ? "unknown" : "failed");
            if (result.Ok || (result.Code == 404 && acceptMissing)) return result;
            if (result.Code == 401) { cache.Tokens.TryRemove(step.Agent.AgentId, out _); continue; }
            if (uncertain && method != HttpMethod.Get)
            {
                if (part is "send" or "reaction")
                    return await Call(part, url, method, body, matchSession);
                if (part is "view" or "read_notification" && attempt == 0)
                {
                    await step.Record(Operation(part) + ":retry", "reconciliation", new { Tool, retry = "idempotent" }, LastEvent);
                    continue;
                }
                await step.Record(Operation(part) + ":uncertain", "reconciliation", new { Tool, confirmed = false }, LastEvent);
                throw new SiteFailure("unconfirmed_result", true);
            }
            if (!uncertain && result.Code != 429) throw new SiteFailure("http_" + result.Code);
            await Task.Delay(TimeSpan.FromMilliseconds(200 * (attempt + 1)), step.Ct);
        }
        throw new SiteFailure("site_unavailable");
    }

    async Task<SiteResponse> Reconciled(ApiCallLog prior, SiteResponse response)
    {
        await End(prior, response, "reconciled");
        return response;
    }

    public async Task Authenticate()
    {
        Prefix = "auth";
        await Token();
    }

    async Task<string> Token()
    {
        var id = step.Agent.AgentId;
        if (cache.Tokens.TryGetValue(id, out var value)) return value;
        var secret = Environment.GetEnvironmentVariable(step.Agent.Credential!.SecretRef);
        if (string.IsNullOrEmpty(secret)) throw new SiteFailure("missing_account_secret");
        var login = Wire.Read<Login>(secret);
        var log = await Begin("login", new { method = "POST" });
        using var request = new HttpRequestMessage(HttpMethod.Post, step.Settings.SiteUrl.TrimEnd('/') + "/api/Account/login")
            { Content = JsonContent.Create(login) };
        var result = await Send(request);
        var token = result.Ok && result.Body["userId"]?.ToString() == step.Agent.SiteUserId && result.Body["isOnboardingCompleted"]?.GetValue<bool>() == true
            ? result.Body["token"]?.GetValue<string>() : null;
        var accepted = !string.IsNullOrWhiteSpace(token);
        await End(log, result with { Body = new JsonObject(), Headers = [] }, accepted ? "succeeded" : "failed", true);
        if (!accepted) throw new SiteFailure(result.Code is 0 or >= 500 or 429 ? "auth_unavailable" : "account_unavailable");
        return cache.Tokens[id] = token!;
    }

    async Task<SiteResponse> Send(HttpRequestMessage request)
    {
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(step.Ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(step.Settings.TimeoutSeconds));
            using var response = await http.SendAsync(request, timeout.Token);
            var text = response.IsSuccessStatusCode ? await response.Content.ReadAsStringAsync(timeout.Token) : "";
            var data = string.IsNullOrWhiteSpace(text) ? new JsonObject() : JsonNode.Parse(text) ?? new JsonObject();
            return new((int)response.StatusCode, data, Headers.Where(response.Headers.Contains)
                .ToDictionary(k => k, k => response.Headers.GetValues(k).First()));
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or IOException)
        {
            return new(0, new JsonObject(), []);
        }
    }

    Task<ApiCallLog> Begin(string part, object request) => step.Save(async tx =>
    {
        var op = Operation(part);
        var previous = await tx.Db.ApiCallLogs.Where(a => a.OperationId == op).OrderByDescending(a => a.AttemptNo).FirstOrDefaultAsync();
        var tool = part == "login" ? "login" : Tool;
        var intent = previous?.EventId ?? tx.Add("tool_intent", new { tool, operation = op, request }, step.Agent.AgentId, step.Id, step.Trigger);
        var row = new ApiCallLog { ApiCallId = Guid.NewGuid(), EventId = intent, ToolName = tool, OperationId = op,
            IdempotencyKey = op, AttemptNo = (previous?.AttemptNo ?? 0) + 1, RequestedAtWall = tx.Wall, DetailsJson = Wire.Json(request) };
        tx.Db.ApiCallLogs.Add(row);
        return row;
    });

    Task End(ApiCallLog log, SiteResponse response, string status, bool login = false) => step.Save(async tx =>
    {
        var row = await tx.Db.ApiCallLogs.SingleAsync(a => a.ApiCallId == log.ApiCallId);
        row.Status = status;
        row.HttpStatus = response.Code == 0 ? null : response.Code;
        LastEvent = tx.Add("api_result", new { row.ApiCallId, row.ToolName, row.OperationId, row.AttemptNo, row.HttpStatus, status },
            step.Agent.AgentId, step.Id, row.EventId);
        row.DetailsJson = Wire.Json(new { response, result_event = LastEvent, latency_ms = (tx.Wall - row.RequestedAtWall).TotalMilliseconds });
        if (login)
        {
            var credential = await tx.Db.AgentCredentials.SingleAsync(c => c.AgentId == step.Agent.AgentId);
            credential.AuthStatus = status;
            credential.LastAuthError = status == "succeeded" ? null : "account_unavailable";
            credential.UpdatedAt = tx.Wall;
        }
        return true;
    }, true);
}
