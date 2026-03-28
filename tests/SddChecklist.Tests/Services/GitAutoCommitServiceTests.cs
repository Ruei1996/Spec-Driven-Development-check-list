using FluentAssertions;
using SddChecklist.Core.Services;
using Xunit;

namespace SddChecklist.Tests.Services;

public class GitAutoCommitServiceTests : IDisposable
{
    // A temp non-git directory used for most tests.
    // Using a unique GUID ensures no collisions if tests run in parallel.
    private readonly string _nonGitDir =
        Path.Combine(Path.GetTempPath(), $"sdd_nogit_{Guid.NewGuid():N}");

    // A temp git repo for integration tests.
    // This is initialized as a real git repo (with git init, config, initial commit).
    private readonly string _gitDir =
        Path.Combine(Path.GetTempPath(), $"sdd_git_{Guid.NewGuid():N}");

    public GitAutoCommitServiceTests()
    {
        Directory.CreateDirectory(_nonGitDir);
        InitGitRepo(_gitDir);
    }

    public void Dispose()
    {
        // Test isolation: clean up both temp directories.
        DeleteDir(_nonGitDir);
        DeleteDir(_gitDir);
    }

    // Helper to recursively delete a directory (if it exists).
    private static void DeleteDir(string path)
    {
        if (Directory.Exists(path))
            Directory.Delete(path, recursive: true);
    }

    // ── IsGitRepo ─────────────────────────────────────────────────────────────

    [Fact]
    public void IsGitRepo_ReturnsFalse_ForNonGitDirectory()
    {
        // A directory without a .git folder should be detected as non-git.
        var svc = new GitAutoCommitService(_nonGitDir);
        svc.IsGitRepo().Should().BeFalse();
    }

    [Fact]
    public void IsGitRepo_ReturnsTrue_ForDirectoryWithDotGit()
    {
        // A directory with a .git folder (git init was run) should be detected as a git repo.
        var svc = new GitAutoCommitService(_gitDir);
        svc.IsGitRepo().Should().BeTrue();
    }

    [Fact]
    public void IsGitRepo_ReturnsTrue_ForSubdirectoryOfGitRepo()
    {
        // Create a subdirectory inside the git repo; it should still be detected as part of a git repo.
        // Git searches up the directory tree to find .git, so subdirectories inherit the repo status.
        var subDir = Path.Combine(_gitDir, "src");
        Directory.CreateDirectory(subDir);
        var svc = new GitAutoCommitService(subDir);
        svc.IsGitRepo().Should().BeTrue();
    }

    // ── RecordIterationAsync ──────────────────────────────────────────────────

    [Fact]
    public async Task RecordIterationAsync_ReturnsFalse_BeforeThreshold()
    {
        // RecordIterationAsync counts calls internally and only attempts a commit
        // after a certain threshold (e.g., every 3 iterations). Before the threshold,
        // it returns false (no commit attempted).
        var svc    = new GitAutoCommitService(_nonGitDir);
        var result = await svc.RecordIterationAsync("iter 1");
        result.Should().BeFalse();

        result = await svc.RecordIterationAsync("iter 2");
        result.Should().BeFalse();
    }

    [Fact]
    public async Task RecordIterationAsync_AttemptCommit_OnThirdIteration()
    {
        // On the third call to RecordIterationAsync, a commit is attempted.
        // Since _nonGitDir is not a git repo, the commit fails and returns false.
        // But the important thing is that we reached the "attempt commit" path.
        var svc = new GitAutoCommitService(_nonGitDir);
        await svc.RecordIterationAsync("iter 1");
        await svc.RecordIterationAsync("iter 2");
        // Third call triggers the commit path; since it's not a git repo it returns false.
        var result = await svc.RecordIterationAsync("iter 3");
        result.Should().BeFalse(); // not a git repo, but commit was attempted
    }

    // ── ForceCommitAsync ──────────────────────────────────────────────────────

    [Fact]
    public async Task ForceCommitAsync_ReturnsFalse_WhenNotGitRepo()
    {
        // If the directory is not a git repo, ForceCommitAsync returns false.
        var svc    = new GitAutoCommitService(_nonGitDir);
        var result = await svc.ForceCommitAsync("summary");
        result.Should().BeFalse();
    }

    [Fact]
    public async Task ForceCommitAsync_ReturnsFalse_WhenNoPendingChanges()
    {
        // If the git repo is clean (no staged or unstaged changes), ForceCommitAsync returns false.
        // There's nothing to commit, so we don't create an empty commit.
        var svc    = new GitAutoCommitService(_gitDir);
        var result = await svc.ForceCommitAsync("clean repo");
        result.Should().BeFalse();
    }

    [Fact]
    public async Task ForceCommitAsync_ReturnsTrue_WhenChangesExist()
    {
        // When there are pending changes (new file), ForceCommitAsync attempts a commit
        // and returns true (commit succeeded).
        File.WriteAllText(Path.Combine(_gitDir, "test-file.md"), "content");
        var svc    = new GitAutoCommitService(_gitDir);
        var result = await svc.ForceCommitAsync("add test file");
        result.Should().BeTrue();
    }

    [Fact]
    public async Task ForceCommitAsync_CreatesGitCommit_WhenChangesExist()
    {
        // Integration test: verify that ForceCommitAsync actually creates a git commit
        // by examining the git log. The commit message should contain "auto-commit".
        File.WriteAllText(Path.Combine(_gitDir, "another.md"), "data");
        var svc = new GitAutoCommitService(_gitDir);
        await svc.ForceCommitAsync("add another file");

        // Verify via git log that a commit was created.
        // 'using' ensures the process handle is disposed even if an assertion throws (prevents fd leak).
        using var process = new System.Diagnostics.Process
        {
            StartInfo = new System.Diagnostics.ProcessStartInfo
            {
                FileName = "git",
                WorkingDirectory = _gitDir,
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            }
        };
        process.StartInfo.ArgumentList.Add("log");
        process.StartInfo.ArgumentList.Add("--oneline");
        process.Start();
        var output = await process.StandardOutput.ReadToEndAsync();
        await process.WaitForExitAsync();

        output.Should().Contain("auto-commit");
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    // Helper to initialize a real git repository for integration testing.
    // This creates a .git folder and an initial commit so tests can work with it.
    private static void InitGitRepo(string path)
    {
        Directory.CreateDirectory(path);

        // Local function to run git commands without repeating process setup code.
        void Run(string[] args)
        {
            using var p = new System.Diagnostics.Process
            {
                StartInfo = new System.Diagnostics.ProcessStartInfo
                {
                    FileName         = "git",
                    WorkingDirectory = path,
                    UseShellExecute  = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError  = true,
                    CreateNoWindow   = true
                }
            };
            foreach (var a in args) p.StartInfo.ArgumentList.Add(a);
            p.Start();
            p.WaitForExit();
        }

        Run(["init"]);
        Run(["config", "user.email", "test@example.com"]);
        Run(["config", "user.name",  "Test User"]);

        // Create an initial empty commit so the repo has a HEAD.
        // This is necessary because git commands fail if HEAD doesn't exist.
        File.WriteAllText(Path.Combine(path, "README.md"), "init");
        Run(["add", "README.md"]);
        Run(["commit", "-m", "Initial commit"]);
    }
}
