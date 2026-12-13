using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using AgentSandbox.Policies;
using AgentSandbox.Models;
using AgentSandbox.Memory;
using AgentSandbox.Snapshots;
using AgentSandbox.Scheduling;

if (args.Length == 5 && args[0] == "swarm")
{
    try { return await SwarmCommand.ExecuteAsync(args[1], args[2], args[3], args[4], RunAsync); }
    catch (Exception ex) when (ex is IOException or InvalidDataException or JsonException or ArgumentException)
    {
        Console.Error.WriteLine($"Unable to start swarm: {ex.Message}");
        return 2;
    }
}

if (args.Length == 4 && args[0] == "export")
{
    if (!Guid.TryParse(args[1], out var exportRunId))
    {
        Console.Error.WriteLine("Export run ID must be a UUID.");
        return 2;
    }
    var export = await AgentSandbox.Export.RunExporter.ExportAsync(
        exportRunId,
        Path.GetFullPath(args[2]),
        Path.GetFullPath(args[3]));
    Console.WriteLine($"Exported run {exportRunId}: valid={export.ValidRows}, invalid={export.InvalidRows}, duplicate_ids={export.DuplicateEventIds}.");
    return export.InvalidRows == 0 ? 0 : 1;
}

if (args.Length != 2 || args[0] is not ("run" or "model-smoke") || args[1] is "-h" or "--help")
{
    Console.WriteLine("Usage: dotnet run --project backend/AgentSandbox -- <run|model-smoke> <config.json>");
    Console.WriteLine("       dotnet run --project backend/AgentSandbox -- export <run-id> <artifact-dir> <output-dir>");
    Console.WriteLine("       dotnet run --project backend/AgentSandbox -- swarm <matrix.json> <condition> <run-dir> <shared-token-ledger>");
    return args.Length == 2 && args[1] is "-h" or "--help" ? 0 : 2;
}

return await RunAsync(args[0], args[1], null, null);

