using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace SimulationService.Contracts;

public static class Wire
{
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.Create(System.Text.Unicode.UnicodeRanges.All),
        MaxDepth = 32
    };
    public static string Json<T>(T value) => JsonSerializer.Serialize(value, Options);
    public static T Read<T>(string text) => JsonSerializer.Deserialize<T>(text, Options) ?? throw new JsonException();
    public static JsonNode Node(object value) => JsonSerializer.SerializeToNode(value, Options)!;
    public static void Check(bool valid, string code)
    {
        if (!valid) throw new InvalidDataException(code);
    }
}

public record Role(string Model, string Prompt, Dictionary<string, string>? Stages = null, string? Version = null);
public record ToolDescription(string Description, string Example, int? MaxCalls = null);
public record Persona(string SiteUserId, string SecretRef, JsonObject Biography, string Goal,
    Dictionary<string, double> Initial, string Behavior = "active", int StartAfterSeconds = 0);
public record Weight(double Value, double Min, double Max, int Changes = 0);
public record MemoryPolicy(Dictionary<string, double> Importance, Dictionary<string, Weight> Parameters,
    double DiminishingPower, double SaturationPower, double HalfLifeHours, double DetailThreshold,
    double SummaryThreshold, int GroupMinutes, int MaxMemories, int RecentMessages, int SummaryChars,
    double? MessageHalfLife = null, double? GeneratedDetailHalfLife = null);
public record Settings(string Version, string Provider, string ModelUrl, string KeyRef, string SiteUrl,
    string MessengerUrl, string NotificationUrl, long TokenBudget, int Rpm, int MaxOutputTokens,
    int Parallelism = 10, int MaxRounds = 4, int MaxObservations = 10, int PollSeconds = 60,
    int RetryDelayMs = 1000, int TimeoutSeconds = 60, int MaxRepeated = 3, int MaxSteps = 100,
    int RefLifetimeSeconds = 1800, string ToolVersion = "1", string EventSchema = "1",
    int MaxRoleCalls = 32, int MaxWallSeconds = 600, string PersonaVersion = "1", string SiteApiVersion = "1",
    int UtcOffsetMinutes = 0, int MaxDebateMessages = 6, int MaxCardsPerSession = 100,
    int MaxRepeatedIntent = 2, double DebateConfidenceThreshold = 0.68,
    double DebateUncertaintyThreshold = 0.35);
