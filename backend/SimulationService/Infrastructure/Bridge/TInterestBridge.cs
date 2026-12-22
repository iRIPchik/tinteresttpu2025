using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using SimulationService.Contracts;
using Microsoft.EntityFrameworkCore;

namespace SimulationService.Infrastructure.Bridge;

public sealed class Target(string kind, string id, string? contact = null)
{
    public string Kind => kind;
    public string Id => id;
    public string? Contact => contact;
    public string? Session { get; set; }
    public string? Tail { get; set; }
    public bool Viewed { get; set; }
    public Guid? Exposure { get; set; }
    public string? Chat { get; set; }
    public string? Owner { get; set; }
    public JsonNode? Visible { get; set; }
}

public sealed record NotificationSignal(
    string Id,
    string Type,
    JsonNode Data,
    Guid Event,
    string Origin,
    string Priority,
    string? WakeReason);

// One instance per decision. References are rebuilt only from that decision's persisted responses.
public sealed class TInterestBridge(Step step, SiteClient site)
{
    readonly Dictionary<string, Target> refs = [];
    readonly Dictionary<string, ToolResult> executed = [];
    readonly string nonce = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(step.Id.ToByteArray()))[..12];
    string Api => step.Settings.SiteUrl.TrimEnd('/') + "/api/";
    string Chats => step.Settings.MessengerUrl.TrimEnd('/') + "/api/conversations";
    string Notices => step.Settings.NotificationUrl.TrimEnd('/') + "/api/notifications";
    public string? MatchSession { get; private set; } = JsonNode.Parse(step.Agent.State!.StateJson)?["match_session"]?.ToString();
    public List<string> Pending { get; } = [];
    public Target? Get(string key) => refs.GetValueOrDefault(key);
    public IEnumerable<string> Available => Catalog.Fields.Keys.Where(name => name switch
    {
        "mark_candidate_viewed" => Pending.Count > 0,
        "open_profile" or "get_reaction_state" or "set_reaction" => refs.Values.Any(r => r.Kind == "card" && r.Viewed),
        "get_messages" => refs.Values.Any(r => r.Kind == "conversation"),
        "send_message" or "mark_conversation_read" => refs.Values.Any(r => r.Kind == "conversation" && r.Tail != null),
        "open_notification_target" or "mark_notification_read" => refs.Values.Any(r => r.Kind == "notification"),
        _ => Pending.Count == 0
    });
    string Put(Target target)
    {
        var key = $"{target.Kind}_ref_{nonce}_{refs.Count + 1}";
        refs.Add(key, target);
        return key;
    }
    static string Esc(string text) => Uri.EscapeDataString(text);
    static string Id(JsonNode n) => n["id"]?.GetValue<string>() ?? throw new SiteFailure("missing_id");
    static string Safe(string text) => Regex.Replace(text, @"(?i)https?://\S+|\b[0-9a-f]{8}-(?:[0-9a-f]{4}-){3}[0-9a-f]{12}\b", "[hidden]");
    static JsonObject Visible(JsonNode n, params string[] keys)
    {
        var result = new JsonObject();
        foreach (var key in keys)
            if (n[key] is JsonValue v) result[key] = v.TryGetValue<string>(out var text) ? JsonValue.Create(Safe(text)) : v.DeepClone();
        return result;
    }
    static JsonObject Profile(JsonNode n)
    {
        var result = Visible(n, "firstName", "lastName", "nickname", "bio", "city", "jobTitle", "age", "friendsCount", "mutualFriendsCount",
            "photosCount", "isOnline", "lastSeenAt", "isBlocked", "matchPercentage", "isLikedByMe", "isMutual");
        var answers = new JsonArray();
        if ((n["answers"] ?? n["onboarding"]) is JsonArray list)
            foreach (var answer in list.OfType<JsonObject>())
            {
                var item = Visible(answer, "question");
                var selected = new JsonArray();
                if (answer["selected"] is JsonArray values)
                    foreach (var value in values)
                        if ((value is JsonObject ? value["text"] : value) is JsonValue v && v.TryGetValue<string>(out var text)) selected.Add(Safe(text));
                item["selected"] = selected;
                answers.Add(item);
            }
        result["answers"] = answers;
        return result;
    }

    public async Task<ToolResult> Execute(string operation, ToolIntent intent, int version, string? message = null)
    {
        if (executed.TryGetValue(operation, out var cached)) return cached;
        var name = intent.ToolName;
        var args = intent.Arguments;
        site.Tool = name;
        site.Prefix = operation;
        async Task<ToolResult> Result(string status, JsonNode data, string? error = null, bool unknown = false)
        {
            var id = await step.Record(operation + ":tool", "tool_result", new { name, args, data, status, error,
                mappings = refs.Select(x => new { reference = x.Key, x.Value.Kind, x.Value.Id, x.Value.Contact, expires = step.Start.AddSeconds(step.Settings.RefLifetimeSeconds) }) },
                site.LastEvent == Guid.Empty ? step.Trigger : site.LastEvent);
            return executed[operation] = new(status, id, step.Version, data, error, unknown);
        }
        Task<ToolResult> Reject(string code) => Result("rejected", new JsonObject(), code);
        if (version != step.Version || !Catalog.Valid(intent)) return await Reject("invalid_intent");
        Target? target = null;
        foreach (var key in new[] { "card_ref", "conversation_ref", "notification_ref" })
        {
            if (args[key] == null) continue;
            target = Get(args[key]!.ToString());
            if (target == null || target.Kind + "_ref" != key) return await Reject("unknown_reference");
        }
        if (target is { Kind: "card", Viewed: false } && name != "mark_candidate_viewed") return await Reject("card_must_be_viewed_first");
        if (!Available.Contains(name)) return await Reject("unavailable_tool");
        var owner = args["conversation_ref"]?.ToString();
        var cursor = args["cursor"] == null ? null : Get(args["cursor"]!.ToString());
        if (args["cursor"] != null && (cursor?.Kind != "cursor" || cursor.Owner != name + owner)) return await Reject("unknown_cursor");
        if ((target != null || cursor != null) && !step.Recorded.ContainsKey(operation + ":tool"))
        {
            await using var db = step.Store.Open();
            var run = await db.Runs.AsNoTracking().SingleAsync(r => r.RunId == step.Lease.RunId, step.Ct);
            if (step.Store.Now(run) > step.Start.AddSeconds(step.Settings.RefLifetimeSeconds)) return await Reject("expired_reference");
        }
        int limit = args["limit"]?.GetValue<int>() ?? 0;
        var suffix = cursor?.Id ?? "";
        try
        {
            JsonNode result;
            switch (name)
            {
                case "get_feed_batch": case "search_candidates": case "get_view_history":
                    result = await Cards(name, args, limit, suffix); break;
                case "mark_candidate_viewed":
                    var card = args["card_ref"]!.ToString();
                    if (!Pending.Contains(card)) return await Reject("already_viewed");
                    await site.Call("view", Api + "Matching/viewed", HttpMethod.Post, new { userId = target!.Id }, target.Session);
                    target.Viewed = true;
                    Pending.Remove(card);
                    result = Wire.Node(new { card_ref = card, viewed = true });
                    await step.Record(operation + ":viewed", "viewed", result, target.Exposure, target.Id, card);
                    break;
                case "open_profile": result = await Open(target!.Id, args["card_ref"]!.ToString()); break;
                case "get_reaction_state": case "set_reaction": result = await Reaction(target!, args); break;
                case "get_conversations": result = await Conversations(limit, suffix); break;
                case "get_messages": result = await Messages(target!, owner!, limit, suffix); break;
                case "send_message":
                    if (string.IsNullOrWhiteSpace(message) || message.Length > 2000) return await Reject("invalid_message");
                    if (ConversationPolicy.ContainsRealMeetingReference(message))
                        return await Reject("real_meeting_forbidden");
                    result = await Send(target!, owner!, message); break;
                case "mark_conversation_read":
                    if (target!.Tail == null) return await Reject("read_messages_first");
                    await CheckTail(target);
                    await site.Call("read_chat", Chats + "/" + Esc(target.Id) + "/messages/read", HttpMethod.Put);
                    result = Wire.Node(new { read = true });
                    await step.Record(operation + ":read", "conversation_read", result, site.LastEvent, target.Contact, owner);
                    break;
                case "get_notifications": result = await Notifications(limit, suffix); break;
                case "open_notification_target":
                    if (target!.Chat != null)
                    {
                        var chat = new Target("conversation", target.Chat, target.Contact);
                        var key = Put(chat);
                        result = Wire.Node(new { conversation_ref = key, page = await Messages(chat, key, step.Config.Memory.RecentMessages, "") });
                    }
                    else if (target.Contact != null)
                    {
                        var key = Put(new Target("card", target.Contact, target.Contact) { Viewed = true });
                        result = await Open(target.Contact, key);
                    }
                    else return await Reject("no_target");
                    break;
                case "mark_notification_read":
                    await site.Call("read_notification", Notices + "/" + Esc(target!.Id) + "/read", HttpMethod.Post, acceptMissing: true);
                    result = Wire.Node(new { read = true });
                    await step.Record(operation + ":notification_read", "notification_read", result, site.LastEvent, target.Contact, args["notification_ref"]!.ToString());
                    break;
                default: return await Reject("unknown_tool");
            }
            return await Result("succeeded", result);
        }
        catch (SiteFailure ex)
        {
            return await Result(ex.Unknown ? "unknown" : ex.Message == "stale_context" ? "stale_context" : "failed", new JsonObject(), ex.Message, ex.Unknown);
        }
    }

    JsonNode Page(string field, JsonArray items, string? next, string? owner = null)
    {
        var result = new JsonObject { [field] = items, ["has_more"] = next != null };
        if (next != null) result["cursor"] = Put(new Target("cursor", next) { Owner = site.Tool + owner });
        return result;
    }
    async Task<JsonNode> Cards(string name, JsonObject args, int limit, string suffix)
    {
        var query = name switch
        {
            "get_feed_batch" => $"batch?count={limit}" + (MatchSession == null ? "" : "&sessionId=" + Esc(MatchSession)),
            "get_view_history" => $"history?limit={limit}" + suffix,
            _ => $"feed?count={limit}" + string.Concat(args.Where(x => x.Key is not ("cursor" or "limit"))
                .Select(x => "&" + x.Key + "=" + Esc(x.Value!.ToString()))) + suffix
        };
        var response = await site.Call("cards", Api + "Matching/" + query);
        var batch = name == "get_feed_batch";
        if (batch) MatchSession = response.Header("X-Match-Session");
        var items = (batch ? response.Body : response.Body["items"]) as JsonArray ?? throw new SiteFailure("invalid_cards");
        var cards = new JsonArray();
        foreach (var n in items.OfType<JsonObject>().Take(limit))
        {
            var target = new Target("card", Id(n), Id(n)) { Session = batch ? MatchSession : null };
            var key = Put(target);
            var visible = Profile(n);
            visible["card_ref"] = key;
            target.Visible = visible;
            var impression = await step.Record(key + ":impression", "impression", new { source = name, position = cards.Count + 1,
                candidate_set = site.Operation("cards"), visible, cluster_rank = n["clusterRank"] }, site.LastEvent, target.Id, key);
            target.Exposure = impression;
            Pending.Add(key);
            cards.Add(visible);
        }
        string? next = null;
        if (!batch && response.Body["nextCursor"] is { } c) next = "&cursor=" + Esc(c.ToString());
        if (!batch && response.Body["hasMore"]?.GetValue<bool>() == true) next = "&offset=" + response.Body["nextOffset"];
        return Page("cards", cards, next);
    }
    async Task<JsonNode> Open(string contact, string key)
    {
        var result = Profile((await site.Call("profile", Api + "Profile/by-id/" + Esc(contact))).Body);
        result["card_ref"] = key;
        await step.Record(site.Prefix + ":profile", "profile_view", result, site.LastEvent, contact, key);
        return result;
    }
    async Task<JsonNode> Reaction(Target card, JsonObject args)
    {
        var url = Api + "Likes/reaction/" + Esc(card.Id);
        var previous = (await site.Call("previous", url)).Body;
        if (previous["state"]?.ToString() is not ("like" or "dislike" or "none")) throw new SiteFailure("unknown_reaction");
        var actual = previous;
        var state = args["state"]?.ToString();
        var changed = state != null && previous["state"]?.ToString() != state;
        if (changed) actual = (await site.Call("reaction", url, HttpMethod.Put, new { state })).Body;
        if (actual["state"]?.ToString() is not ("like" or "dislike" or "none") || (state != null && actual["state"]?.ToString() != state))
            throw new SiteFailure("reaction_mismatch");
        var result = Visible(actual, "state", "liked", "disliked", "isMutual");
        result["changed"] = changed;
        var key = args["card_ref"]!.ToString();
        var fact = await step.Record(site.Prefix + ":state", changed ? "reaction_set" : "reaction_observed", result, site.LastEvent, card.Id, key);
        if (changed && actual["isMutual"]?.GetValue<bool>() == true)
            await step.Record(site.Prefix + ":match", "match", result, fact, card.Id, key);
        return result;
    }
    static string? Next(SiteResponse response, string field)
    {
        if (response.Header("X-Has-More") != "true" || response.Header("X-Next-Before-" + field) is not { } date ||
            response.Header("X-Next-Before-Id") is not { } id) return null;
        return "&before" + field + "=" + Esc(date) + "&beforeId=" + Esc(id);
    }
    JsonObject Message(JsonNode n)
    {
        var result = Visible(n, "text", "createdAt", "isRead");
        result["mine"] = n["senderId"]?.ToString() == step.Agent.SiteUserId;
        result["attachments"] = (n["attachments"] as JsonArray)?.Count ?? 0;
        return result;
    }
    async Task<JsonNode> Conversations(int limit, string suffix)
    {
        var response = await site.Call("list", Chats + "?limit=" + limit + suffix);
        var items = new JsonArray();
        foreach (var n in response.Body.AsArray().OfType<JsonObject>().Take(limit))
        {
            var contact = n["participantIds"]?.AsArray().Select(i => i?.ToString()).FirstOrDefault(id => id != step.Agent.SiteUserId);
            if (string.IsNullOrEmpty(contact)) continue;
            var key = Put(new Target("conversation", Id(n), contact));
            var visible = Visible(n, "createdAt");
            visible["conversation_ref"] = key;
            if (n["lastMessage"] is JsonObject last) visible["last_message"] = Message(last);
            try
            {
                var profile = await site.Call("peer" + items.Count, Api + "Profile/by-id/" + Esc(contact));
                visible["peer"] = Visible(profile.Body, "firstName", "lastName", "nickname", "isOnline", "lastSeenAt");
            }
            catch (SiteFailure) { visible["peer_unavailable"] = true; }
            Get(key)!.Visible = visible["peer"];
            await step.Record(key + ":chat", "conversation_observed", visible, site.LastEvent, contact, key);
            items.Add(visible);
        }
        return Page("conversations", items, Next(response, "ActivityAt"));
    }
    static string Tail(JsonArray messages) => messages.Count > 0 ? Id(messages[^1]!) : "";
    async Task<JsonNode> Messages(Target chat, string key, int limit, string suffix)
    {
        var cap = Math.Min(limit, step.Config.Memory.RecentMessages);
        var response = await site.Call("messages", Chats + "/" + Esc(chat.Id) + "/messages?limit=" + cap + suffix);
        var messages = response.Body.AsArray();
        if (suffix == "") chat.Tail = Tail(messages);
        var items = new JsonArray();
        foreach (var n in messages.OfType<JsonObject>().TakeLast(cap))
        {
            var message = Message(n);
            await step.Record(site.Prefix + ":message:" + items.Count, "message_observed", message, site.LastEvent, chat.Contact, key);
            items.Add(message);
        }
        var page = Page("messages", items, Next(response, "CreatedAt"), key);
        page["conversation_ref"] = key;
        if (chat.Contact != null) page["memory"] = await Memory.Context(step, chat.Contact);
        return page;
    }
    async Task CheckTail(Target chat)
    {
        var fresh = await site.Call("tail", Chats + "/" + Esc(chat.Id) + "/messages?limit=1", fresh: true);
        if (Tail(fresh.Body.AsArray()) != chat.Tail) throw new SiteFailure("stale_context");
    }
    async Task<JsonNode> Send(Target chat, string key, string text)
    {
        if (chat.Tail == null) throw new SiteFailure("read_messages_first");
        var prior = await site.Previous("send");
        if (prior == null || prior.Status == "failed") await CheckTail(chat);
        var response = await site.Call("send", Chats + "/" + Esc(chat.Id) + "/messages", HttpMethod.Post,
            new { text, clientOperationId = site.MessageKey });
        if (response.Body["senderId"]?.ToString() != step.Agent.SiteUserId || response.Body["text"]?.ToString() != text.Trim())
            throw new SiteFailure("unconfirmed_message", true);
        var result = Message(response.Body);
        await step.Record(site.Prefix + ":sent", "message_sent", result, site.LastEvent, chat.Contact, key);
        return result;
    }
    // Routing metadata is retained for the controller, but is deliberately not
    // included in Data and therefore never exposed to the language model.
    public List<NotificationSignal> Signals { get; } = [];
    async Task<JsonNode> Notifications(int limit, string suffix)
    {
        var response = await site.Call("notices", Notices + "?limit=" + limit + suffix);
        var items = new JsonArray();
        string? before = null;
        foreach (var n in response.Body.AsArray().OfType<JsonObject>().Take(limit))
        {
            JsonObject payload = new();
            try { payload = JsonNode.Parse(n["payloadJson"]?.ToString() ?? "{}") as JsonObject ?? new(); }
            catch (System.Text.Json.JsonException) { }
            var type = n["type"]?.ToString() ?? "unknown";
            var origin = payload["origin"]?.ToString() ?? "unknown";
            var priority = payload["priority"]?.ToString() ?? "normal";
            var wakeReason = payload["wake_reason"]?.ToString();
            var contact = (payload["senderId"] ?? payload["fromUserId"])?.ToString();
            var target = new Target("notification", Id(n), contact) { Chat = payload["conversationId"]?.ToString() };
            var key = Put(target);
            var data = Visible(payload, "fromNickname", "fromFirstName", "fromLastName", "text");
            before = n["createdAt"]?.ToString();
            data["created_at"] = before;
            data["type"] = Safe(type);
            var signal = data.DeepClone();
            data["notification_ref"] = key;
            var id = await step.Record(key + ":notice", "notification_observed", data, site.LastEvent, contact, key);
            Signals.Add(new NotificationSignal(target.Id, type, signal, id, origin, priority, wakeReason));
            items.Add(data);
        }
        return Page("notifications", items, items.Count == limit && before != null ? "&before=" + Esc(before) : null);
    }
}