static async Task<int> RunAsync(string command, string path, RunnerConfig? suppliedConfig, SwarmRuntime? swarm)
{
    var configPath = Path.GetFullPath(path);
    if (!File.Exists(configPath))
    {
        Console.Error.WriteLine($"Config file not found: {configPath}");
        return 2;
    }

    var config = suppliedConfig ?? JsonSerializer.Deserialize<RunnerConfig>(
        await File.ReadAllTextAsync(configPath),
        new JsonSerializerOptions(JsonSerializerDefaults.Web));
    if (config is null ||
        !Uri.TryCreate(config.ApiBaseUrl, UriKind.Absolute, out var apiBase) ||
        !IsSandboxEndpoint(apiBase, 17031) ||
        string.IsNullOrWhiteSpace(config.AgentId) ||
        string.IsNullOrWhiteSpace(config.CohortId) ||
        string.IsNullOrWhiteSpace(config.PolicyVersion) ||
        string.IsNullOrWhiteSpace(config.ManifestPath) ||
        string.IsNullOrWhiteSpace(config.PersonaFile) ||
        string.IsNullOrWhiteSpace(config.EmailEnv) ||
        string.IsNullOrWhiteSpace(config.PasswordEnv) ||
        string.IsNullOrWhiteSpace(config.InternalApiKeyEnv) ||
        config.Count is < 1 or > 100 ||
        config.MaxBatches is < 1 or > 20 ||
        config.ReplyCooldownSeconds is < 0 or > 86_400 ||
        config.MaxMessagesPerConversation is < 1 or > 100 ||
        config.DurationSeconds is < 1 or > 86_400)
    {
        Console.Error.WriteLine("Config is invalid. Check URLs, agent, environment-variable names and limits.");
        return 2;
    }

    if (command == "model-smoke")
    {
        var ai = config.Ai;
        var endpoint = ai is null ? null : Environment.GetEnvironmentVariable(ai.BaseUrlEnv);
        var key = ai is null ? null : Environment.GetEnvironmentVariable(ai.ApiKeyEnv);
        if (ai is null || !TryModelEndpoint(endpoint, out var baseUri) ||
            string.IsNullOrWhiteSpace(key))
        {
            Console.Error.WriteLine("Model smoke requires the configured endpoint and API key environment variables.");
            return 2;
        }
        if (!baseUri.AbsoluteUri.EndsWith('/'))
            baseUri = new Uri(baseUri.AbsoluteUri + "/");
        var smokeBudget = new TokenBudget(
            Math.Min(ai.MaxTotalTokens, 15_000_000),
            Path.Combine(Path.GetDirectoryName(configPath)!, "artifacts", "ai-token-budget.txt"));
        using var smokeHttp = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
        { Timeout = TimeSpan.FromSeconds(ai.TimeoutSeconds) };
        var smokeModel = new OpenAiCompatibleAgentModel(
            smokeHttp,
            new AgentModelOptions
            {
                BaseUri = baseUri,
                ModelId = ai.ModelId,
                ApiKey = key,
                PromptVersion = ai.PromptVersion,
                MaxOutputTokens = Math.Min(ai.MaxOutputTokens, 1024),
                ReasoningEffort = ai.ReasoningEffort,
                MaxTotalTokens = Math.Min(ai.MaxTotalTokens, 15_000_000)
            },
            smokeBudget);
        AgentModelResult smokeResult;
        try
        {
            smokeResult = await smokeModel.DecideAsync(
                new AgentModelInput(
                    "smoke-agent",
                    """{"type":"curious","speech_style":"warm"}""",
                    """{"goal":"a respectful conversation"}""",
                    """{"first_name":"Synthetic","bio":"Enjoys hiking and books","answers":{"1":[10]}}""",
                    "No previous conversations.",
                    null,
                    ai.PromptVersion),
                CancellationToken.None);
        }
        catch (HttpRequestException ex)
        {
            Console.Error.WriteLine($"Model smoke failed: HTTP {((int?)ex.StatusCode)?.ToString() ?? "unavailable"}.");
            return 1;
        }
        Console.WriteLine($"Model smoke completed: decision={smokeResult.Decision}, fallback={smokeResult.UsedFallback}, input_tokens={smokeResult.InputTokens}, output_tokens={smokeResult.OutputTokens}, budget_used={smokeBudget.Used}.");
        return smokeResult.UsedFallback ? 1 : 0;
    }

    var email = config.ManifestEmail ?? Environment.GetEnvironmentVariable(config.EmailEnv);
    var password = Environment.GetEnvironmentVariable(config.PasswordEnv);
    var internalKey = Environment.GetEnvironmentVariable(config.InternalApiKeyEnv);
    if (string.IsNullOrWhiteSpace(email) ||
        string.IsNullOrWhiteSpace(password) ||
        string.IsNullOrWhiteSpace(internalKey))
    {
        Console.Error.WriteLine("Agent credentials and internal API key must be set in the named environment variables.");
        return 2;
    }

    var manifestPath = Path.GetFullPath(config.ManifestPath, Path.GetDirectoryName(configPath)!);
    var personaPath = Path.GetFullPath(config.PersonaFile, Path.GetDirectoryName(configPath)!);
    if (!File.Exists(manifestPath) || !File.Exists(personaPath))
    {
        Console.Error.WriteLine("Agent manifest or persona file was not found.");
        return 2;
    }
    var manifest = JsonSerializer.Deserialize<AgentManifest>(
        await File.ReadAllTextAsync(manifestPath),
        new JsonSerializerOptions(JsonSerializerDefaults.Web));
    var personas = JsonSerializer.Deserialize<PersonaCatalog>(
        await File.ReadAllTextAsync(personaPath),
        new JsonSerializerOptions(JsonSerializerDefaults.Web));
    var manifestAgent = manifest?.Agents.SingleOrDefault(agent => agent.AgentId == config.AgentId);
    var persona = personas?.Agents.SingleOrDefault(agent => agent.AgentId == config.AgentId);
    if (manifestAgent is null || persona is null ||
        manifestAgent.PersonaVersion != (personas?.SchemaVersion ?? 0) ||
        !email.Equals($"{config.AgentId}@sandbox.invalid", StringComparison.OrdinalIgnoreCase))
    {
        Console.Error.WriteLine("Agent must exist in both the persona catalog and the account manifest with matching versions.");
        return 2;
    }
    if (!string.Equals(manifestAgent.Email, email, StringComparison.OrdinalIgnoreCase))
    {
        Console.Error.WriteLine("The configured account email does not match the selected agent manifest.");
        return 2;
    }

    var runId = config.RunId == Guid.Empty ? Guid.NewGuid() : config.RunId;
    var outputTemplate = config.OutputJsonl.Replace("{agentId}", config.AgentId, StringComparison.Ordinal);
    var outputPath = Path.GetFullPath(outputTemplate, Path.GetDirectoryName(configPath)!);
    var artifactRoot = config.ArtifactRoot ?? Path.Combine(Path.GetDirectoryName(configPath)!, "artifacts");
    var pendingPath = outputPath + ".pending";
    Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
    if (!Uri.TryCreate(config.MessengerBaseUrl, UriKind.Absolute, out var messengerBaseUrl) ||
        !IsSandboxEndpoint(messengerBaseUrl, 17032) || messengerBaseUrl.Port != apiBase.Port + 1)
    {
        Console.Error.WriteLine("Messenger URL must target the same isolated loopback sandbox on port 17032 or 17132.");
        return 2;
    }
    using var http = swarm?.Client("site", TimeSpan.FromSeconds(20), apiBase) ??
        new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { BaseAddress = apiBase, Timeout = TimeSpan.FromSeconds(20) };
    var login = await http.PostAsJsonAsync("api/Account/login", new { email, password });
    if (!login.IsSuccessStatusCode)
    {
        Console.Error.WriteLine($"Login failed: HTTP {(int)login.StatusCode}");
        return 1;
    }
    var auth = await login.Content.ReadFromJsonAsync<LoginResponse>();
    if (auth is null || string.IsNullOrWhiteSpace(auth.Token))
    {
        Console.Error.WriteLine("Login response did not contain a token.");
        return 1;
    }
    if (!string.Equals(auth.UserId, manifestAgent.UserId, StringComparison.Ordinal))
    {
        Console.Error.WriteLine("Logged-in account does not match the selected manifest agent.");
        return 1;
    }

    http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
    using var messenger = swarm?.Client("messenger", TimeSpan.FromSeconds(20), messengerBaseUrl) ??
        new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { BaseAddress = messengerBaseUrl, Timeout = TimeSpan.FromSeconds(20) };
    messenger.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
    var tokenBudget = new TokenBudget(
        Math.Min(config.Ai?.MaxTotalTokens ?? 15_000_000, 15_000_000),
        swarm?.LedgerPath ?? Path.Combine(artifactRoot, "ai-token-budget.txt"));
    IAgentModel? agentModel = null;
    using var modelHttp = config.Ai?.Enabled == true
        ? swarm?.Client("model", TimeSpan.FromSeconds(config.Ai.TimeoutSeconds)) ??
          new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(config.Ai.TimeoutSeconds) }
        : null;
    if (config.Ai?.Enabled == true)
    {
        var baseUrl = Environment.GetEnvironmentVariable(config.Ai.BaseUrlEnv);
        var apiKey = Environment.GetEnvironmentVariable(config.Ai.ApiKeyEnv);
        if (!TryModelEndpoint(baseUrl, out var modelBaseUri) ||
            string.IsNullOrWhiteSpace(apiKey) ||
            string.IsNullOrWhiteSpace(config.Ai.ModelId))
        {
            Console.Error.WriteLine("AI mode requires a valid model base URL, model ID and API key in the named environment variables.");
            return 2;
        }
        if (!modelBaseUri.AbsoluteUri.EndsWith('/'))
            modelBaseUri = new Uri(modelBaseUri.AbsoluteUri + "/");
        agentModel = new OpenAiCompatibleAgentModel(
            modelHttp!,
            new AgentModelOptions
            {
                BaseUri = modelBaseUri,
                ModelId = config.Ai.ModelId,
                ApiKey = apiKey,
                PromptVersion = config.Ai.PromptVersion,
                MaxOutputTokens = config.Ai.MaxOutputTokens,
                ReasoningEffort = config.Ai.ReasoningEffort,
                MaxTotalTokens = config.Ai.MaxTotalTokens
            },
            tokenBudget,
            Path.Combine(Path.GetDirectoryName(outputPath)!, "llm-cache"));
    }
    var questions = new Dictionary<int, QuestionnaireQuestion>();
    if (agentModel is null)
    {
        var steps = 1;
        for (var index = 1; index <= steps; index++)
        {
            var question = await http.GetFromJsonAsync<QuestionnaireQuestion>($"api/Onboarding/questions/{index}");
            if (question is null || question.TotalSteps is < 1 or > 20)
                throw new InvalidDataException("Unable to resolve the public questionnaire options.");
            questions.Add(question.QuestionId, question);
            steps = question.TotalSteps;
        }
    }
    var written = 0;
    var knownCandidates = new Dictionary<string, Recommendation>(StringComparer.Ordinal);
    var knownCandidateSnapshotIds = new Dictionary<string, string>(StringComparer.Ordinal);
    var snapshotStore = new SnapshotStore(Path.Combine(artifactRoot, "snapshots"));
    var agentSnapshotId = await snapshotStore.WriteAsync("agent", new
    {
        agentId = config.AgentId,
        personaVersion = personas!.SchemaVersion,
        persona.Personality,
        persona.Profile,
        persona.Policy
    });
    var startedAt = DateTimeOffset.UtcNow;
    var runManifestPath = Path.ChangeExtension(outputPath, ".run.json");
    var configHash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
        await File.ReadAllBytesAsync(configPath))).ToLowerInvariant();
    var runManifest = new
    {
        schemaVersion = 1,
        runId,
        cohortId = config.CohortId,
        agentId = config.AgentId,
        userId = auth.UserId,
        personaVersion = manifestAgent.PersonaVersion,
        profileSnapshotSha256 = manifestAgent.ProfileSnapshotSha256,
        agentSnapshotId,
        policyVersion = config.PolicyVersion,
        seed = config.Seed,
        modelId = config.Ai?.Enabled == true ? config.Ai.ModelId : null,
        promptVersion = config.Ai?.Enabled == true ? config.Ai.PromptVersion : null,
        tokenBudget = config.Ai?.MaxTotalTokens ?? 15_000_000,
        steps = config.MaxBatches,
        durationSeconds = config.DurationSeconds,
        configSha256 = configHash,
        startedAt
    };
    await File.WriteAllTextAsync(
        runManifestPath,
        JsonSerializer.Serialize(runManifest, new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true }));

    var confirmedIds = new HashSet<Guid>();
    var attemptedCandidates = new HashSet<string>(StringComparer.Ordinal);
    var cohortUsers = manifest!.Agents.Select(member => member.UserId).ToHashSet(StringComparer.Ordinal);
    await foreach (var item in ReadEventsAsync(outputPath))
    {
        confirmedIds.Add(item.EventId);
        RememberAttempt(item);
    }

    void RememberAttempt(SandboxEvent item)
    {
        if (item.RunId == runId && (item.EventType is "like" or "dislike" or "no_action" ||
            item.EventType == "error" && item.Operation is "like" or "dislike"))
            attemptedCandidates.Add(item.CandidateId);
    }

    async Task<(bool Success, string Detail)> SendEventsAsync(IReadOnlyCollection<SandboxEvent> queuedEvents)
    {
        using var batchRequest = new HttpRequestMessage(HttpMethod.Post, "api/internal/simulation/events")
        {
            Content = JsonContent.Create(new { events = queuedEvents })
        };
        batchRequest.Headers.Add("X-Internal-Api-Key", internalKey);
        using var ingest = await http.SendAsync(batchRequest);
        var body = await ingest.Content.ReadAsStringAsync();
        return (ingest.IsSuccessStatusCode, $"HTTP {(int)ingest.StatusCode}: {body}");
    }

    async Task ConfirmEventsAsync(IReadOnlyCollection<SandboxEvent> queuedEvents)
    {
        await using var file = new FileStream(outputPath, FileMode.Append, FileAccess.Write, FileShare.Read);
        await using var writer = new StreamWriter(file);
        foreach (var item in queuedEvents)
        {
            if (confirmedIds.Add(item.EventId))
                await writer.WriteLineAsync(JsonSerializer.Serialize(item));
            RememberAttempt(item);
        }
    }

    async Task SaveEventBatchAsync(IReadOnlyCollection<SandboxEvent> batch)
    {
        if (batch.Count == 0)
            return;
        await File.WriteAllLinesAsync(pendingPath, batch.Select(item => JsonSerializer.Serialize(item)));
        var saved = await SendEventsAsync(batch);
        if (!saved.Success)
            throw new InvalidOperationException($"Event ingestion failed: {saved.Detail}. Pending events remain at {pendingPath}.");
        await ConfirmEventsAsync(batch);
        File.Delete(pendingPath);
        written += batch.Count;
    }

    async Task<SandboxEvent?> FindLocalEventAsync(Func<SandboxEvent, bool> predicate)
    {
        var logRoot = artifactRoot;
        if (!Directory.Exists(logRoot))
            return null;
        foreach (var file in Directory.EnumerateFiles(logRoot, "events.jsonl", SearchOption.AllDirectories).Append(outputPath).Distinct())
        {
            await foreach (var item in ReadEventsAsync(file))
                if (item.RunId == runId && predicate(item))
                    return item;
        }
        return null;
    }

    var memoryStore = new ConversationMemoryStore(
        Path.Combine(artifactRoot, "memory", config.AgentId));
    async Task ProcessConversationsAsync()
    {
        using var conversationsResponse = await messenger.GetAsync("api/conversations?limit=100");
        if (!conversationsResponse.IsSuccessStatusCode)
        {
            Console.Error.WriteLine($"Conversation list failed: HTTP {(int)conversationsResponse.StatusCode}.");
            return;
        }
        using var conversations = await JsonDocument.ParseAsync(await conversationsResponse.Content.ReadAsStreamAsync());
        if (conversations.RootElement.ValueKind != JsonValueKind.Array)
            return;

        var emittedEvents = 0;
        foreach (var conversation in conversations.RootElement.EnumerateArray())
        {
            if (!conversation.TryGetProperty("id", out var conversationIdValue) ||
                !Guid.TryParse(conversationIdValue.GetString(), out var conversationId) ||
                !conversation.TryGetProperty("participantIds", out var participantsValue) ||
                participantsValue.ValueKind != JsonValueKind.Array)
                continue;
            var participantIds = participantsValue.EnumerateArray()
                .Where(item => item.ValueKind == JsonValueKind.String)
                .Select(item => item.GetString()!)
                .ToArray();
            if (!participantIds.Contains(auth.UserId, StringComparer.Ordinal))
                continue;
            var otherUserId = participantIds.FirstOrDefault(id =>
                id != auth.UserId && manifest!.Agents.Any(agent => agent.UserId == id));
            if (otherUserId is null)
                continue;

            var memory = await memoryStore.LoadAsync(conversationId, CancellationToken.None);
            if (memory.MatchEventId is null)
            {
                var existingMatch = await FindLocalEventAsync(item =>
                    item.AgentId == config.AgentId && item.ConversationId == conversationId && item.EventType == "match");
                memory.MatchEventId = existingMatch?.EventId;
                var mutualLike = existingMatch is null ? await FindLocalEventAsync(item =>
                    item.AgentId == config.AgentId &&
                    item.CandidateId == otherUserId &&
                    item.EventType == "like" &&
                    item.IsMutual == true) : null;
                if (mutualLike is not null)
                {
                    var matchEvent = new SandboxEvent
                    {
                        EventId = Guid.NewGuid(),
                        RunId = mutualLike.RunId,
                        AgentId = config.AgentId,
                        SchemaVersion = 2,
                        EventType = "match",
                        OccurredAt = DateTimeOffset.UtcNow,
                        PolicyVersion = config.PolicyVersion,
                        CandidateId = otherUserId,
                        ConversationId = conversationId,
                        CausationEventId = mutualLike.EventId,
                        ImpressionEventId = mutualLike.ImpressionEventId,
                        IsMutual = true,
                        AgentSnapshotId = mutualLike.AgentSnapshotId,
                        CandidateSnapshotId = mutualLike.CandidateSnapshotId
                    };
                    await SaveEventBatchAsync([matchEvent]);
                    memory.MatchEventId = matchEvent.EventId;
                    await memoryStore.SaveAsync(memory, CancellationToken.None);
                }
            }

            using var messagesResponse = await messenger.GetAsync(
                $"api/conversations/{conversationId}/messages?limit=50");
            if (!messagesResponse.IsSuccessStatusCode)
                continue;
            using var messages = await JsonDocument.ParseAsync(await messagesResponse.Content.ReadAsStreamAsync());
            if (messages.RootElement.ValueKind != JsonValueKind.Array)
                continue;

            var newObservedEvents = new List<SandboxEvent>();
            foreach (var message in messages.RootElement.EnumerateArray())
            {
                if (!message.TryGetProperty("id", out var idValue) ||
                    !Guid.TryParse(idValue.GetString(), out var messageId) ||
                    !message.TryGetProperty("senderId", out var senderValue))
                    continue;
                var senderId = senderValue.GetString() ?? "";
                var text = message.TryGetProperty("text", out var textValue) ? textValue.GetString() ?? "" : "";
                var createdAt = message.TryGetProperty("createdAt", out var createdValue) &&
                                DateTimeOffset.TryParse(createdValue.GetString(), out var parsedAt)
                    ? parsedAt
                    : DateTimeOffset.UtcNow;
                var turn = new ConversationTurn(messageId, senderId, text, createdAt);
                if (!ConversationMemoryStore.Observe(memory, turn))
                    continue;

                if (senderId == auth.UserId)
                {
                    memory.SentCount++;
                    memory.LastSentAt = createdAt;
                    continue;
                }

                var sentEvent = await FindLocalEventAsync(item =>
                    item.EventType == "message_sent" &&
                    item.MessageId == messageId &&
                    item.ConversationId == conversationId);
                if (sentEvent is null || senderId != otherUserId)
                {
                    // Sender can still be flushing its confirmed event. Reconsider on the next visit.
                    memory.ProcessedMessageIds.Remove(messageId);
                    memory.RecentTurns.Remove(turn);
                    continue;
                }
                var observed = new SandboxEvent
                {
                    EventId = Guid.NewGuid(),
                    RunId = runId,
                    AgentId = config.AgentId,
                    SchemaVersion = 2,
                    EventType = "message_observed",
                    OccurredAt = DateTimeOffset.UtcNow,
                    PolicyVersion = config.PolicyVersion,
                    CandidateId = otherUserId,
                    ConversationId = conversationId,
                    MessageId = messageId,
                    CausationEventId = sentEvent.EventId,
                    AgentSnapshotId = agentSnapshotId,
                    CandidateSnapshotId = knownCandidateSnapshotIds.GetValueOrDefault(otherUserId) ?? sentEvent.AgentSnapshotId
                };
                newObservedEvents.Add(observed);
                memory.LastObservedEventId = observed.EventId;
                memory.PendingReplyText = text;
            }

            if (newObservedEvents.Count > 0)
                await SaveEventBatchAsync(newObservedEvents);
            await memoryStore.SaveAsync(memory, CancellationToken.None);
            emittedEvents += newObservedEvents.Count;

            var isReply = memory.PendingReplyText is not null;
            var isInitiation = !isReply && !memory.InitiationFailed && messages.RootElement.GetArrayLength() == 0 &&
                               memory.SentCount == 0 &&
                               memory.MatchEventId.HasValue &&
                               RulePolicy.ShouldView(
                                   config.AgentId,
                                   config.Seed,
                                   conversationId.ToString("N"),
                                   ReadNumber(persona.Personality, "sociability", 0.5));
            if (swarm?.Stopping.IsCancellationRequested == true || (!isReply && !isInitiation) ||
                memory.SentCount >= config.MaxMessagesPerConversation ||
                ConversationMemoryStore.IsCooldownActive(
                    memory, DateTimeOffset.UtcNow, TimeSpan.FromSeconds(config.ReplyCooldownSeconds)))
                continue;

            var causalEventId = isReply ? memory.LastObservedEventId : memory.MatchEventId;
            if (causalEventId is null)
                continue;
            var latestText = memory.PendingReplyText;
            var publicOther = knownCandidates.TryGetValue(otherUserId, out var knownCandidate)
                ? JsonSerializer.Serialize(new
                {
                    knownCandidate.Id,
                    knownCandidate.FirstName,
                    knownCandidate.LastName,
                    knownCandidate.Nickname,
                    knownCandidate.Bio,
                    knownCandidate.City,
                    knownCandidate.JobTitle,
                    knownCandidate.Answers
                })
                : JsonSerializer.Serialize(new { id = otherUserId });
            string? replyText;
            AgentModelResult? messageModelResult = null;
            if (agentModel is not null)
            {
                try
                {
                    var preferences = persona.Profile.ValueKind == JsonValueKind.Object &&
                                      persona.Profile.TryGetProperty("preferences", out var prefs)
                        ? prefs.GetRawText()
                        : "{}";
                    messageModelResult = await agentModel.GenerateMessageAsync(new AgentModelInput(
                        config.AgentId,
                        PersonaContext(persona),
                        preferences,
                        publicOther,
                        ConversationMemoryStore.BuildPromptMemory(memory),
                        latestText,
                        config.Ai!.PromptVersion), swarm?.Stopping ?? CancellationToken.None);
                    replyText = messageModelResult.UsedFallback ? null : messageModelResult.MessageText;
                }
                catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException)
                {
                    if (ex is TokenBudgetExceededException)
                        swarm?.Stop("token_budget");
                    Console.Error.WriteLine($"Model message failed safely in conversation {conversationId}: {ex.GetType().Name}.");
                    replyText = null;
                    messageModelResult = new(
                        null, "model_error", null, true, config.Ai!.ModelId, config.Ai.PromptVersion, 0, 0);
                }
            }
            else
            {
                replyText = isReply
                    ? "Интересная мысль! Расскажи, что тебе в этом нравится больше всего?"
                    : $"Привет! Увидел(а), что нам есть о чём поговорить. Что тебе сейчас особенно интересно?";
            }

            if (string.IsNullOrWhiteSpace(replyText))
            {
                var noMessage = CreateErrorEvent(otherUserId, runId, config,
                    "generate_message", messageModelResult?.ReasonCode ?? "no_message", null, false) with
                {
                    ConversationId = conversationId,
                    ModelId = messageModelResult?.ModelId,
                    PromptVersion = messageModelResult?.PromptVersion,
                    UsedFallback = messageModelResult?.UsedFallback
                };
                await SaveEventBatchAsync([noMessage]);
                memory.PendingReplyText = null;
                if (isInitiation)
                    memory.InitiationFailed = true;
                await memoryStore.SaveAsync(memory, CancellationToken.None);
                continue;
            }

            if (swarm?.Stopping.IsCancellationRequested == true)
                return;
            var messageAttempt = CreateErrorEvent(
                otherUserId, runId, config, "send_message", "outcome_unknown", null, false);
            messageAttempt = messageAttempt with
            {
                ConversationId = conversationId,
                ModelId = messageModelResult?.ModelId,
                PromptVersion = messageModelResult?.PromptVersion,
                UsedFallback = messageModelResult?.UsedFallback
            };
            var messageAttemptPath = GetActionAttemptPath(outputPath, messageAttempt.EventId);
            await File.WriteAllTextAsync(messageAttemptPath, JsonSerializer.Serialize(messageAttempt));
            memory.PendingReplyText = null;
            await memoryStore.SaveAsync(memory, CancellationToken.None);
            try
            {
                using var sendResponse = await messenger.PostAsJsonAsync(
                    $"api/conversations/{conversationId}/messages",
                    new { text = replyText });
                if (!sendResponse.IsSuccessStatusCode)
                {
                    var rejected = messageAttempt with
                    {
                        HttpStatus = (int)sendResponse.StatusCode,
                        ErrorCode = $"http_{(int)sendResponse.StatusCode}"
                    };
                    await File.WriteAllTextAsync(messageAttemptPath, JsonSerializer.Serialize(rejected));
                    await SaveEventBatchAsync([rejected]);
                    File.Delete(messageAttemptPath);
                    continue;
                }
                using var sentMessage = await JsonDocument.ParseAsync(await sendResponse.Content.ReadAsStreamAsync());
                if (!sentMessage.RootElement.TryGetProperty("id", out var sentIdValue) ||
                    !Guid.TryParse(sentIdValue.GetString(), out var sentMessageId))
                    throw new InvalidDataException("Messenger returned success without a message ID.");

                var sentEvent = new SandboxEvent
                {
                    EventId = messageAttempt.EventId,
                    RunId = runId,
                    AgentId = config.AgentId,
                    SchemaVersion = 2,
                    EventType = "message_sent",
                    OccurredAt = DateTimeOffset.UtcNow,
                    PolicyVersion = config.PolicyVersion,
                    CandidateId = otherUserId,
                    ConversationId = conversationId,
                    MessageId = sentMessageId,
                    CausationEventId = causalEventId,
                    ModelId = messageModelResult?.ModelId,
                    PromptVersion = messageModelResult?.PromptVersion,
                    UsedFallback = messageModelResult?.UsedFallback,
                    AgentSnapshotId = agentSnapshotId,
                    CandidateSnapshotId = knownCandidateSnapshotIds.GetValueOrDefault(otherUserId)
                };
                await File.WriteAllTextAsync(messageAttemptPath, JsonSerializer.Serialize(sentEvent));
                await SaveEventBatchAsync([sentEvent]);
                File.Delete(messageAttemptPath);
                memory.SentCount++;
                memory.LastSentAt = DateTimeOffset.UtcNow;
                ConversationMemoryStore.Observe(memory,
                    new ConversationTurn(sentMessageId, auth.UserId, replyText, DateTimeOffset.UtcNow));
                await memoryStore.SaveAsync(memory, CancellationToken.None);
                emittedEvents++;
                Console.WriteLine($"Conversation {conversationId}: message {sentMessageId} sent; turns={memory.SentCount}.");
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
            {
                await File.WriteAllTextAsync(messageAttemptPath, JsonSerializer.Serialize(messageAttempt));
                Console.Error.WriteLine($"Message send outcome is unknown in conversation {conversationId}; the request will not be retried.");
            }
        }
        if (emittedEvents > 0)
            Console.WriteLine($"Recorded {emittedEvents} observed conversation messages.");
    }

    if (File.Exists(pendingPath))
    {
        var pendingEvents = (await File.ReadAllLinesAsync(pendingPath))
            .Where(line => !string.IsNullOrWhiteSpace(line))
            .Select(line => JsonSerializer.Deserialize<SandboxEvent>(line))
            .Where(item => item is not null)
            .Cast<SandboxEvent>()
            .ToArray();
        if (pendingEvents.Length == 0)
        {
            Console.Error.WriteLine($"Pending event file is empty or invalid: {pendingPath}");
            return 1;
        }

        var replay = await SendEventsAsync(pendingEvents);
        if (!replay.Success)
        {
            Console.Error.WriteLine($"Pending event replay failed: {replay.Detail}. Queue remains at {pendingPath}.");
            return 1;
        }
        await ConfirmEventsAsync(pendingEvents);
        File.Delete(pendingPath);
        written += pendingEvents.Length;
        Console.WriteLine($"Replayed {pendingEvents.Length} pending events.");
    }

    var actionAttemptFiles = Directory.EnumerateFiles(
        Path.GetDirectoryName(outputPath)!,
        Path.GetFileName(outputPath) + ".action-*.pending").ToArray();
    foreach (var actionAttemptPath in actionAttemptFiles)
    {
        var unresolved = JsonSerializer.Deserialize<SandboxEvent>(await File.ReadAllTextAsync(actionAttemptPath));
        if (unresolved is not null)
        {
            await File.WriteAllTextAsync(pendingPath, JsonSerializer.Serialize(unresolved));
            var unresolvedWrite = await SendEventsAsync([unresolved]);
            if (!unresolvedWrite.Success)
            {
                Console.Error.WriteLine($"Unresolved action record failed: {unresolvedWrite.Detail}. Queue remains at {pendingPath}.");
                return 1;
            }
            await ConfirmEventsAsync([unresolved]);
            File.Delete(pendingPath);
            File.Delete(actionAttemptPath);
            written++;
            Console.WriteLine("Recovered an interrupted action checkpoint; no external action was retried.");
        }
        else
        {
            Console.Error.WriteLine($"Action checkpoint is invalid: {actionAttemptPath}");
            return 1;
        }
    }

    var progressPath = outputPath + ".visits";
    var completedVisits = swarm is not null && File.Exists(progressPath)
        ? JsonSerializer.Deserialize<int>(await File.ReadAllTextAsync(progressPath)) : 0;
    for (var batchNumber = completedVisits;
         batchNumber < config.MaxBatches &&
         swarm?.Stopping.IsCancellationRequested != true &&
         DateTimeOffset.UtcNow - startedAt < TimeSpan.FromSeconds(config.DurationSeconds);
         batchNumber++)
    {
        if (swarm is not null)
        {
            if (batchNumber > completedVisits)
                await Task.Delay(TimeSpan.FromSeconds(config.VisitIntervalSeconds), swarm.Stopping);
            await swarm.Visits.WaitAsync(swarm.Stopping);
        }
        try
        {
            if (swarm is not null)
                await SwarmCommand.WriteAtomic(progressPath, batchNumber + 1);
            using var response = await http.GetAsync($"api/Matching/batch?count={config.Count}");
            if (!response.IsSuccessStatusCode)
            {
                Console.Error.WriteLine($"Recommendation request failed: HTTP {(int)response.StatusCode}");
                return 1;
            }

            var candidates = await response.Content.ReadFromJsonAsync<List<Recommendation>>();
            if (candidates is null)
            {
                Console.Error.WriteLine("Recommendation response was not a JSON array.");
                return 1;
            }
            var eligible = candidates.Select((candidate, index) => (Candidate: candidate, Rank: index + 1))
                .Where(item => cohortUsers.Contains(item.Candidate.Id) && item.Candidate.Id != auth.UserId &&
                               !attemptedCandidates.Contains(item.Candidate.Id))
                .DistinctBy(item => item.Candidate.Id).ToArray();
            candidates = eligible.Select(item => item.Candidate).ToList();
            foreach (var candidate in candidates)
            {
                knownCandidates[candidate.Id] = candidate;
                var candidateSnapshot = new
                {
                    candidate.Id,
                    candidate.FirstName,
                    candidate.LastName,
                    candidate.Nickname,
                    candidate.Bio,
                    candidate.City,
                    candidate.JobTitle,
                    Answers = candidate.Answers.ValueKind == JsonValueKind.Undefined ? (JsonElement?)null : candidate.Answers
                };
                knownCandidateSnapshotIds[candidate.Id] =
                    await snapshotStore.WriteAsync("candidate", candidateSnapshot);
            }
            if (candidates.Count == 0)
            {
                swarm?.Count("empty_or_exhausted_feeds");
                await ProcessConversationsAsync();
                if (swarm is not null)
                    continue;
                break;
            }

            var sessionId = response.Headers.TryGetValues("X-Match-Session", out var values)
                ? values.FirstOrDefault()
                : null;
            var candidateSetId = Guid.NewGuid().ToString("N");
            var occurredAt = DateTimeOffset.UtcNow;
            var events = candidates.Select((candidate, index) => new SandboxEvent
            {
                EventId = Guid.NewGuid(),
                RunId = runId,
                AgentId = config.AgentId,
                SchemaVersion = 2,
                OccurredAt = occurredAt,
                PolicyVersion = config.PolicyVersion,
                CandidateId = candidate.Id,
                Source = "matching_batch",
                CandidateSetId = candidateSetId,
                Rank = eligible[index].Rank,
                Score = candidate.MatchPercentage,
                MatchSessionId = sessionId,
                AgentSnapshotId = agentSnapshotId,
                CandidateSnapshotId = knownCandidateSnapshotIds[candidate.Id]
            }).ToList();

            // Keep one batch durably queued so a retry reuses the same event IDs.
            await File.WriteAllLinesAsync(pendingPath, events.Select(item => JsonSerializer.Serialize(item)));
            var result = await SendEventsAsync(events);
            if (!result.Success)
            {
                Console.Error.WriteLine($"Event ingestion failed: {result.Detail}. Events remain queued at {pendingPath}.");
                return 1;
            }
            await ConfirmEventsAsync(events);
            File.Delete(pendingPath);
            written += events.Count;
            Console.WriteLine($"Batch {batchNumber + 1}: recorded {events.Count} impressions.");

            var actionEvents = new List<SandboxEvent>();
            foreach (var (candidate, index) in candidates.Select((item, index) => (item, index)))
            {
                if (swarm?.Stopping.IsCancellationRequested == true)
                    break;
                var impression = events[index];
                var shouldView = RulePolicy.ShouldView(
                    config.AgentId,
                    config.Seed,
                    candidate.Id,
                    ReadNumber(persona.Policy, "profileViewProbability", 0.7));
                if (!shouldView)
                {
                    actionEvents.Add(CreateDecisionEvent(
                        "no_action", candidate.Id, impression.EventId, runId, config,
                        "profile_not_opened", agentSnapshotId: agentSnapshotId,
                        candidateSnapshotId: knownCandidateSnapshotIds[candidate.Id]));
                    continue;
                }

                using var viewRequest = new HttpRequestMessage(
                    HttpMethod.Post, "api/Matching/viewed")
                {
                    Content = JsonContent.Create(new { userId = candidate.Id })
                };
                if (!string.IsNullOrWhiteSpace(sessionId))
                    viewRequest.Headers.Add("X-Match-Session", sessionId);
                using var viewResponse = await http.SendAsync(viewRequest);
                if (!viewResponse.IsSuccessStatusCode)
                {
                    actionEvents.Add(CreateErrorEvent(
                        candidate.Id, runId, config, "profile_view",
                        $"http_{(int)viewResponse.StatusCode}", (int)viewResponse.StatusCode, true) with
                    { ImpressionEventId = impression.EventId });
                    continue;
                }

                actionEvents.Add(new SandboxEvent
                {
                    EventId = Guid.NewGuid(),
                    RunId = runId,
                    AgentId = config.AgentId,
                    SchemaVersion = 2,
                    EventType = "profile_view",
                    OccurredAt = DateTimeOffset.UtcNow,
                    PolicyVersion = config.PolicyVersion,
                    CandidateId = candidate.Id,
                    ImpressionEventId = impression.EventId,
                    ApiStatus = (int)viewResponse.StatusCode,
                    AgentSnapshotId = agentSnapshotId,
                    CandidateSnapshotId = knownCandidateSnapshotIds[candidate.Id]
                });

                using var candidateAnswers = JsonDocument.Parse(candidate.Answers.ValueKind == JsonValueKind.Undefined
                    ? "{}"
                    : candidate.Answers.GetRawText());
                var preferences = persona.Profile.ValueKind == JsonValueKind.Object &&
                                  persona.Profile.TryGetProperty("preferences", out var preferenceElement)
                    ? preferenceElement
                    : default;
                var decision = RulePolicy.Decide(
                    config.AgentId, config.Seed, persona.Personality, preferences,
                    QuestionnaireAnswers.Normalize(candidateAnswers.RootElement, questions));
                AgentModelResult? modelResult = null;
                if (agentModel is not null)
                {
                    var publicProfile = JsonSerializer.Serialize(new
                    {
                        candidate.Id,
                        candidate.FirstName,
                        candidate.LastName,
                        candidate.Nickname,
                        candidate.Bio,
                        candidate.City,
                        candidate.JobTitle,
                        Answers = candidateAnswers.RootElement
                    });
                    try
                    {
                        modelResult = await agentModel.DecideAsync(new AgentModelInput(
                            config.AgentId,
                            PersonaContext(persona),
                            preferences.ValueKind == JsonValueKind.Undefined ? "{}" : preferences.GetRawText(),
                            publicProfile,
                            "No prior interaction with this candidate.",
                            null,
                            config.Ai!.PromptVersion), swarm?.Stopping ?? CancellationToken.None);
                        if (modelResult.UsedFallback)
                            decision = new(AgentDecision.NoAction, modelResult.ReasonCode, decision.Compatibility);
                        else if (modelResult.Decision is ModelDecision modelDecision)
                            decision = new(
                                modelDecision switch
                                {
                                    ModelDecision.Like => AgentDecision.Like,
                                    ModelDecision.Dislike => AgentDecision.Dislike,
                                    _ => AgentDecision.NoAction
                                },
                                modelResult.ReasonCode,
                                decision.Compatibility);
                    }
                    catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException)
                    {
                        if (ex is TokenBudgetExceededException)
                            swarm?.Stop("token_budget");
                        Console.Error.WriteLine($"Model decision failed safely for {candidate.Id}: {ex.GetType().Name}.");
                        decision = new(AgentDecision.NoAction, "model_error", decision.Compatibility);
                        modelResult = new(
                            ModelDecision.NoAction, "model_error", null, true,
                            config.Ai!.ModelId, config.Ai.PromptVersion, 0, 0);
                    }
                }

                var actionPath = decision.Decision switch
                {
                    AgentDecision.Like => $"api/Likes/like/{Uri.EscapeDataString(candidate.Id)}",
                    AgentDecision.Dislike => $"api/Likes/dislike/{Uri.EscapeDataString(candidate.Id)}",
                    _ => null
                };
                if (actionPath is null)
                {
                    actionEvents.Add(CreateDecisionEvent(
                        "no_action", candidate.Id, impression.EventId, runId, config, decision.Reason,
                        modelResult?.UsedFallback, modelResult?.ModelId, modelResult?.PromptVersion,
                        agentSnapshotId, knownCandidateSnapshotIds[candidate.Id]));
                    continue;
                }

                if (swarm?.Stopping.IsCancellationRequested == true)
                    break;
                var attemptEvent = CreateErrorEvent(candidate.Id, runId, config,
                    decision.Decision.ToString().ToLowerInvariant(), "outcome_unknown", null, false) with
                {
                    ImpressionEventId = impression.EventId,
                    AgentSnapshotId = agentSnapshotId,
                    CandidateSnapshotId = knownCandidateSnapshotIds[candidate.Id]
                };
                var actionAttemptPath = GetActionAttemptPath(outputPath, attemptEvent.EventId);
                try
                {
                    await File.WriteAllTextAsync(actionAttemptPath, JsonSerializer.Serialize(attemptEvent));
                    using var actionResponse = await http.PostAsync(actionPath, content: null);
                    if (!actionResponse.IsSuccessStatusCode)
                    {
                        actionEvents.Add(attemptEvent with
                        {
                            EventType = "error",
                            HttpStatus = (int)actionResponse.StatusCode,
                            ErrorCode = $"http_{(int)actionResponse.StatusCode}"
                        });
                        await File.WriteAllTextAsync(
                            actionAttemptPath,
                            JsonSerializer.Serialize(actionEvents[^1]));
                        continue;
                    }

                    using var actionBody = await JsonDocument.ParseAsync(await actionResponse.Content.ReadAsStreamAsync());
                    if (decision.Decision == AgentDecision.Like)
                    {
                        var liked = actionBody.RootElement.TryGetProperty("liked", out var likedValue) &&
                                    likedValue.ValueKind == JsonValueKind.True;
                        var mutual = actionBody.RootElement.TryGetProperty("isMutual", out var mutualValue) &&
                                     mutualValue.ValueKind == JsonValueKind.True;
                        if (liked)
                        {
                            actionEvents.Add(new SandboxEvent
                            {
                                EventId = attemptEvent.EventId,
                                RunId = runId,
                                AgentId = config.AgentId,
                                SchemaVersion = 2,
                                EventType = "like",
                                OccurredAt = DateTimeOffset.UtcNow,
                                PolicyVersion = config.PolicyVersion,
                                CandidateId = candidate.Id,
                                ImpressionEventId = impression.EventId,
                                ApiStatus = (int)actionResponse.StatusCode,
                                IsMutual = mutual,
                                UsedFallback = modelResult?.UsedFallback,
                                ModelId = modelResult?.ModelId,
                                PromptVersion = modelResult?.PromptVersion,
                                AgentSnapshotId = agentSnapshotId,
                                CandidateSnapshotId = knownCandidateSnapshotIds[candidate.Id]
                            });
                        }
                        else
                        {
                            actionEvents.Add(attemptEvent with
                            {
                                HttpStatus = (int)actionResponse.StatusCode,
                                ErrorCode = "toggle_removed_existing_like"
                            });
                        }
                    }
                    else
                    {
                        var disliked = actionBody.RootElement.TryGetProperty("disliked", out var dislikedValue) &&
                                       dislikedValue.ValueKind == JsonValueKind.True;
                        if (disliked)
                        {
                            actionEvents.Add(new SandboxEvent
                            {
                                EventId = attemptEvent.EventId,
                                RunId = runId,
                                AgentId = config.AgentId,
                                SchemaVersion = 2,
                                EventType = "dislike",
                                OccurredAt = DateTimeOffset.UtcNow,
                                PolicyVersion = config.PolicyVersion,
                                CandidateId = candidate.Id,
                                ImpressionEventId = impression.EventId,
                                ApiStatus = (int)actionResponse.StatusCode,
                                Disliked = true,
                                UsedFallback = modelResult?.UsedFallback,
                                ModelId = modelResult?.ModelId,
                                PromptVersion = modelResult?.PromptVersion,
                                AgentSnapshotId = agentSnapshotId,
                                CandidateSnapshotId = knownCandidateSnapshotIds[candidate.Id]
                            });
                        }
                        else
                        {
                            actionEvents.Add(attemptEvent with
                            {
                                HttpStatus = (int)actionResponse.StatusCode,
                                ErrorCode = "toggle_removed_existing_dislike"
                            });
                        }
                    }
                    await File.WriteAllTextAsync(
                        actionAttemptPath,
                        JsonSerializer.Serialize(actionEvents[^1]));
                }
                catch (HttpRequestException)
                {
                    actionEvents.Add(JsonSerializer.Deserialize<SandboxEvent>(
                        await File.ReadAllTextAsync(actionAttemptPath)) ?? attemptEvent);
                }
                catch (TaskCanceledException)
                {
                    actionEvents.Add(JsonSerializer.Deserialize<SandboxEvent>(
                        await File.ReadAllTextAsync(actionAttemptPath)) ?? attemptEvent);
                }
            }

            if (actionEvents.Count > 0)
            {
                await File.WriteAllLinesAsync(pendingPath, actionEvents.Select(item => JsonSerializer.Serialize(item)));
                var actionWrite = await SendEventsAsync(actionEvents);
                if (!actionWrite.Success)
                {
                    Console.Error.WriteLine($"Action event ingestion failed: {actionWrite.Detail}. Events remain queued at {pendingPath}.");
                    return 1;
                }
                await ConfirmEventsAsync(actionEvents);
                File.Delete(pendingPath);
                foreach (var actionEvent in actionEvents)
                {
                    var attemptFile = GetActionAttemptPath(outputPath, actionEvent.EventId);
                    if (File.Exists(attemptFile))
                        File.Delete(attemptFile);
                }
                written += actionEvents.Count;
                Console.WriteLine($"Recorded {actionEvents.Count} view/decision/action events.");
            }
            if (swarm?.Stopping.IsCancellationRequested != true)
                await ProcessConversationsAsync();
        }
        finally
        {
            swarm?.Visits.Release();
        }
    }

    Console.WriteLine($"Run {runId}: {written} events. Local event file: {outputPath}");
    return 0;
}

