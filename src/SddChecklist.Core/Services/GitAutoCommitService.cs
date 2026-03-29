// GitAutoCommitService — implements M5.1.3 auto-commit functionality.
//
// Architecture: Git wrapper with safe subprocess invocation
// Responsibilities:
//   - Detect if a directory is a git repository (checks .git, searches parents)
//   - Stage all pending changes with git add -A
//   - Commit with a formatted message
//   - Track iteration count for multi-round callers (RecordIterationAsync)
//   - Prevent command injection by using ArgumentList (not shell strings)
//
// M5.1.3 Compliance:
//   - Implements auto-commit every N iterations for multi-round workflows
//   - ForceCommitAsync for one-shot commands (sdd analyze) that run once
//   - Does not commit if coverage is partial (timed out); caller (AnalyzeCommand) checks IsPartialResult
//
// Security considerations:
//   - Uses ProcessStartInfo.ArgumentList (not shell strings) to eliminate injection
//   - Reads both stdout and stderr concurrently to prevent pipe deadlock
//   - Sanitizes commit message to remove control characters
//   - Best-effort failure: logs errors but doesn't crash the main flow
//   - Only commits internally-generated summaries (coverage stats), never raw user input or AI responses
//
// Git detection:
//   - Checks for .git directory in the given path
//   - Walks up to 20 parent directories to find a .git root
//   - Prevents infinite traversal on misconfigured paths
//
// Usage:
//   // One-shot command (analyze)
//   var git = new GitAutoCommitService(projectPath);
//   var committed = await git.ForceCommitAsync("SDD analysis: 75% coverage", ct);
//
//   // Multi-round command (interactive plan loop, hypothetical)
//   var git = new GitAutoCommitService(projectPath);
//   for (...) {
//       // ... iteration work ...
//       await git.RecordIterationAsync("Planning round 1 complete", ct);  // commit every 3 rounds
//   }

namespace SddChecklist.Core.Services;

/// <summary>
/// Implements M5.1.3: auto-commit when an AI agent completes a set number of
/// iterative implementation rounds. Also exposes ForceCommitAsync for one-shot flows.
/// </summary>
public class GitAutoCommitService
{
    private readonly string _repoPath;
    private int _iterationCount;

    // Commit every N iterations for multi-round callers (e.g. plan loop).
    private const int CommitEveryNIterations = 3;

    // Git conventional-commit subject line length limit.
    // Conventional commits recommend max 72 characters for the subject line.
    private const int GitSubjectLineMaxLength = 72;

    // Maximum directory depth to search upward for a .git parent directory.
    // Prevents traversing the entire filesystem root on misconfigured paths.
    private const int MaxGitParentSearchDepth = 20;

    /// <summary>
    /// Initializes a new GitAutoCommitService for the given repository path.
    ///
    /// Parameters:
    ///   - repoPath: absolute path to the project/repository
    /// </summary>
    public GitAutoCommitService(string repoPath)
    {
        _repoPath = repoPath;
    }

    /// <summary>
    /// Returns true if the repo path (or any ancestor) contains a .git directory.
    ///
    /// Checks:
    ///   1. Exact path: _repoPath/.git
    ///   2. Parent directories up to MaxGitParentSearchDepth levels
    ///
    /// Returns:
    ///   - true if .git is found
    ///   - false if no .git is found or path is inaccessible
    /// </summary>
    public bool IsGitRepo() =>
        Directory.Exists(Path.Combine(_repoPath, ".git")) || HasGitParent(_repoPath);

    /// <summary>
    /// Records one iteration. Triggers an auto-commit every <see cref="CommitEveryNIterations"/> calls.
    /// For one-shot CLI commands that run only once, prefer <see cref="ForceCommitAsync"/> instead.
    ///
    /// Parameters:
    ///   - iterationSummary: description of the completed iteration (e.g., "Planning round 1")
    ///   - ct: cancellation token for async operations
    ///
    /// Returns:
    ///   - true if a commit was made, false otherwise
    ///
    /// Behavior:
    ///   - Increments internal iteration counter
    ///   - Commits when counter reaches a multiple of CommitEveryNIterations
    ///   - Returns false on non-multiple iterations (no commit triggered)
    /// </summary>
    public async Task<bool> RecordIterationAsync(string iterationSummary, CancellationToken ct = default)
    {
        _iterationCount++;
        if (_iterationCount % CommitEveryNIterations == 0)
            return await AutoCommitAsync(iterationSummary, ct);
        return false;
    }

    /// <summary>
    /// Unconditionally stages and commits all pending changes.
    /// Use this from one-shot commands (e.g. sdd analyze) where RecordIterationAsync
    /// would never reach the modulo threshold within a single command invocation.
    ///
    /// Parameters:
    ///   - summary: commit message summary (internally-generated data only)
    ///   - ct: cancellation token for async operations
    ///
    /// Returns:
    ///   - true if commit succeeded, false otherwise (or if not a git repo)
    /// </summary>
    public Task<bool> ForceCommitAsync(string summary, CancellationToken ct = default) =>
        AutoCommitAsync(summary, ct);

