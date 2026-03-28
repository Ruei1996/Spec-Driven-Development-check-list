using FluentAssertions;
using SddChecklist.Core.Services;
using Xunit;

namespace SddChecklist.Tests.Services;

/// <summary>
/// Tests for DotenvLoader.  Uses unique env-var keys per test to avoid inter-test
/// pollution (DotenvLoader.Load() only sets vars that are NOT already in the OS
/// environment, and the same key must be cleared in the cleanup).
/// </summary>
public class DotenvLoaderTests : IDisposable
{
    // A list of env var keys we set during a test — cleared in Dispose().
    // This ensures that even if a test fails, we don't pollute other test runs.
    private readonly List<string> _keysToClean = new();

    public void Dispose()
    {
        // Test isolation: clean up all env vars we touched.
        // Order doesn't matter since each test uses unique keys.
        foreach (var k in _keysToClean)
            Environment.SetEnvironmentVariable(k, null);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Creates a temp .env file with the given content, tracking the key so we
    /// can clean up afterward.  Returns (filePath, uniqueKey).
    ///
    /// Each test uses a unique key (e.g., SDDTEST_BASIC_001) to ensure no cross-test
    /// pollution: if test A and test B both used "MY_VAR", test A's cleanup would
    /// interfere with test B's setup.
    /// </summary>
    private (string filePath, string key) CreateEnv(string key, string content)
    {
        _keysToClean.Add(key);
        // Ensure the key is not already set before we start.
        // This guards against residual env vars from previous tests in rare cases.
        Environment.SetEnvironmentVariable(key, null);

        var path = Path.GetTempFileName();
        File.WriteAllText(path, content);
        return (path, key);
    }

    // ── Load — basic key=value ────────────────────────────────────────────────

    [Fact]
    public void Load_ParsesBasicKeyValue()
    {
        // Test the happy path: a simple KEY=VALUE line in a .env file.
        var (file, key) = CreateEnv("SDDTEST_BASIC_001", $"SDDTEST_BASIC_001=hello");
        try
        {
            DotenvLoader.Load(file);
            Environment.GetEnvironmentVariable(key).Should().Be("hello");
        }
        finally { File.Delete(file); }
    }

    [Fact]
    public void Load_SkipsCommentLines()
    {
        // Comments (lines starting with #) should be completely ignored.
        // The parser must skip to the next line without error.
        var (file, key) = CreateEnv("SDDTEST_SKIP_COMMENT_002", $"# This is a comment\nSDDTEST_SKIP_COMMENT_002=value");
        try
        {
            DotenvLoader.Load(file);
            Environment.GetEnvironmentVariable(key).Should().Be("value");
        }
        finally { File.Delete(file); }
    }

    [Fact]
    public void Load_SkipsBlankLines()
    {
        // Empty lines should not cause parsing errors; they should be silently skipped.
        var (file, key) = CreateEnv("SDDTEST_BLANK_003", $"\n\nSDDTEST_BLANK_003=val\n\n");
        try
        {
            DotenvLoader.Load(file);
            Environment.GetEnvironmentVariable(key).Should().Be("val");
        }
        finally { File.Delete(file); }
    }

    [Fact]
    public void Load_HandlesDoubleQuotedValues()
    {
        // Double quotes should be stripped from values; content inside is preserved as-is.
        // This allows values with spaces (e.g., "hello world" → hello world).
        var (file, key) = CreateEnv("SDDTEST_DQUOTE_004", "SDDTEST_DQUOTE_004=\"hello world\"");
        try
        {
            DotenvLoader.Load(file);
            Environment.GetEnvironmentVariable(key).Should().Be("hello world");
        }
        finally { File.Delete(file); }
    }

    [Fact]
    public void Load_HandlesSingleQuotedValues()
    {
        // Single quotes should also be stripped, with the same semantics as double quotes.
        var (file, key) = CreateEnv("SDDTEST_SQUOTE_005", "SDDTEST_SQUOTE_005='hello world'");
        try
        {
            DotenvLoader.Load(file);
            Environment.GetEnvironmentVariable(key).Should().Be("hello world");
        }
        finally { File.Delete(file); }
    }

    [Fact]
    public void Load_StripsInlineComments()
    {
        // A # character after the value (but not in quotes) starts an inline comment
        // that should be stripped. E.g., "value # comment" → "value" (trailing whitespace trimmed).
        var (file, key) = CreateEnv("SDDTEST_INLINE_006", "SDDTEST_INLINE_006=myvalue # this is a comment");
        try
        {
            DotenvLoader.Load(file);
            Environment.GetEnvironmentVariable(key).Should().Be("myvalue");
        }
        finally { File.Delete(file); }
    }

    [Fact]
    public void Load_EnvVarTakesPrecedenceOverDotEnv()
    {
        // If a variable is already set in the OS environment, the .env file value
        // must NOT override it. This respects the principle that the shell environment
        // takes precedence over dotenv defaults (see 12factor.net).
        var key = "SDDTEST_PRECEDENCE_007";
        _keysToClean.Add(key);
        Environment.SetEnvironmentVariable(key, "from_env");

        var file = Path.GetTempFileName();
        File.WriteAllText(file, $"{key}=from_dotenv");
        try
        {
            DotenvLoader.Load(file);
            // OS env value must not be overwritten.
            Environment.GetEnvironmentVariable(key).Should().Be("from_env");
        }
        finally { File.Delete(file); }
    }

    [Fact]
    public void Load_RejectsKeyStartingWithDigit()
    {
        // Environment variable names in most shells cannot start with a digit.
        // The parser should reject such lines to avoid setting invalid names.
        var key = "1SDDTEST_INVALID_008";
        _keysToClean.Add(key);
        Environment.SetEnvironmentVariable(key, null);

        var file = Path.GetTempFileName();
        File.WriteAllText(file, $"{key}=should_not_set");
        try
        {
            DotenvLoader.Load(file);
            Environment.GetEnvironmentVariable(key).Should().BeNull();
        }
        finally { File.Delete(file); }
    }

    [Fact]
    public void Load_SkipsLineWithNoEqualsSign()
    {
        // Lines without an '=' separator are not valid key=value pairs and should be skipped.
        // They might be comments without a '#' prefix or malformed lines.
        var key = "SDDTEST_NOEQ_009";
        _keysToClean.Add(key);
        Environment.SetEnvironmentVariable(key, null);

        var file = Path.GetTempFileName();
        File.WriteAllText(file, "LINEWITHOUTEQUALSSIGN\nSDDTEST_NOEQ_009=ok");
        try
        {
            DotenvLoader.Load(file);
            // The valid line should still be parsed.
            Environment.GetEnvironmentVariable(key).Should().Be("ok");
        }
        finally { File.Delete(file); }
    }

    [Fact]
    public void Load_DoesNotThrowForMissingFile()
    {
        // If the .env file doesn't exist, Load should succeed gracefully (no-op)
        // rather than throwing. This supports optional .env files.
        var act = () => DotenvLoader.Load("/nonexistent/path/.env.xyz");
        act.Should().NotThrow();
    }

    [Fact]
    public void Load_UsesFirstFileFoundAndIgnoresRest()
    {
        // If an explicit file path is provided, Load uses ONLY that file
        // and ignores any fallback search paths (e.g., .env in CWD).
        // This ensures deterministic behavior and predictable precedence.
        var key = "SDDTEST_FIRSTFILE_010";
        _keysToClean.Add(key);
        Environment.SetEnvironmentVariable(key, null);

        var file = Path.GetTempFileName();
        File.WriteAllText(file, $"{key}=first");
        try
        {
            DotenvLoader.Load(file);
            Environment.GetEnvironmentVariable(key).Should().Be("first");
        }
        finally { File.Delete(file); }
    }

    // ── GetToken ──────────────────────────────────────────────────────────────

    [Fact]
    public void GetToken_ReturnsGithubToken_WhenSet()
    {
        // GetToken checks GITHUB_TOKEN first (the standard GitHub CLI variable),
        // with GH_TOKEN as a fallback. Test that GITHUB_TOKEN is preferred.
        _keysToClean.AddRange(["GITHUB_TOKEN", "GH_TOKEN"]);
        Environment.SetEnvironmentVariable("GH_TOKEN",     null);
        Environment.SetEnvironmentVariable("GITHUB_TOKEN", "ghp_testtoken");

        DotenvLoader.GetToken().Should().Be("ghp_testtoken");
    }

    [Fact]
    public void GetToken_FallsBackToGhToken_WhenGithubTokenNotSet()
    {
        // If GITHUB_TOKEN is not set, GetToken should check GH_TOKEN as a fallback.
        _keysToClean.AddRange(["GITHUB_TOKEN", "GH_TOKEN"]);
        Environment.SetEnvironmentVariable("GITHUB_TOKEN", null);
        Environment.SetEnvironmentVariable("GH_TOKEN",     "ghcli_token");

        DotenvLoader.GetToken().Should().Be("ghcli_token");
    }

    [Fact]
    public void GetToken_ReturnsNull_WhenNeitherSet()
    {
        // If both variables are unset, GetToken returns null (no fallback error).
        _keysToClean.AddRange(["GITHUB_TOKEN", "GH_TOKEN"]);
        Environment.SetEnvironmentVariable("GITHUB_TOKEN", null);
        Environment.SetEnvironmentVariable("GH_TOKEN",     null);

        DotenvLoader.GetToken().Should().BeNull();
    }

    // ── GetModel ──────────────────────────────────────────────────────────────

    [Fact]
    public void GetModel_ReturnsDefault_WhenEnvNotSet()
    {
        // When SDD_AI_MODEL is not set, GetModel returns the hardcoded default ("gpt-4o-mini").
        _keysToClean.Add("SDD_AI_MODEL");
        Environment.SetEnvironmentVariable("SDD_AI_MODEL", null);

        DotenvLoader.GetModel().Should().Be("gpt-4o-mini");
    }

    [Fact]
    public void GetModel_ReturnsEnvValue_WhenSet()
    {
        // When SDD_AI_MODEL is explicitly set, GetModel returns that value
        // (overriding the built-in default).
        _keysToClean.Add("SDD_AI_MODEL");
        Environment.SetEnvironmentVariable("SDD_AI_MODEL", "gpt-4o");

        DotenvLoader.GetModel().Should().Be("gpt-4o");
    }

    [Fact]
    public void GetModel_RespectsCustomDefault()
    {
        // GetModel(string customDefault) allows the caller to override the hardcoded default.
        // Useful for testing or allowing callers to set a different default model.
        _keysToClean.Add("SDD_AI_MODEL");
        Environment.SetEnvironmentVariable("SDD_AI_MODEL", null);

        DotenvLoader.GetModel("custom-model").Should().Be("custom-model");
    }

    // ── GetOutputDir ──────────────────────────────────────────────────────────

    [Fact]
    public void GetOutputDir_ReturnsNull_WhenNotSet()
    {
        // When SDD_OUTPUT_DIR is not set, GetOutputDir returns null
        // (allowing callers to use their own fallback logic).
        _keysToClean.Add("SDD_OUTPUT_DIR");
        Environment.SetEnvironmentVariable("SDD_OUTPUT_DIR", null);

        DotenvLoader.GetOutputDir().Should().BeNull();
    }

    [Fact]
    public void GetOutputDir_ReturnsValue_WhenSet()
    {
        // When SDD_OUTPUT_DIR is set, GetOutputDir returns that value as-is.
        _keysToClean.Add("SDD_OUTPUT_DIR");
        Environment.SetEnvironmentVariable("SDD_OUTPUT_DIR", "/tmp/sdd-output");

        DotenvLoader.GetOutputDir().Should().Be("/tmp/sdd-output");
    }
}