static async IAsyncEnumerable<SandboxEvent> ReadEventsAsync(string path)
{
    if (!File.Exists(path))
        yield break;
    await using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
    using var reader = new StreamReader(file);
    while (await reader.ReadLineAsync() is string line)
    {
        SandboxEvent? item;
        try { item = JsonSerializer.Deserialize<SandboxEvent>(line); }
        catch (JsonException) { continue; }
        if (item is not null)
            yield return item;
    }
}

static bool IsSandboxEndpoint(Uri uri, int port) =>
    uri.IsLoopback && uri.Scheme == "http" && (uri.Port == port || uri.Port == port + 100) &&
    uri.PathAndQuery == "/" && uri.UserInfo.Length == 0 && uri.Fragment.Length == 0;

static bool TryModelEndpoint(string? value, out Uri uri)
{
    if (Uri.TryCreate(value, UriKind.Absolute, out var parsed) && parsed.Scheme == "https" &&
        parsed.UserInfo.Length == 0 && parsed.Query.Length == 0 && parsed.Fragment.Length == 0)
    {
        uri = parsed;
        return true;
    }
    uri = null!;
    return false;
}

static double ReadNumber(JsonElement parent, string name, double fallback) =>
    parent.ValueKind == JsonValueKind.Object &&
    parent.TryGetProperty(name, out var value) &&
    value.TryGetDouble(out var number)
        ? Math.Clamp(number, 0, 1)
        : fallback;