    /// <summary>
    /// Internal implementation of the commit workflow.
    ///
    /// Parameters:
    ///   - summary: commit message summary
    ///   - ct: cancellation token for async operations
    ///
    /// Returns:
    ///   - true if commit succeeded, false otherwise
    ///
    /// Workflow:
    ///   1. Check if this is a git repository
    ///   2. Check for pending changes (git status --porcelain)
    ///   3. Stage all changes (git add -A)
    ///   4. Create and run the commit (git commit -m)
    ///   5. Return success/failure
    ///
    /// Error handling:
    ///   - Non-critical: catches exceptions, logs to debug, returns false
    ///   - Respects cancellation: propagates OperationCanceledException
    /// </summary>
    private async Task<bool> AutoCommitAsync(string summary, CancellationToken ct)
    {
        if (!IsGitRepo()) return false;

        try
        {
            // 1. Check for changes BEFORE staging — staging an empty tree is a no-op
            //    but running git-status after git-add always sees a clean tree.
            var statusResult = await RunGitCommandAsync(["status", "--porcelain"], ct);
            if (string.IsNullOrWhiteSpace(statusResult.Output)) return false;

            // 2. Stage everything now that we know there are changes.
            var stageResult = await RunGitCommandAsync(["add", "-A"], ct);
            if (stageResult.ExitCode != 0) return false;

            var message = BuildCommitMessage(summary);
            // Message passed as a separate ArgumentList entry — no shell escaping needed.
            var commitResult = await RunGitCommandAsync(["commit", "-m", message], ct);
            return commitResult.ExitCode == 0;
        }
        catch (OperationCanceledException)
        {
            // Propagate cancellation so the caller's CancellationToken is respected.
            throw;
        }
        catch (Exception ex)
        {
            // Auto-commit is best-effort; log but do not crash the main flow.
            System.Diagnostics.Debug.WriteLine(
                $"[GitAutoCommitService] Commit failed: {ex.GetType().Name} — {ex.Message}");
            return false;
        }
    }

    /// <summary>
    /// Builds a git commit message with structured format.
    ///
    /// Parameters:
    ///   - summary: one-line summary of the analysis/iteration
    ///
    /// Returns:
    ///   - Multi-line commit message in conventional-commit format
    ///
    /// Security:
    ///   - Sanitizes summary: strips control characters and caps to 72 chars
    ///   - SECURITY: iterationSummary must only contain internally-generated data
    ///   - Never include raw AI responses or user input in commit messages
    /// </summary>
    private string BuildCommitMessage(string summary)
    {
        // Sanitize summary: strip control chars and cap to git subject line length.
        // SECURITY: summary must only contain internally-generated data
        // (e.g. numeric coverage stats), never raw AI responses or user input.
        var cleanSummary = string.Concat(summary
            .Take(GitSubjectLineMaxLength)
            .Where(c => !char.IsControl(c)))
            .Trim();

        return $"chore: auto-commit after {CommitEveryNIterations} AI iteration rounds\n\n" +
               $"Summary: {cleanSummary}\n\n" +
               $"Iteration: {_iterationCount}\n" +
               $"Generated by SDD Checklist Tool (M5.1.3 compliance)\n\n" +
               $"Co-Authored-By: Claude Sonnet 4.6 <noreply@anthropic.com>";
    }

    /// <summary>
    /// Runs a git sub-command using ArgumentList (not a shell string) to prevent
    /// command injection. Both stdout AND stderr are consumed concurrently to prevent
    /// pipe-buffer deadlock when git writes large error output.
    ///
    /// Parameters:
    ///   - args: git subcommand and arguments (e.g., ["status", "--porcelain"])
    ///   - ct: cancellation token for async operations
    ///
    /// Returns:
    ///   - (exitCode, stdout): exit code and trimmed stdout output
    ///
    /// Security:
    ///   - Uses ArgumentList (not Arguments string) — completely bypasses shell parsing
    ///   - Eliminates any risk of command injection from message content
    /// </summary>
    private async Task<(int ExitCode, string Output)> RunGitCommandAsync(
        string[] args, CancellationToken ct)
    {
        using var process = new System.Diagnostics.Process();
        process.StartInfo = new System.Diagnostics.ProcessStartInfo
        {
            FileName = "git",
            WorkingDirectory = _repoPath,
            RedirectStandardOutput = true,
            RedirectStandardError = true,   // must read to avoid deadlock
            UseShellExecute = false,
            CreateNoWindow = true
        };

        // Use ArgumentList (not Arguments string) — completely bypasses shell parsing,
        // eliminating any risk of command injection from message content.
        foreach (var arg in args)
            process.StartInfo.ArgumentList.Add(arg);

        if (!process.Start())
            return (-1, string.Empty);

        // Read both streams concurrently; awaiting only stdout would deadlock
        // when git writes more than ~4 KB to stderr (e.g. hook output, error text).
        var stdoutTask = process.StandardOutput.ReadToEndAsync(ct);
        var stderrTask = process.StandardError.ReadToEndAsync(ct);

        await Task.WhenAll(stdoutTask, stderrTask);
        await process.WaitForExitAsync(ct);

        return (process.ExitCode, stdoutTask.Result.Trim());
    }

    /// <summary>
    /// Walks up the directory tree from <paramref name="path"/> to find a .git directory.
    ///
    /// Parameters:
    ///   - path: starting directory
    ///
    /// Returns:
    ///   - true if a .git parent is found within MaxGitParentSearchDepth levels
    ///   - false if root is reached or depth limit is exceeded
    /// </summary>
    private static bool HasGitParent(string path)
    {
        var current = new DirectoryInfo(path);
        var depth = 0;
        while (current != null && depth < MaxGitParentSearchDepth)
        {
            if (Directory.Exists(Path.Combine(current.FullName, ".git")))
                return true;
            current = current.Parent;
            depth++;
        }
        return false;
    }
}
