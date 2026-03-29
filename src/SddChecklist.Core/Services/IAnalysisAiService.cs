// IAnalysisAiService — abstraction over AI model completion endpoint.
//
// Architecture: Strategy pattern for AI backend selection
// Responsibilities:
//   - Define the interface for one-shot (stateless) analysis calls
//   - Abstraction allows testing without real network calls (Moq mock)
//   - Decouples ProjectAnalyzerService from GitHubCopilotService implementation
//
// Implementations:
//   - GitHubCopilotService: production implementation using Azure.AI.Inference
//   - MockAnalysisAiService (in unit tests): predefined responses for deterministic testing
//
// Usage:
//   // Production
//   IAnalysisAiService ai = new GitHubCopilotService(token, "gpt-4o-mini");
//
//   // Testing
//   var mockAi = new Mock<IAnalysisAiService>();
//   mockAi.Setup(x => x.AnalyzeOneShot(It.IsAny<string>(), ...))
//         .ReturnsAsync("{\"checkedIds\":[\"M1.1.1\"]}");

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
    /// the model's reply as a raw string.
    ///
    /// Parameters:
    ///   - systemPrompt: system instruction message (e.g., "You are an SDD auditor")
    ///   - userPrompt: user message with code/requirements to analyze
    ///   - ct: cancellation token for async operations (default: none)
    ///   - maxTokens: maximum tokens in the response (default: 1,500)
    ///   - timeoutSeconds: per-request timeout in seconds (default: 45)
    ///
    /// Returns:
    ///   - Raw string response from the model (may include markdown, JSON, or plain text)
    ///
    /// Exceptions:
    ///   - OperationCanceledException: if ct is cancelled or timeout fires
    ///   - Azure.RequestFailedException: if the API returns an error status
    ///   - Other exceptions: network errors, deserialization errors, etc.
    ///
    /// Timeout semantics:
    ///   - Per-request timeout is linked with the user's cancellation token (ct)
    ///   - If timeout fires, OperationCanceledException is thrown with ct.IsCancellationRequested == false
    ///   - If user cancels (Ctrl+C), OperationCanceledException is thrown with ct.IsCancellationRequested == true
    ///   - Callers can distinguish between the two by checking this flag
    ///
    /// See <see cref="GitHubCopilotService.AnalyzeOneShot"/> for implementation details,
    /// including MaxTokens fallback behavior for models that don't support the parameter.
    /// </summary>
    Task<string> AnalyzeOneShot(
        string systemPrompt,
        string userPrompt,
        CancellationToken ct = default,
        int maxTokens = 1_500,
        int timeoutSeconds = 45);
}
