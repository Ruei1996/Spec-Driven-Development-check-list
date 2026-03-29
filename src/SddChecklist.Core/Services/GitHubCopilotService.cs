// GitHubCopilotService — wraps GitHub Models API (Azure.AI.Inference endpoint).
//
// Architecture: Adapter pattern for Azure.AI.Inference.ChatCompletionsClient
// Responsibilities:
//   - Multi-turn conversation management (for interactive plan sessions)
//   - One-shot analysis calls with automatic timeout + user cancellation handling
//   - Automatic fallback for newer models that reject MaxTokens parameter
//   - SDD item ID parsing (JSON + regex fallback)
//   - Document cloning and markdown fence stripping
//
// Security considerations:
//   - Implements IAnalysisAiService interface for testability
//   - Timeout bounds prevent indefinite hangs on slow models
//   - Memory caps on parsed ID arrays (MaxIdsPerResponse) prevent denial-of-service
//
// Token budgeting:
//   - Designed for GitHub Models free tier (8,000 tokens per request)
//   - Conversation mode used only for interactive plan (no code context)
//   - One-shot mode for batch analysis with per-request timeouts
//
// Notes:
//   - ChatCompletionsClient (beta.5) does not implement IDisposable yet
//   - When SDK becomes stable, add IDisposable and call _client.Dispose()

using Azure;
using Azure.AI.Inference;
using SddChecklist.Core.Models;

namespace SddChecklist.Core.Services;

/// <summary>
/// Wraps the Azure.AI.Inference ChatCompletionsClient to communicate with the
/// GitHub Models endpoint (https://models.inference.ai.azure.com).
/// Supports multi-turn conversation (ChatAsync / StreamChatAsync) and
/// one-shot analysis calls (AnalyzeOneShot).
///
/// Newer models (e.g. gpt-5-mini) reject the MaxTokens parameter with HTTP 400
/// "unsupported_parameter". All three call paths automatically retry without
/// MaxTokens via <see cref="WithMaxTokensFallbackAsync{T}"/>.
///
/// Note: ChatCompletionsClient (beta.5) does not yet implement IDisposable.
/// When the SDK graduates to stable, add IDisposable and call _client.Dispose().
/// </summary>
public class GitHubCopilotService : IAnalysisAiService
{
    private readonly ChatCompletionsClient _client;
    private readonly string _model;

    // Safety cap applied to both the JSON parse path and the regex fallback in
    // ParseJsonArrayResponse and ParseAnalysisResponse. Prevents runaway AI responses
    // from flooding memory with fabricated IDs (CWE-400: Uncontrolled Resource Consumption).
    private const int MaxIdsPerResponse = 500;

    // Maintains the conversation thread for multi-turn plan sessions.
    // This is a field (not a local variable) because ChatAsync, StreamChatAsync,
    // and AddSystemMessage must accumulate messages across multiple method calls.
    private readonly List<ChatRequestMessage> _conversationHistory = new();

    // Compiled once at class load time; reused by the JSON-parse fallback path in
    // ParseJsonArrayResponse and ParseAnalysisResponse. RegexOptions.Compiled
    // eliminates repeated interpretation overhead on every fallback invocation.
    private static readonly System.Text.RegularExpressions.Regex SddItemIdRegex =
        new(@"M\d+\.\d+\.\d+",
            System.Text.RegularExpressions.RegexOptions.Compiled);

    /// <summary>
    /// Initializes a new instance connected to the GitHub Models endpoint.
    ///
    /// Parameters:
    ///   - githubToken: GitHub Personal Access Token with model access
    ///   - model: model identifier (e.g., "gpt-4o-mini", "gpt-4-turbo", "gpt-5-mini")
    /// </summary>
    public GitHubCopilotService(string githubToken, string model = "gpt-4o-mini")
    {
        var endpoint = new Uri("https://models.inference.ai.azure.com");
        var credential = new AzureKeyCredential(githubToken);
        _client = new ChatCompletionsClient(endpoint, credential);
        _model = model;
    }

    // ── Conversation management ──────────────────────────────────────────────

    /// <summary>Clears the in-memory conversation history.</summary>
    public void ResetConversation() => _conversationHistory.Clear();

    /// <summary>
    /// Prepends a system instruction to the conversation thread.
    /// Used in interactive sessions to prime the AI with project context.
    /// </summary>
    public void AddSystemMessage(string content) =>
        _conversationHistory.Add(new ChatRequestSystemMessage(content));

    // ── Public API ───────────────────────────────────────────────────────────

