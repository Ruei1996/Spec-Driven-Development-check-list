namespace SddChecklist.Core.Services;

/// <summary>
/// Loads key=value pairs from a .env file into the current process environment.
/// Supports comment lines (#), quoted values, and inline comments.
/// </summary>
public static class DotenvLoader
{
    public static void Load(string? envFilePath = null)
    {
        var candidates = new List<string>();

        if (!string.IsNullOrEmpty(envFilePath))
            candidates.Add(envFilePath);

        candidates.Add(Path.Combine(Directory.GetCurrentDirectory(), ".env"));
        candidates.Add(Path.Combine(AppContext.BaseDirectory, ".env"));

        foreach (var path in candidates)
        {
            if (!File.Exists(path)) continue;

            foreach (var rawLine in File.ReadAllLines(path))
            {
                var line = rawLine.Trim();

                // Skip blank lines and comments
                if (string.IsNullOrEmpty(line) || line.StartsWith('#'))
                    continue;

                var eqIdx = line.IndexOf('=');
                if (eqIdx <= 0) continue;

                var key = line[..eqIdx].Trim();
                var rawValue = line[(eqIdx + 1)..].Trim();

                // Remove surrounding quotes
                if ((rawValue.StartsWith('"') && rawValue.EndsWith('"')) ||
                    (rawValue.StartsWith('\'') && rawValue.EndsWith('\'')))
                {
                    rawValue = rawValue[1..^1];
                }
                else
                {
                    // Strip inline comments (# comment)
                    var commentIdx = rawValue.IndexOf(" #");
                    if (commentIdx >= 0)
                        rawValue = rawValue[..commentIdx].Trim();
                }

                // Only set if not already set by OS environment
                if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable(key)))
                    Environment.SetEnvironmentVariable(key, rawValue);
            }

            break; // Use first .env file found
        }
    }

    public static string? GetToken() =>
        Environment.GetEnvironmentVariable("GITHUB_TOKEN")
        ?? Environment.GetEnvironmentVariable("GH_TOKEN");

    public static string GetModel(string defaultModel = "gpt-4o-mini") =>
        Environment.GetEnvironmentVariable("SDD_AI_MODEL") ?? defaultModel;

    public static string? GetOutputDir() =>
        Environment.GetEnvironmentVariable("SDD_OUTPUT_DIR");
}