static string PersonaContext(PersonaEntry persona) => JsonSerializer.Serialize(new
{
    personality = persona.Personality,
    interests = persona.Profile.TryGetProperty("interests", out var interests) ? interests : (JsonElement?)null
});

static string GetActionAttemptPath(string eventFile, Guid eventId) =>
    $"{eventFile}.action-{eventId:N}.pending";

static SandboxEvent CreateDecisionEvent(
    string eventType,
    string candidateId,
    Guid impressionEventId,
    Guid runId,
    RunnerConfig config,
    string reason,
    bool? usedFallback = null,
    string? modelId = null,
    string? promptVersion = null,
    string? agentSnapshotId = null,
    string? candidateSnapshotId = null) => new()
    {
        EventId = Guid.NewGuid(),
        RunId = runId,
        AgentId = config.AgentId,
        SchemaVersion = 2,
        EventType = eventType,
        OccurredAt = DateTimeOffset.UtcNow,
        PolicyVersion = config.PolicyVersion,
        CandidateId = candidateId,
        ImpressionEventId = impressionEventId,
        DecisionReason = reason,
        UsedFallback = usedFallback,
        ModelId = modelId,
        PromptVersion = promptVersion,
        AgentSnapshotId = agentSnapshotId,
        CandidateSnapshotId = candidateSnapshotId
    };