    /// <summary>
    /// Sends <paramref name="userMessage"/> as the next turn in the conversation
    /// and returns the assistant reply. The reply is appended to the history so
    /// subsequent calls form a coherent thread.
    ///
    /// No per-request timeout is applied here — this method is used in the interactive
    /// <c>sdd plan</c> wizard where the user sees the AI response live and can Ctrl+C
    /// at any time. A hard timeout in an interactive context would feel abrupt.
    ///
    /// Parameters:
    ///   - userMessage: the user's message to send to the AI
    ///   - ct: cancellation token for async operations
    ///
    /// Returns:
    ///   - The assistant's text response
    ///
    /// Side effects:
    ///   - Appends userMessage and the response to _conversationHistory
    ///   - Makes an API call to GitHub Models endpoint
    /// </summary>
    public async Task<string> ChatAsync(string userMessage, CancellationToken ct = default)
    {
        _conversationHistory.Add(new ChatRequestUserMessage(userMessage));

        var options = BuildConversationOptions(maxTokens: 4096);

        // WithMaxTokensFallbackAsync will retry without MaxTokens if the model
        // rejects this parameter (e.g. gpt-5-mini), so we don't need to catch
        // unsupported_parameter here — it's handled transparently.
        var assistantContent = await WithMaxTokensFallbackAsync(
            options,
            async (opts, token) =>
            {
                var response = await _client.CompleteAsync(opts, token);
                return response.Value.Content;
            }, ct);

        // Append the assistant's reply to history so the next ChatAsync call
        // sees the full conversation thread and can reference prior context.
        _conversationHistory.Add(new ChatRequestAssistantMessage(assistantContent));
        return assistantContent;
    }

    /// <summary>
    /// Streams the assistant reply token-by-token, calling <paramref name="onToken"/>
    /// for each fragment. Useful for interactive plan sessions where the user sees
    /// the AI response as it arrives.
    ///
    /// No per-request timeout applied — same rationale as <see cref="ChatAsync"/>.
    ///
    /// Parameters:
    ///   - userMessage: the user's message to send to the AI
    ///   - onToken: callback invoked for each token as it arrives
    ///   - ct: cancellation token for async operations
    ///
    /// Side effects:
    ///   - Calls onToken(fragment) for each streamed token
    ///   - Appends the full response to _conversationHistory
    /// </summary>
    public async Task StreamChatAsync(
        string userMessage,
        Action<string> onToken,
        CancellationToken ct = default)
    {
        _conversationHistory.Add(new ChatRequestUserMessage(userMessage));

        var options = BuildConversationOptions(maxTokens: 4096);
        // Accumulate streamed tokens locally so we can append the complete response
        // to the conversation history. We can't add to history until streaming is done
        // because the assistant message requires the full text.
        var fullResponse = new System.Text.StringBuilder();

        await WithMaxTokensFallbackAsync(
            options,
            async (opts, token) =>
            {
                // Stream each token from the API response as it arrives from the network.
                await foreach (var update in await _client.CompleteStreamingAsync(opts, token))
                {
                    if (!string.IsNullOrEmpty(update.ContentUpdate))
                    {
                        // Pass the token to the UI callback for immediate display.
                        onToken(update.ContentUpdate);
                        // Also buffer it locally so we have the full response for history.
                        fullResponse.Append(update.ContentUpdate);
                    }
                }
                return fullResponse.ToString(); // dummy return for generic helper
            }, ct);

        // Now that streaming is complete, append the full response to the conversation
        // thread so subsequent calls see the complete exchange in context.
        _conversationHistory.Add(new ChatRequestAssistantMessage(fullResponse.ToString()));
    }

