using Microsoft.EntityFrameworkCore;
using SimulationService.Contracts;
using SimulationService.Domain;
using SimulationService.Infrastructure;
using SimulationService.Infrastructure.Bridge;
using System.Net;
using System.Text.Json.Nodes;
using System.Text;
using Xunit;

namespace TInterestAPI.Tests.SimulationService;

public sealed partial class SimulationSliceTests
{
    sealed class Scenario : HttpMessageHandler
    {
        public string Mode = "feed";
        public int ModelCalls, Views, Puts, Sends, Reads, Choices;
        public bool BreakAfterViews;
        public Queue<HttpStatusCode> ProviderReplies = new();
        public string State = "none";
        public string LoginId = "actor-id";
        public JsonNode? LastModelPayload;
        public Func<Choice, Choice> ModelAnswer = choice => choice;
        public List<string> Requests = [];
        public List<string> Operations = [];
        static HttpResponseMessage Reply(object data, HttpStatusCode code = HttpStatusCode.OK) => new(code)
            { Content = new StringContent(System.Text.Json.JsonSerializer.Serialize(data), Encoding.UTF8, "application/json") };
        static object Chat(string id) => new { id, senderId = "peer-id", text = "prior message", attachments = new[] { new { url = "private-url" } } };
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken ct)
        {
            var path = req.RequestUri!.AbsolutePath;
            if (path == "/completions")
            {
                ModelCalls++;
                if (ProviderReplies.TryDequeue(out var code) && code != HttpStatusCode.OK) return Reply(new { }, code);
                if (Mode == "provider_error" || BreakAfterViews && Views > 0) return Reply(new { }, HttpStatusCode.ServiceUnavailable);
                var body = await req.Content!.ReadAsStringAsync(ct);
                LastModelPayload = JsonNode.Parse(body)!;
                var user = LastModelPayload["messages"]![1]!["content"]!.GetValue<string>();
                Requests.Add(user);
                var input = JsonNode.Parse(user)!;
                var stage = input["stage"]!.ToString();
                var context = input["context"]!;
                var observations = context["untrusted_content"]!.AsArray();
                var first = observations.Count > 0 ? observations[0]!["data"] : null;
                var card = first?["cards"]?[0]?["card_ref"]?.ToString();
                var chat = first?["conversations"]?[0]?["conversation_ref"]?.ToString();
                var c = new Choice("test", 0.8, 0.2);
                if (Mode == "invalid") return Reply(new { choices = new[] { new { message = new { content = "{}" } } } });
                var result = stage switch
                {
                    "route" => c with { FirstRole = "approach" },
                    "motive" => c with { Proposal = "test" },
                    "assess" => c with { Assessments = context["pending_cards"]!.AsArray().Select(v => new Assessment(v!.ToString(), "ok", "test")).ToArray() },
                    _ when Mode == "leave" => c with { FinalAction = "wait", Behavior = "left" },
                    _ when Mode == "wait" => c with { FinalAction = "wait", Behavior = "idle", NextSeconds = 600 },
                    _ when Mode is "history" or "search" => Choices++ switch
                    {
                        0 => c with { Observation = new(Mode == "history" ? "get_view_history" : "search_candidates", new() { ["limit"] = 2 }) },
                        1 when card != null => c with { Observation = new("get_reaction_state", new() { ["card_ref"] = card }) },
                        _ => c with { FinalAction = "wait", Behavior = "idle", NextSeconds = 600 }
                    },
                    _ when Mode == "notice" => Choices++ switch
                    {
                        0 => c with { Observation = new("get_notifications", new() { ["limit"] = 5 }) },
                        1 => c with { Observation = new("open_notification_target", new() { ["notification_ref"] = first!["notifications"]![0]!["notification_ref"]!.ToString() }) },
                        _ => c with { FinalAction = "mark_notification_read", Arguments = new() { ["notification_ref"] = first!["notifications"]![0]!["notification_ref"]!.ToString() }, Behavior = "idle", NextSeconds = 600 }
                    },
                    _ when Mode is "stale" or "send" or "read" => Choices++ switch
                    {
                        0 => c with { Observation = new("get_conversations", new() { ["limit"] = 1 }) },
                        1 => c with { Observation = new("get_messages", new() { ["conversation_ref"] = chat, ["limit"] = 5 }) },
                        _ => c with { FinalAction = Mode == "read" ? "mark_conversation_read" : "send_message",
                            Arguments = new() { ["conversation_ref"] = chat }, Text = Mode == "read" ? null : "reply",
                            Behavior = "idle", NextSeconds = 600 }
                    },
                    _ => Choices++ switch
                    {
                        0 => c with { Observation = new("get_feed_batch", new() { ["limit"] = 4 }) },
                        1 => c with { Observation = new("open_profile", new() { ["card_ref"] = card }) },
                        2 => c with { RequestedRole = "avoidance" },
                        3 => c with { RequestedRole = "approach" },
                        _ => c with { FinalAction = "set_reaction", Arguments = new() { ["card_ref"] = card, ["state"] = "like" },
                            Behavior = "idle", NextSeconds = 600, Updates = [new("contact.trust", "increase", 0.5, "test", card)],
                            Memories = [new(card!, "shared hobby", "music", "positive", 0.9)] }
                    }
                };
                return Reply(new { id = "request", choices = new[] { new { message = new { content = Wire.Json(ModelAnswer(result)) } } },
                    usage = new { prompt_tokens = 20, completion_tokens = 10 } });
            }
            Operations.Add(path);
            if (path == "/api/Account/login") return Reply(new { userId = Mode == "wrong_account" ? "other" : LoginId, token = "private-token", isOnboardingCompleted = true });
            Assert.Equal("private-token", req.Headers.Authorization!.Parameter);
            var cards = Enumerable.Range(1, 4).Select(n => new { id = "site-user-" + n, firstName = "Alice", avatarUrl = "private-url",
                answers = new[] { new { questionId = 99, question = "Hobby", selected = new[] { "music" } } }, matchPercentage = 80 }).ToArray();
            if (path == "/api/Matching/batch")
            {
                var r = Reply(cards);
                r.Headers.Add("X-Match-Session", "private-match");
                return r;
            }
            if (path is "/api/Matching/feed" or "/api/Matching/history") return Reply(new { items = cards, nextCursor = "private-cursor" });
            if (path == "/api/Matching/viewed")
            {
                if (Mode == "feed") Assert.Equal("private-match", req.Headers.GetValues("X-Match-Session").Single());
                Views++;
                return Reply(new { });
            }
            if (path.StartsWith("/api/Profile/")) return Reply(new { firstName = "Alice", isOnline = true, lastSeenAt = "yesterday", photos = new[] { "private-url" } });
            if (path.StartsWith("/api/Likes/"))
            {
                if (req.Method == HttpMethod.Put)
                {
                    State = "like";
                    Puts++;
                    if (Mode == "feed") throw new HttpRequestException("response lost");
                }
                return Reply(new { state = State, isMutual = State == "like" });
            }
            if (path == "/api/conversations") return Reply(new[] { new { id = "chat-id", participantIds = new[] { "actor-id", "peer-id" }, lastMessage = Chat("message-id") } });
            if (path.EndsWith("/messages"))
            {
                if (req.Method == HttpMethod.Get) return Reply(new[] { Chat(Mode == "stale" && req.RequestUri.Query == "?limit=1" ? "changed-id" : "message-id") });
                Sends++;
                var sent = JsonNode.Parse(await req.Content!.ReadAsStringAsync(ct))!;
                Assert.NotNull(sent["clientOperationId"]);
                return Reply(new { id = "sent-id", senderId = "actor-id", text = sent["text"]!.ToString() });
            }
            if (path == "/api/notifications") return Reply(new[] { new { id = "notice-id", type = "message_received",
                payloadJson = """{"conversationId":"chat-id","senderId":"peer-id","text":"new"}""" } });
            if (path.EndsWith("/read")) { Reads++; return Reply(new { }); }
            throw new InvalidOperationException(path);
        }
    }

    [Fact]
    public async Task Four_cards_profile_debate_reconciliation_and_export()
    {
        var run = await store.Create(config);
        await controller.Handle(await Claim(run));
        await using var db = store.Open();
        var session = await db.DecisionSessions.SingleAsync(s => s.RunId == run);
        Assert.Equal("completed", session.Status);
        Assert.Equal(1, await db.DecisionRounds.CountAsync(r => r.SessionId == session.SessionId));
        Assert.Equal(4, site.Views);
        Assert.Equal(1, site.Puts);
        var events = await db.Events.Where(e => e.RunId == run).OrderBy(e => e.SequenceNo).ToArrayAsync();
        Assert.Equal(Enumerable.Range(1, events.Length).Select(i => (long)i), events.Select(e => e.SequenceNo));
        foreach (var type in new[] { "impression", "card_exposed", "viewed", "attention_decision" })
            Assert.Equal(4, events.Count(e => e.EventType == type && e.CausationEventId.HasValue));
        foreach (var type in new[] { "reaction_set", "match", "reconciliation", "profile_view", "memory_update" })
            Assert.Single(events, e => e.EventType == type);
        var inputs = string.Join(" ", site.Requests);
        foreach (var hidden in new[] { "site-user-", "private-", "questionId", "actor-id", "mock-password" }) Assert.DoesNotContain(hidden, inputs);
        Assert.Contains("music", inputs);
        Assert.Equal(4, await db.ContactMemories.CountAsync(m => m.AgentId == session.AgentId));
        Assert.Equal(site.ModelCalls * 30, (await db.Runs.SingleAsync(r => r.RunId == run)).TokensUsed);
        var dir = Path.Combine(Path.GetTempPath(), "simulation-test-" + run);
        await Export.Write(store, run, dir);
        var export = string.Join("", Directory.GetFiles(dir).Select(File.ReadAllText));
        Assert.DoesNotContain("mock-password", export);
        Assert.DoesNotContain("private-token", export);
        Assert.Contains(session.SessionId.ToString(), File.ReadAllText(Path.Combine(dir, "calls.jsonl")));
        Assert.Equal(events.Length, File.ReadLines(Path.Combine(dir, "events.jsonl")).Count());
    }
    [Theory]
    [InlineData("openai", "max_completion_tokens", "max_tokens")]
    [InlineData("openai-compatible", "max_tokens", "max_completion_tokens")]
    public async Task Chat_completion_uses_only_the_provider_token_limit(string provider, string limit, string omitted)
    {
        site.Mode = "wait";
        var run = await store.Create(config with
        {
            Settings = config.Settings with { Provider = provider, MaxOutputTokens = 4096 },
            Roles = config.Roles.ToDictionary(kv => kv.Key, kv => kv.Value with { Model = "gpt-6-luna" })
        });
        await controller.Handle(await Claim(run));
        var request = site.LastModelPayload!.AsObject();
        Assert.Equal("gpt-6-luna", request["model"]!.ToString());
        Assert.Equal(4096, request[limit]!.GetValue<int>());
        Assert.False(request.ContainsKey(omitted));
        Assert.Equal("json_object", request["response_format"]!["type"]!.ToString());
    }

    [Theory]
    [InlineData("stale", 10, "choose", 0, "stale")]
    [InlineData("send", 10, "choose", 1, "completed")]
    [InlineData("send", 2, "final", 1, "completed")]
    public async Task Decision_writes_the_reply_and_chat_tail_is_rechecked(string mode, int observations, string stage, int sends, string status)
    {
        site.Mode = mode;
        var run = await store.Create(config with { Settings = config.Settings with { MaxObservations = observations } });
        await controller.Handle(await Claim(run));
        await using var db = store.Open();
        var session = await db.DecisionSessions.SingleAsync(s => s.RunId == run);
        Assert.Equal(status, session.Status);
        Assert.Equal(sends, site.Sends);
        var calls = await db.ModelCalls.Where(m => m.SessionId == session.SessionId).OrderBy(m => m.Step).ToListAsync();
        Assert.Equal(["decision", "approach", "decision", "decision", "decision"], calls.Select(c => c.RoleName));
        var decision = Wire.Read<Choice>(calls[^1].ResponseJson!);
        Assert.Equal("reply", decision.Text);
        Assert.Equal("send_message", decision.FinalAction);
        var request = Wire.Read<ModelCallRequest>(calls[^1].RequestJson);
        Assert.Equal(stage, request.Stage);
        var page = request.Context["untrusted_content"]![1]!["data"]!;
        Assert.Equal(decision.Arguments!["conversation_ref"]!.ToString(), page["conversation_ref"]!.ToString());
        Assert.NotNull(page["memory"]);
        Assert.NotNull(request.Context["snapshot"]!["persona"]);
        Assert.Equal("approach", request.Context["positions"]![0]!["role"]!.ToString());
        Assert.Equal(sends, await db.Events.CountAsync(e => e.RunId == run && e.EventType == "message_sent"));
        Assert.Contains("prior message", site.Requests.Last());
        foreach (var hidden in new[] { "chat-id", "peer-id", "message-id", "private-url" }) Assert.DoesNotContain(hidden, site.Requests.Last());
        if (mode == "stale") Assert.NotNull(await queue.Claim(run, 10));
    }

    [Theory]
    [InlineData("send", "missing")]
    [InlineData("send", "blank")]
    [InlineData("send", "too_long")]
    [InlineData("send", "in_arguments")]
    [InlineData("read", "unexpected")]
    [InlineData("wait", "unexpected")]
    [InlineData("wait", "motive")]
    public async Task Invalid_message_text_is_rejected_before_any_write(string mode, string fault)
    {
        site.Mode = mode;
        site.ModelAnswer = choice =>
        {
            if (fault == "motive") return choice.Proposal == null ? choice : choice with { Text = "unexpected" };
            if (choice.FinalAction == null) return choice;
            return fault switch
            {
                "missing" => choice with { Text = null },
                "blank" => choice with { Text = " \t" },
                "too_long" => choice with { Text = new string('a', 2001) },
                "in_arguments" => choice with { Arguments = new() { ["conversation_ref"] = choice.Arguments!["conversation_ref"]!.ToString(), ["text"] = "extra" } },
                _ => choice with { Text = "unexpected" }
            };
        };
        var run = await store.Create(config);
        var lease = await Claim(run);
        await Assert.ThrowsAsync<ModelOutputException>(() => controller.Handle(lease));
        await using var db = store.Open();
        var session = await db.DecisionSessions.SingleAsync(s => s.RunId == run);
        Assert.Equal(6, await db.ModelCalls.CountAsync(c => c.SessionId == session.SessionId && c.Status == "invalid_response"));
        Assert.Equal(0, site.Sends + site.Reads);
        Assert.Equal(RunStatus.Running, (await db.Runs.SingleAsync(r => r.RunId == run)).Status);
        Assert.False(await db.Events.AnyAsync(e => e.RunId == run && e.EventType == "decision"));
    }
}