static SandboxEvent CreateErrorEvent(
    string candidateId,
    Guid runId,
    RunnerConfig config,
    string operation,
    string errorCode,
    int? httpStatus,
    bool retryable) => new()
    {
        EventId = Guid.NewGuid(),
        RunId = runId,
        AgentId = config.AgentId,
        SchemaVersion = 2,
        EventType = "error",
        OccurredAt = DateTimeOffset.UtcNow,
        PolicyVersion = config.PolicyVersion,
        CandidateId = candidateId,
        Operation = operation,
        ErrorCode = errorCode,
        HttpStatus = httpStatus,
        Retryable = retryable
    };

internal sealed record RunnerConfig
{
    public string ApiBaseUrl { get; init; } = "";
    public string MessengerBaseUrl { get; init; } = "";
    public string CohortId { get; init; } = "";
    public Guid RunId { get; init; }
    public string AgentId { get; init; } = "";
    public string PolicyVersion { get; init; } = "impression-only-v1";
    public string ManifestPath { get; init; } = "";
    public string PersonaFile { get; init; } = "";
    public string EmailEnv { get; init; } = "";
    public string PasswordEnv { get; init; } = "";
    public string InternalApiKeyEnv { get; init; } = "";
    public int Count { get; init; } = 10;
    public int MaxBatches { get; init; } = 1;
    public int Seed { get; init; } = 1;
    public int DurationSeconds { get; init; } = 60;
    public int MaxMessagesPerConversation { get; init; } = 6;
    public int ReplyCooldownSeconds { get; init; } = 60;
    public string OutputJsonl { get; init; } = "events.jsonl";
    public AiRunnerConfig? Ai { get; init; }
    [JsonIgnore] public string? ArtifactRoot { get; init; }
    [JsonIgnore] public string? ManifestEmail { get; init; }
    [JsonIgnore] public int VisitIntervalSeconds { get; init; }
}