public record Experiment(Settings Settings, Persona[] Agents, Dictionary<string, Role> Roles,
    Dictionary<string, ToolDescription> Tools, MemoryPolicy Memory)
{
    public static readonly string[] RoleNames = ["decision", "approach", "avoidance"];
    public static readonly string[] Signals = ["impression", "card_exposed", "viewed", "profile_view", "attention_decision",
        "reaction_set", "match", "conversation_observed", "message_observed", "message_sent", "notification_observed",
        "notification_read", "conversation_read", "reaction_observed", "decision"];
    public static readonly string[] Factors = ["user_sensitivity", "context_relevance", "emotional_impact", "goal_alignment",
        "novelty", "confirmation", "causal_discount", "time_decay", "retrieval_priority", "state_update_gain", "model_adjustment"];
    public static readonly string[] Behaviors = ["active", "idle", "pause_search", "pause_platform", "left", "deleted"];
    public static Experiment Load(string directory)
    {
        T FileOf<T>(string file)
        {
            try { return Wire.Read<T>(File.ReadAllText(Path.Combine(directory, file + ".json"))); }
            catch (JsonException ex) { throw new InvalidDataException($"{file}.json: invalid or missing value at {ex.Path}", ex); }
        }
        var config = new Experiment(FileOf<Settings>("settings"), FileOf<Persona[]>("agents"),
            FileOf<Dictionary<string, Role>>("roles"), FileOf<Dictionary<string, ToolDescription>>("tools"), FileOf<MemoryPolicy>("memory"));
        config.Validate();
        return config;
    }

    public void Validate()
    {
        var s = Settings;
        static bool Filled(string x) => !string.IsNullOrWhiteSpace(x);
        static bool Secret(string x) => Regex.IsMatch(x, "^[A-Z_][A-Z_0-9]{1,127}$");
        foreach (var url in new[] { s.SiteUrl, s.MessengerUrl, s.NotificationUrl, s.ModelUrl })
            Wire.Check(Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme is "http" or "https" &&
                u.UserInfo == "" && u.Query == "" && u.Fragment == "", "invalid_endpoint");
        Wire.Check(Secret(s.KeyRef) && Filled(s.Provider) && Filled(s.Version) && Filled(s.ToolVersion) && Filled(s.EventSchema), "invalid_manifest");
        Wire.Check(s.UtcOffsetMinutes is >= -840 and <= 840, "invalid_utc_offset_minutes");
        Wire.Check(s.TokenBudget > 0 && s.Rpm > 0 && s.Parallelism is >= 1 and <= 20 && s.MaxRounds is >= 1 and <= 4 &&
            s.MaxObservations is >= 1 and <= 100 && s.MaxOutputTokens is > 0 and <= 65536 && s.PollSeconds >= 1 &&
            s.TimeoutSeconds is > 0 and <= 600 && s.RetryDelayMs is >= 0 and <= 60000 && s.MaxRepeated > 0 &&
            s.MaxSteps > 0 && s.RefLifetimeSeconds > 0 && s.MaxRoleCalls >= 5 && s.MaxWallSeconds > 0 &&
            s.MaxDebateMessages is >= 2 and <= 12 && s.MaxCardsPerSession is >= 5 and <= 1000 &&
            s.MaxRepeatedIntent is >= 1 and <= 10 && s.DebateConfidenceThreshold is >= 0 and <= 1 &&
            s.DebateUncertaintyThreshold is >= 0 and <= 1, "invalid_limits");
        Wire.Check(Agents.Length > 0 && Agents.Select(a => a.SiteUserId).Distinct().Count() == Agents.Length &&
            Agents.Select(a => a.SecretRef).Distinct().Count() == Agents.Length, "duplicate_or_missing_agents");
        foreach (var a in Agents)
        {
            Wire.Check(Filled(a.SiteUserId) && Secret(a.SecretRef) && a.SecretRef != s.KeyRef && a.Biography.Count > 0 && Filled(a.Goal) &&
                Behaviors.Contains(a.Behavior) && a.StartAfterSeconds >= 0, "invalid_agent");
            Wire.Check(!Regex.IsMatch(a.Biography.ToJsonString(), "\\\"(password|token|jwt|email|secret_ref|site_user_id|api_key)\\\"\\s*:", RegexOptions.IgnoreCase), "private_biography_field");
            foreach (var (key, value) in a.Initial)
                Wire.Check((Memory.Parameters.TryGetValue(key, out var spec) && value >= spec.Min && value <= spec.Max) || (key.StartsWith("event.") && Signals.Contains(key[6..]) && value is >= 0 and <= 1), "invalid_initial:" + key);
        }
        Wire.Check(Roles.Count == RoleNames.Length && RoleNames.All(k => Roles.TryGetValue(k, out var r) && Filled(r.Model) && Filled(r.Prompt)), "invalid_roles");
        Wire.Check(Tools.Count == Catalog.Fields.Count && Catalog.Fields.Keys.All(k => Tools.TryGetValue(k, out var t) && Filled(t.Description) && Filled(t.Example) && t.MaxCalls is null or > 0), "invalid_tools");
        var m = Memory;
        Wire.Check(m.Importance.Count == Signals.Length && Signals.All(k => m.Importance.TryGetValue(k, out var x) && x is >= 0 and <= 1) && Factors.All(m.Parameters.ContainsKey), "missing_weights");
        foreach (var (key, w) in m.Parameters)
            Wire.Check(w.Min >= 0 && w.Min < w.Max && w.Max <= 1 && w.Value >= w.Min && w.Value <= w.Max && w.Changes == 0 && Filled(key), "invalid_parameter:" + key);
        Wire.Check(m.DiminishingPower > 0 && m.SaturationPower > 0 && m.HalfLifeHours > 0 && m.SummaryThreshold >= 0 &&
            m.DetailThreshold > m.SummaryThreshold && m.DetailThreshold <= 1 && m.GroupMinutes > 0 && m.MaxMemories > 0 &&
            m.RecentMessages is > 0 and <= 100 && m.SummaryChars > 0 &&
            m.MessageHalfLife is null or > 0 &&
            m.GeneratedDetailHalfLife is null or > 0, "invalid_memory");
    }
}

public record ToolIntent(string ToolName, JsonObject Arguments);
public record Assessment(string CardRef, string Evaluation, string Reason);
public record Adjustment(string Parameter, string Direction, double Strength, string Reason, string? ContactRef = null);
public record Recall(string SourceRef, string Summary, string Topic, string Sentiment, double Relevance);
public record ParameterReview(string Parameter, string Decision, double Strength, string Reason, string? ContactRef = null);
public record GeneratedDetail(string Summary, string Topic, double Relevance, string? Sentiment = null);
public record Choice(string Reason, double Confidence, double Uncertainty, string? FirstRole = null,
    string? RequestedRole = null, ToolIntent? Observation = null, string? FinalAction = null, JsonObject? Arguments = null,
    string? Behavior = null, int? NextSeconds = null, string? Goal = null, string? Text = null,
    Assessment[]? Assessments = null, Adjustment[]? Updates = null, Recall[]? Memories = null,
    string[]? Options = null, string[]? Factors = null, string? ExpectedOutcome = null, string? Proposal = null,
    string? Evidence = null, string? GoalAssessment = null, string? ObservationSummary = null,
    bool? NeedsSecondOpinion = null, string? Position = null, string? Consensus = null,
    ParameterReview[]? ParameterReview = null, GeneratedDetail[]? GeneratedDetails = null);
public record ModelCallRequest(Guid RunId, Guid AgentId, Guid SessionId, string ManifestId, int ContextVersion,
    string RoleName, string Stage, string PromptVersion, string ToolSchemaVersion, JsonNode Context,
    string? ValidationError = null);
public record ToolResult(string Status, Guid ToolCallId, int ContextVersion, JsonNode Data, string? TechnicalCode = null,
    bool ReconciliationRequired = false);
