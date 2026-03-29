// DotenvLoader — loads environment variables from .env files.
//
// Architecture: Static utility for environment initialization
// Responsibilities:
//   - Parse .env files (KEY=VALUE format)
//   - Skip comments, validate keys, handle quotes
//   - Load into process environment without overwriting OS variables
//   - Prevent credential injection by validating key names
//
// Security considerations:
//   - Intentionally excludes AppContext.BaseDirectory (NuGet cache — user-writable)
//   - Only accepts keys matching [A-Za-z_][A-Za-z0-9_]* to prevent env corruption
//   - Does not override existing OS environment variables (CI/CD precedence)
//   - Parses each line independently so malformed lines don't abort the whole file
//
// Usage:
//   DotenvLoader.Load();  // Load from .env in current directory
//   var token = DotenvLoader.GetToken();  // Priority: GITHUB_TOKEN → GH_TOKEN → null
//   var model = DotenvLoader.GetModel("gpt-4o-mini");  // SDD_AI_MODEL with default fallback

using System.Text.RegularExpressions;

namespace SddChecklist.Core.Services;

/// <summary>
/// Loads KEY=VALUE pairs from a .env file into the current process environment.
///
/// Parsing rules:
/// - Lines starting with '#' are comments and are skipped.
/// - Values may be surrounded by single or double quotes; the quotes are stripped.
/// - Unquoted values may have trailing inline comments (# ...) which are stripped.
/// - If a variable is already set in the OS environment, the .env value is ignored
///   so that CI/CD environment variables always take precedence over local .env files.
/// - Only keys matching [A-Za-z_][A-Za-z0-9_]* are accepted to prevent environment corruption.
/// - Each line is parsed independently; a malformed line does not abort parsing.
/// </summary>
public static class DotenvLoader
{
    // Valid env var key: starts with letter or underscore, followed by word chars only.
    // This pattern prevents injection of malformed variable names that could corrupt
    // the environment or cause issues on systems with strict env var validation.
    private static readonly Regex ValidKeyRegex =
        new(@"^[A-Za-z_][A-Za-z0-9_]*$", RegexOptions.Compiled);

    /// <summary>
    /// Loads the first .env file found, checking these locations in order:
    /// 1. <paramref name="envFilePath"/> (if supplied explicitly)
    /// 2. &lt;current working directory&gt;/.env
    ///
    /// NOTE: AppContext.BaseDirectory is intentionally excluded — on a globally-installed
    /// .NET tool it points to a user-writable NuGet cache directory, which could allow
    /// an attacker who can write to that directory to inject environment variables.
    /// This prevents SECURITY HIGH-01 (untrusted directory traversal).
    ///
    /// Parameters:
    ///   - envFilePath: optional explicit path to a .env file to load
    ///
    /// Side effects:
    ///   - Reads file(s) from disk
    ///   - Calls Environment.SetEnvironmentVariable for each valid KEY=VALUE pair
    ///   - Does not override existing OS environment variables
    /// </summary>
    public static void Load(string? envFilePath = null)
    {
        var candidates = new List<string>();

        if (!string.IsNullOrEmpty(envFilePath))
            candidates.Add(envFilePath);

        candidates.Add(Path.Combine(Directory.GetCurrentDirectory(), ".env"));

        foreach (var path in candidates)
        {
            if (!File.Exists(path)) continue;

            foreach (var rawLine in File.ReadAllLines(path))
            {
                // Each line is parsed independently so a bad line never aborts parsing.
                try
                {
                    var line = rawLine.Trim();

                    // Skip blank lines and comment lines.
                    if (string.IsNullOrEmpty(line) || line.StartsWith('#'))
                        continue;

                    var eqIdx = line.IndexOf('=');
                    if (eqIdx <= 0) continue; // no '=' found or key is empty

                    var key      = line[..eqIdx].Trim();
                    var rawValue = line[(eqIdx + 1)..].Trim();

                    // SECURITY: Reject keys with non-standard characters to prevent
                    // environment block corruption on some platforms (CWE-74: Improper Neutralization of Special Elements in Environment).
                    if (!ValidKeyRegex.IsMatch(key)) continue;

                    // Strip surrounding quotes (require length >= 2 to avoid stripping a lone quote).
                    // Supports both single and double quotes: "value" or 'value'
                    if (rawValue.Length >= 2 &&
                        ((rawValue.StartsWith('"')  && rawValue.EndsWith('"'))  ||
                         (rawValue.StartsWith('\'') && rawValue.EndsWith('\''))))
                    {
                        rawValue = rawValue[1..^1];
                    }
                    else
                    {
                        // Strip inline comments: VALUE # comment → VALUE
                        // Only apply to unquoted values (quoted values can contain # safely).
                        var commentIdx = rawValue.IndexOf(" #");
                        if (commentIdx >= 0)
                            rawValue = rawValue[..commentIdx].Trim();
                    }

                    // Do not override values already present in the OS environment.
                    // This allows CI/CD systems and shell exports to take precedence over .env files,
                    // which is the standard behavior for dotenv loaders.
                    if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable(key)))
                        Environment.SetEnvironmentVariable(key, rawValue);
                }
                catch (Exception ex)
                {
                    // Log parsing errors to debug output without aborting.
                    // This allows the loader to skip malformed lines and continue processing.
                    System.Diagnostics.Debug.WriteLine(
                        $"[DotenvLoader] Failed to parse line: {ex.Message}");
                }
            }