internal sealed class AiRunnerConfig
{
    public bool Enabled { get; init; }
    public string BaseUrlEnv { get; init; } = "SANDBOX_LLM_BASE_URL";
    public string ApiKeyEnv { get; init; } = "OPENAI_API_KEY";
    public string ModelId { get; init; } = "";
    public string PromptVersion { get; init; } = "agent-v1";
    public int MaxOutputTokens { get; init; } = 240;
    public long MaxTotalTokens { get; init; } = 15_000_000;
    public int TimeoutSeconds { get; init; } = 30;
    public string? ReasoningEffort { get; init; }
}

internal sealed class LoginResponse
{
    public string Token { get; init; } = "";
    public string UserId { get; init; } = "";
}

internal sealed class AgentManifest
{
    public string CohortId { get; init; } = "";
    public List<AgentManifestEntry> Agents { get; init; } = [];
}

internal sealed class AgentManifestEntry
{
    public string AgentId { get; init; } = "";
    public string UserId { get; init; } = "";
    public string Email { get; init; } = "";
    public int PersonaVersion { get; init; }
    public string ProfileSnapshotSha256 { get; init; } = "";
}

internal sealed class PersonaCatalog
{
    public int SchemaVersion { get; init; }
    public List<PersonaEntry> Agents { get; init; } = [];
}