    /// <summary>
    /// Sends a stateless two-message request (system + user) and returns the reply.
    /// Does not affect the conversation history. Used for batch analysis calls.
    ///
    /// A per-request <paramref name="timeoutSeconds"/> guard prevents the call from
    /// hanging indefinitely when a model responds slowly (observed with gpt-5-mini).
    /// The timeout is linked with <paramref name="ct"/> so user Ctrl+C still propagates
    /// as <see cref="OperationCanceledException"/> with <c>ct.IsCancellationRequested == true</c>,
    /// while a timeout fires with <c>ct.IsCancellationRequested == false</c> — callers
    /// can use that distinction to skip a timed-out group instead of aborting the whole run.
    ///
    /// Edge case — retry-under-timeout: <see cref="WithMaxTokensFallbackAsync{T}"/> may issue
    /// a second request (without MaxTokens) when the first returns HTTP 400. If the timeout fires
    /// between the two attempts the retry is also cancelled immediately. This surfaces as a timeout
    /// cancellation rather than a successful retry result, which is the correct behaviour.
    ///
    /// Parameters:
    ///   - systemPrompt: system instruction message
    ///   - userPrompt: user message with context to analyze
    ///   - ct: cancellation token (user Ctrl+C will have IsCancellationRequested == true)
    ///   - maxTokens: response token limit (default: 1,500; set to null for unlimited)
    ///   - timeoutSeconds: per-request timeout (default: 45; must be 1–300)
    ///
    /// Returns:
    ///   - Raw text response from the model
    ///
    /// Exceptions:
    ///   - ArgumentOutOfRangeException: if timeoutSeconds is not in range [1, 300]
    ///   - OperationCanceledException: if user Ctrl+C or timeout fires
    ///   - Azure.RequestFailedException: if the API returns an error
    ///
    /// IMPORTANT: Callers must <c>await</c> this method — do not fire-and-forget, as the
    /// <c>using</c> blocks for <c>timeoutCts</c> and <c>linkedCts</c> are tied to this method's
    /// async state machine lifetime.
    /// </summary>
    public async Task<string> AnalyzeOneShot(
        string systemPrompt,
        string userPrompt,
        CancellationToken ct = default,
        int maxTokens = 1_500,
        int timeoutSeconds = 45)
    {
        // Guard against nonsensical values: <1 s is always a timeout, >300 s defeats the purpose
        // of having a guard (would allow indefinite hangs on slow models anyway).
        if (timeoutSeconds is < 1 or > 300)
            throw new ArgumentOutOfRangeException(nameof(timeoutSeconds),
                $"timeoutSeconds must be between 1 and 300 (got {timeoutSeconds}).");

        // Create a deadline-based CancellationTokenSource so this per-request timeout
        // fires if the API doesn't respond in time.
        using var timeoutCts = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds));

        // Link the user's cancellation token (Ctrl+C) with the timeout token so either
        // event (timeout OR user cancel) will trigger the combined linkedCts.Token.
        // IMPORTANT: both CTS instances are disposed when this async method's state machine
        // unwinds — callers MUST await this method; fire-and-forget would leak the handles.
        using var linkedCts  = CancellationTokenSource.CreateLinkedTokenSource(ct, timeoutCts.Token);

        var options = new ChatCompletionsOptions
        {
            Model = _model,
            MaxTokens = maxTokens,
            Messages =
            {
                new ChatRequestSystemMessage(systemPrompt),
                new ChatRequestUserMessage(userPrompt)
            }
        };

        return await WithMaxTokensFallbackAsync(
            options,
            async (opts, token) =>
            {
                var response = await _client.CompleteAsync(opts, token);
                return response.Value.Content;
            }, linkedCts.Token);
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Builds a ChatCompletionsOptions pre-populated with the current conversation
    /// history and the configured model/maxTokens. Shared by ChatAsync and StreamChatAsync.
    ///
    /// Parameters:
    ///   - maxTokens: response token limit
    ///
    /// Returns:
    ///   - ChatCompletionsOptions with _conversationHistory appended
    /// </summary>
    private ChatCompletionsOptions BuildConversationOptions(int maxTokens)
    {
        var options = new ChatCompletionsOptions
        {
            Model = _model,
            MaxTokens = maxTokens
        };
        foreach (var msg in _conversationHistory)
            options.Messages.Add(msg);
        return options;
    }

    /// <summary>
    /// Executes <paramref name="invoke"/> with the given options.
    /// If the model returns HTTP 400 "unsupported_parameter" for max_tokens
    /// (e.g. gpt-5-mini requires max_completion_tokens instead), clears MaxTokens
    /// and retries once — letting the model use its default output length.
    ///
    /// This provides transparent compatibility with new models that change their
    /// parameter names or constraints after release.
    ///
    /// Parameters:
    ///   - options: ChatCompletionsOptions (mutated on fallback path)
    ///   - invoke: async function to call (e.g., _client.CompleteAsync)
    ///   - ct: cancellation token for async operations
    ///
    /// Returns:
    ///   - Result from invoke()
    ///
    /// Side effects:
    ///   - On HTTP 400 "unsupported_parameter", clears options.MaxTokens and retries once
    ///   - WARNING: Mutates options.MaxTokens on the fallback path.
    ///   - Do not pass a shared ChatCompletionsOptions instance across concurrent calls.
    /// </summary>
    private static async Task<T> WithMaxTokensFallbackAsync<T>(
        ChatCompletionsOptions options,
        Func<ChatCompletionsOptions, CancellationToken, Task<T>> invoke,
        CancellationToken ct)
    {
        try
        {
            return await invoke(options, ct);
        }
        catch (RequestFailedException ex)
            when (ex.ErrorCode == "unsupported_parameter" && ex.Message.Contains("max_tokens"))
        {
            // Newer models reject MaxTokens parameter; retry without it so the model
            // can use its built-in completion token default (typically sufficient for SDD).
            // This mutation is safe because each call gets a fresh ChatCompletionsOptions.
            options.MaxTokens = null;
            return await invoke(options, ct);
        }
    }

    // ── SDD planning ─────────────────────────────────────────────────────────

    /// <summary>
    /// Asks the AI to determine which SDD checklist items apply to the described
    /// project, then returns a cloned and annotated <see cref="SddDocument"/>.
    ///
    /// Uses AnalyzeOneShot to make a stateless API call, avoiding the conversation
    /// history used by plan interactive mode.
    ///
    /// Parameters:
    ///   - projectName: user-supplied project name
    ///   - projectDescription: detailed project description
    ///   - planningNotes: accumulated conversation history from planning session
    ///   - templateDoc: the full SDD template with all available items
    ///   - ct: cancellation token for async operations
    ///
    /// Returns:
    ///   - A cloned SddDocument with IsChecked flags set based on AI analysis
    ///   - All metadata updated (ProjectName, Description, GeneratedAt)
    ///   - Original templateDoc is unmodified
    ///
    /// Side effects:
    ///   - Makes one API call to GitHub Models
    ///   - Clones all modules, subsections, and items
    /// </summary>
    public async Task<SddDocument> GenerateSddFromPlanningSession(
        string projectName,
        string projectDescription,
        string planningNotes,
        SddDocument templateDoc,
        CancellationToken ct = default)
    {
        // Summarize the available modules so the AI knows what it's working with.
        // This is more compact than sending the full description for each item.
        var modulesSummary = string.Join("\n", templateDoc.Modules.Select(m =>
            $"Module {m.Number}: {m.Name} ({m.TotalItems} items)"));

        const string systemPrompt = """
            You are an expert software architect specializing in Spec-Driven Development (SDD).
            Your task is to analyze a project description and planning notes, then determine which
            SDD checklist items should be checked (marked as implemented/required) for this project.

            Rules:
            1. Only check items that are genuinely relevant to the described project.
            2. For a simple project, fewer items will be checked.
            3. For a complex enterprise project, more items will be checked.
            4. Return ONLY a JSON array of item IDs that should be checked.
            5. Example response format: ["M1.1.1", "M1.1.2", "M2.1.1", "M2.2.1"]
            6. Do NOT include any other text, just the JSON array.
            """;

        var userPrompt = $"""
            Project Name: {projectName}
            Project Description: {projectDescription}
            Planning Notes: {planningNotes}

            Available SDD Modules:
            {modulesSummary}

            All available item IDs (determine which to check):
            {string.Join(", ", templateDoc.Modules.SelectMany(m => m.AllItems).Select(i => i.Id))}

            Return a JSON array of item IDs that should be checked for this project.
            """;

        var jsonResponse = await AnalyzeOneShot(systemPrompt, userPrompt, ct);
        var checkedIds = ParseJsonArrayResponse(jsonResponse);

        // Clone the template so we can mark items without mutating the original.
        var resultDoc = CloneDocument(templateDoc);
        resultDoc.ProjectName = projectName;
        resultDoc.Description = projectDescription;
        resultDoc.GeneratedAt = DateTime.UtcNow;

        // Apply the AI-determined checks to the cloned document.
        foreach (var module in resultDoc.Modules)
        foreach (var subsection in module.Subsections)
        foreach (var item in subsection.Items)
            item.IsChecked = checkedIds.Contains(item.Id);

        return resultDoc;
    }

    // ── Private parsing helpers ───────────────────────────────────────────────

    /// <summary>
    /// Strips markdown code fences (``` or ```json) and parses a JSON array of
    /// SDD item ID strings. Falls back to regex extraction on parse failure.
    ///
    /// Gracefully handles AI responses that include markdown formatting or other text
    /// around the actual JSON array.
    ///
    /// Parameters:
    ///   - json: raw JSON response from the AI (may include markdown fences, comments)
    ///
    /// Returns:
    ///   - HashSet of item IDs extracted from the JSON array
    ///   - Empty HashSet if no valid array can be parsed
    ///
    /// Security:
    ///   - Caps results at MaxIdsPerResponse to prevent memory exhaustion (CWE-400)
    /// </summary>
    internal static HashSet<string> ParseJsonArrayResponse(string json)
    {
        var cleaned = StripMarkdownCodeFence(json);

        // Locate the JSON array bounds to handle cases where the AI wraps a response
        // in other text or comments around the actual JSON array.
        var start = cleaned.IndexOf('[');
        var end = cleaned.LastIndexOf(']');
        if (start < 0 || end < 0) return new HashSet<string>();

        cleaned = cleaned[start..(end + 1)];

        try
        {
            var ids = System.Text.Json.JsonSerializer.Deserialize<List<string>>(cleaned) ?? new();
            // Cap the normal JSON path to prevent a runaway AI response flooding memory (CWE-400).
            return ids.Take(MaxIdsPerResponse).ToHashSet();
        }
        catch (System.Text.Json.JsonException)
        {
            // Fallback: extract any M-prefixed IDs mentioned anywhere in the response.
            // This is a graceful degradation: if the AI's JSON is malformed but still
            // contains readable IDs (e.g. "M1.1.1"), we'll capture them.
            // Apply the same 500-ID cap as the JSON path to bound memory usage (CWE-400).
            // SddItemIdRegex is compiled (RegexOptions.Compiled) so this hot fallback path
            // pays no repeated interpretation overhead.
            var matches = SddItemIdRegex.Matches(cleaned);
            return matches.Cast<System.Text.RegularExpressions.Match>()
                          .Take(MaxIdsPerResponse)
                          .Select(m => m.Value)
                          .ToHashSet();
        }
    }

    /// <summary>
    /// Removes a leading ``` or ```json fence and trailing ``` from AI responses.
    /// Consolidates the two slightly different stripping approaches previously used
    /// in ParseAnalysisResponse and GenerateOverallSummaryAsync.
    ///
    /// Handles multi-line code blocks:
    ///   ```json
    ///   {"data": "..."}
    ///   ```
    ///
    /// Also handles inline fences:
    ///   ```{"data": "..."}```
    ///
    /// Parameters:
    ///   - raw: raw AI response text
    ///
    /// Returns:
    ///   - Content without markdown code fences
    /// </summary>
    internal static string StripMarkdownCodeFence(string raw)
    {
        var trimmed = raw.Trim();
        if (!trimmed.StartsWith("```")) return trimmed;

        // Skip the opening fence line (``` or ```json), collect until closing ```.
        // This allows the AI to wrap responses in code blocks for syntax highlighting.
        // Span-based scan avoids allocating a string[] from Split + a LINQ enumerator chain.
        var firstNewline = trimmed.IndexOf('\n');
        if (firstNewline < 0) return string.Empty;

        var remaining = trimmed.AsSpan(firstNewline + 1);
        var sb = new System.Text.StringBuilder(remaining.Length);
        while (remaining.Length > 0)
        {
            var nl      = remaining.IndexOf('\n');
            var line    = nl < 0 ? remaining : remaining.Slice(0, nl);

            // Stop at the closing fence (line starts with ``` after any leading whitespace).
            if (line.TrimStart().StartsWith("```")) break;

            if (sb.Length > 0) sb.Append('\n');
            sb.Append(line);

            if (nl < 0) break;
            remaining = remaining.Slice(nl + 1);
        }
        return sb.ToString().Trim();
    }

    /// <summary>
    /// Creates a deep copy of an SddDocument with all modules, subsections, and items.
    ///
    /// Used by GenerateSddFromPlanningSession to avoid mutating the template.
    /// All properties (including Evidence and Notes) are copied.
    ///
    /// Parameters:
    ///   - source: the SddDocument to clone
    ///
    /// Returns:
    ///   - A new SddDocument with identical structure and values
    ///
    /// Time complexity: O(M*S*I) where M = modules, S = subsections, I = items
    /// </summary>
    internal static SddDocument CloneDocument(SddDocument source)
    {
        var doc = new SddDocument
        {
            ProjectName = source.ProjectName,
            Description = source.Description,
            Version = source.Version,
            GeneratedAt = source.GeneratedAt,
            GeneratedBy = source.GeneratedBy
        };

        foreach (var module in source.Modules)
        {
            var newModule = new SddModule
            {
                Number = module.Number,
                Name = module.Name
            };

            foreach (var sub in module.Subsections)
            {
                var newSub = new SddSubsection
                {
                    Number = sub.Number,
                    Name = sub.Name
                };

                foreach (var item in sub.Items)
                {
                    newSub.Items.Add(new SddChecklistItem
                    {
                        Id = item.Id,
                        Description = item.Description,
                        IsChecked = item.IsChecked,
                        Evidence = item.Evidence,
                        Notes = item.Notes
                    });
                }

                newModule.Subsections.Add(newSub);
            }

            doc.Modules.Add(newModule);
        }

        return doc;
    }
}
