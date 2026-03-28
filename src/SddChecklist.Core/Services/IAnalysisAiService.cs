namespace SddChecklist.Core.Services;

/// <summary>
/// Abstraction over the AI completion endpoint consumed by <see cref="ProjectAnalyzerService"/>.
///
/// Implemented by <see cref="GitHubCopilotService"/> in production.
/// Replaced by a test double (Moq mock) in unit tests so <see cref="ProjectAnalyzerService"/>
/// can be exercised without making real network calls.
/// </summary>
public interface IAnalysisAiService
{
    /// <summary>
    /// Sends a stateless two-message request (system prompt + user prompt) and returns
    /// the model's reply as a raw string. See <see cref="GitHubCopilotService.AnalyzeOneShot"/>
    /// for the full contract, timeout semantics, and MaxTokens fallback behaviour.
    /// </summary>
    Task<string> AnalyzeOneShot(
        string systemPrompt,
        string userPrompt,
        CancellationToken ct = default,
        int maxTokens = 1_500,
        int timeoutSeconds = 45);
}