internal sealed class PersonaEntry
{
    public string AgentId { get; init; } = "";
    public JsonElement Personality { get; init; }
    public JsonElement Policy { get; init; }
    public JsonElement Profile { get; init; }
}

internal sealed class Recommendation
{
    public string Id { get; init; } = "";
    public string? FirstName { get; init; }
    public string? LastName { get; init; }
    public string? Nickname { get; init; }
    public string? Bio { get; init; }
    public string? City { get; init; }
    public string? JobTitle { get; init; }
    public double MatchPercentage { get; init; }
    public JsonElement Answers { get; init; }
}

public sealed record SandboxEvent
{
    [JsonPropertyName("schema_version")] public int SchemaVersion { get; init; } = 2;
    [JsonPropertyName("event_id")] public Guid EventId { get; init; }
    [JsonPropertyName("run_id")] public Guid RunId { get; init; }
    [JsonPropertyName("agent_id")] public string AgentId { get; init; } = "";
    [JsonPropertyName("event_type")] public string EventType { get; init; } = "impression";
    [JsonPropertyName("occurred_at")] public DateTimeOffset OccurredAt { get; init; }
    [JsonPropertyName("policy_version")] public string PolicyVersion { get; init; } = "";
    [JsonPropertyName("synthetic")] public bool Synthetic { get; init; } = true;
    [JsonPropertyName("candidate_id")] public string CandidateId { get; init; } = "";
    [JsonPropertyName("source")] public string Source { get; init; } = "";
    [JsonPropertyName("candidate_set_id")] public string CandidateSetId { get; init; } = "";
    [JsonPropertyName("rank")] public int? Rank { get; init; }
    [JsonPropertyName("score")] public double? Score { get; init; }
    [JsonPropertyName("match_session_id")] public string? MatchSessionId { get; init; }
    [JsonPropertyName("impression_event_id")] public Guid? ImpressionEventId { get; init; }
    [JsonPropertyName("api_status")] public int? ApiStatus { get; init; }
    [JsonPropertyName("is_mutual")] public bool? IsMutual { get; init; }
    [JsonPropertyName("disliked")] public bool? Disliked { get; init; }
    [JsonPropertyName("decision_reason")] public string? DecisionReason { get; init; }
    [JsonPropertyName("operation")] public string? Operation { get; init; }
    [JsonPropertyName("http_status")] public int? HttpStatus { get; init; }
    [JsonPropertyName("error_code")] public string? ErrorCode { get; init; }
    [JsonPropertyName("retryable")] public bool? Retryable { get; init; }
    [JsonPropertyName("causation_event_id")] public Guid? CausationEventId { get; init; }
    [JsonPropertyName("conversation_id")] public Guid? ConversationId { get; init; }
    [JsonPropertyName("message_id")] public Guid? MessageId { get; init; }
    [JsonPropertyName("agent_snapshot_id")] public string? AgentSnapshotId { get; init; }
    [JsonPropertyName("candidate_snapshot_id")] public string? CandidateSnapshotId { get; init; }
    [JsonPropertyName("model_id")] public string? ModelId { get; init; }
    [JsonPropertyName("prompt_version")] public string? PromptVersion { get; init; }
    [JsonPropertyName("used_fallback")] public bool? UsedFallback { get; init; }
}