            break; // Use only the first .env file found.
        }
    }

    // ── Typed accessors ───────────────────────────────────────────────────────

    /// <summary>
    /// Returns the GitHub token from environment variables.
    /// Priority: GITHUB_TOKEN → GH_TOKEN (GitHub CLI env var, documented fallback).
    /// Returns null if neither is set (the CLI will prompt the user interactively).
    ///
    /// NOTE: GH_TOKEN is the environment variable set by the GitHub CLI (`gh`).
    /// If you have the GitHub CLI installed and authenticated, this tool will
    /// automatically reuse your existing token without further configuration.
    ///
    /// Returns:
    ///   - The token string if found
    ///   - null if no token is present in the environment
    /// </summary>
    public static string? GetToken() =>
        Environment.GetEnvironmentVariable("GITHUB_TOKEN")
        ?? Environment.GetEnvironmentVariable("GH_TOKEN");

    /// <summary>
    /// Returns the AI model name from SDD_AI_MODEL, falling back to
    /// <paramref name="defaultModel"/> ("gpt-4o-mini" when not specified).
    /// Both sdd plan and sdd analyze call this method so they use the same model.
    ///
    /// Parameters:
    ///   - defaultModel: fallback model name if SDD_AI_MODEL is not set (default: "gpt-4o-mini")
    ///
    /// Returns:
    ///   - Value of SDD_AI_MODEL environment variable if set
    ///   - defaultModel otherwise
    ///
    /// Examples:
    ///   DotenvLoader.GetModel() → "gpt-4o-mini"  (if SDD_AI_MODEL not set)
    ///   DotenvLoader.GetModel("gpt-5-mini") → "gpt-5-mini"  (if SDD_AI_MODEL not set)
    /// </summary>
    public static string GetModel(string defaultModel = "gpt-4o-mini") =>
        Environment.GetEnvironmentVariable("SDD_AI_MODEL") ?? defaultModel;

    /// <summary>
    /// Returns the output directory from SDD_OUTPUT_DIR, or null if not set
    /// (commands fall back to the project path or current directory).
    ///
    /// Returns:
    ///   - Value of SDD_OUTPUT_DIR if set
    ///   - null otherwise (caller will use CWD or project-path default)
    /// </summary>
    public static string? GetOutputDir() =>
        Environment.GetEnvironmentVariable("SDD_OUTPUT_DIR");
}
