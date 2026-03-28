using Azure;
using Azure.AI.Inference;
using SddChecklist.Core.Models;

namespace SddChecklist.Core.Services;

public class GitHubCopilotService
{
    private readonly ChatCompletionsClient _client;
    private readonly string _model;
    private readonly List<ChatRequestMessage> _conversationHistory = new();

    public GitHubCopilotService(string githubToken, string model = "gpt-4o-mini")
    {
        var endpoint = new Uri("https://models.inference.ai.azure.com");
        var credential = new AzureKeyCredential(githubToken);
        _client = new ChatCompletionsClient(endpoint, credential);
        _model = model;
    }

    public void ResetConversation() => _conversationHistory.Clear();

    public void AddSystemMessage(string content)
    {
        _conversationHistory.Add(new ChatRequestSystemMessage(content));
    }

    public async Task<string> ChatAsync(
        string userMessage,
        CancellationToken ct = default)
    {
        _conversationHistory.Add(new ChatRequestUserMessage(userMessage));

        var options = new ChatCompletionsOptions
        {
            Model = _model,
            MaxTokens = 4096
        };

        foreach (var msg in _conversationHistory)
            options.Messages.Add(msg);

        var response = await _client.CompleteAsync(options, ct);
        var assistantContent = response.Value.Content;

        _conversationHistory.Add(new ChatRequestAssistantMessage(assistantContent));
        return assistantContent;
    }

    public async Task StreamChatAsync(
        string userMessage,
        Action<string> onToken,
        CancellationToken ct = default)
    {
        _conversationHistory.Add(new ChatRequestUserMessage(userMessage));

        var options = new ChatCompletionsOptions
        {
            Model = _model,
            MaxTokens = 4096
        };

        foreach (var msg in _conversationHistory)
            options.Messages.Add(msg);

        var fullResponse = new System.Text.StringBuilder();

        await foreach (var update in await _client.CompleteStreamingAsync(options, ct))
        {
            if (!string.IsNullOrEmpty(update.ContentUpdate))
            {
                onToken(update.ContentUpdate);
                fullResponse.Append(update.ContentUpdate);
            }
        }

        _conversationHistory.Add(new ChatRequestAssistantMessage(fullResponse.ToString()));
    }

    public async Task<string> AnalyzeOneShot(
        string systemPrompt,
        string userPrompt,
        CancellationToken ct = default,
        int maxTokens = 1_500)
    {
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

        var response = await _client.CompleteAsync(options, ct);
        return response.Value.Content;
    }

    public async Task<SddDocument> GenerateSddFromPlanningSession(
        string projectName,
        string projectDescription,
        string planningNotes,
        SddDocument templateDoc,
        CancellationToken ct = default)
    {
        var modulesSummary = string.Join("\n", templateDoc.Modules.Select(m =>
            $"Module {m.Number}: {m.Name} ({m.TotalItems} items)"));

        var systemPrompt = """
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

        // Parse the JSON array
        var checkedIds = ParseJsonArrayResponse(jsonResponse);

        // Clone the doc and apply checks
        var resultDoc = CloneDocument(templateDoc);
        resultDoc.ProjectName = projectName;
        resultDoc.Description = projectDescription;
        resultDoc.GeneratedAt = DateTime.UtcNow;

        foreach (var module in resultDoc.Modules)
        foreach (var subsection in module.Subsections)
        foreach (var item in subsection.Items)
            item.IsChecked = checkedIds.Contains(item.Id);

        return resultDoc;
    }

    private static HashSet<string> ParseJsonArrayResponse(string json)
    {
        var cleaned = json.Trim();

        // Remove markdown code blocks if present
        if (cleaned.StartsWith("```"))
        {
            var lines = cleaned.Split('\n');
            cleaned = string.Join("\n", lines.Skip(1).TakeWhile(l => !l.StartsWith("```")));
        }

        // Find JSON array
        var start = cleaned.IndexOf('[');
        var end = cleaned.LastIndexOf(']');
        if (start < 0 || end < 0) return new HashSet<string>();

        cleaned = cleaned[start..(end + 1)];

        try
        {
            var ids = System.Text.Json.JsonSerializer.Deserialize<List<string>>(cleaned) ?? new();
            return ids.ToHashSet();
        }
        catch
        {
            // Fallback: extract M-prefixed IDs with regex
            var matches = System.Text.RegularExpressions.Regex.Matches(cleaned, @"M\d+\.\d+\.\d+");
            return matches.Select(m => m.Value).ToHashSet();
        }
    }

    private static SddDocument CloneDocument(SddDocument source)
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
