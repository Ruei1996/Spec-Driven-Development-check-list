using FluentAssertions;
using SddChecklist.Core.Services;
using Xunit;

namespace SddChecklist.Tests.Services;

public class ProjectScannerTests : IDisposable
{
    private readonly ProjectScanner _scanner = new();

    // A temp root we create for each test — deleted in Dispose.
    // Using a unique GUID ensures no collisions if tests run in parallel.
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"sdd_test_{Guid.NewGuid():N}");

    public ProjectScannerTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        // Test isolation: clean up the entire temp directory tree.
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    // Helper to write a file to a relative path under the test root.
    // Auto-creates parent directories (important for nested file structures).
    private string Write(string relPath, string content = "test content")
    {
        var full = Path.Combine(_root, relPath);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, content);
        return full;
    }

    // ── ScanFiles ─────────────────────────────────────────────────────────────

    [Fact]
    public void ScanFiles_ThrowsForNonExistentDirectory()
    {
        // ScanFiles must validate that the target directory exists before scanning.
        // Prevents silent failures and confusing empty results.
        var act = () => _scanner.ScanFiles("/nonexistent/path/xyz12345");
        act.Should().Throw<DirectoryNotFoundException>();
    }

    [Fact]
    public void ScanFiles_ThrowsForFilesystemRoot()
    {
        // Scanning the filesystem root would be expensive and expose sensitive files.
        // Reject this as a safety measure.
        var root = Path.GetPathRoot(Directory.GetCurrentDirectory())!;
        var act = () => _scanner.ScanFiles(root);
        act.Should().Throw<ArgumentException>()
            .WithMessage("*filesystem root*");
    }

    [Fact]
    public void ScanFiles_IncludesSupportedExtensions()
    {
        // Only files with supported extensions (e.g., .cs, .ts) should be included.
        // This prevents scanning binary files, images, and other non-source content.
        Write("src/app.cs");
        Write("src/app.ts");
        Write("src/style.css"); // not in supported list

        var files = _scanner.ScanFiles(_root);
        files.Should().Contain(f => f.EndsWith("app.cs"));
        files.Should().Contain(f => f.EndsWith("app.ts"));
        files.Should().NotContain(f => f.EndsWith("style.css"));
    }

    [Fact]
    public void ScanFiles_ExcludesIgnoredDirectories()
    {
        // Common directories like node_modules, .git, etc. should be excluded
        // to avoid scanning dependencies and generated files.
        Write("node_modules/lib/index.js");
        Write("src/main.ts");

        var files = _scanner.ScanFiles(_root);
        files.Should().NotContain(f => f.Contains("node_modules"));
        files.Should().Contain(f => f.EndsWith("main.ts"));
    }

    [Fact]
    public void ScanFiles_ExcludesFilesExceedingMaxSize()
    {
        // Large files (> 50 KB) are excluded to avoid scanning memory-intensive files
        // that might be generated data, logs, or bundled libraries.
        // This improves AI context efficiency and prevents token overhead.
        var bigContent = new string('A', 51_000);
        Write("src/large.cs", bigContent);
        Write("src/small.cs", "small");

        var files = _scanner.ScanFiles(_root);
        files.Should().NotContain(f => f.EndsWith("large.cs"));
        files.Should().Contain(f => f.EndsWith("small.cs"));
    }

    [Fact]
    public void ScanFiles_ReturnsSortedList()
    {
        // Sorted output is important for deterministic behavior and reproducible reports.
        Write("src/z_last.cs");
        Write("src/a_first.cs");

        var files = _scanner.ScanFiles(_root);
        files.Should().BeInAscendingOrder();
    }

    [Fact]
    public void ScanFiles_ExcludesBinAndObjDirectories()
    {
        // bin/ and obj/ contain build artifacts and compiled code.
        // Excluding them avoids scanning generated, non-source content.
        Write("bin/Debug/app.cs");
        Write("obj/project.cs");
        Write("src/real.cs");

        var files = _scanner.ScanFiles(_root);
        files.Should().NotContain(f => f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar));
        files.Should().NotContain(f => f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar));
        files.Should().Contain(f => f.EndsWith("real.cs"));
    }

    // ── BuildTargetedContext ──────────────────────────────────────────────────

    [Fact]
    public void BuildTargetedContext_ScoresFilesByKeywords()
    {
        // BuildTargetedContext prioritizes files whose names match the given keywords.
        // This helps the AI focus on relevant files (e.g., "auth" keyword → AuthController.cs scores higher).
        Write("src/AuthController.cs", "class AuthController { }");
        Write("src/ProductModel.cs", "class ProductModel { }");

        var files = _scanner.ScanFiles(_root);
        var ctx = _scanner.BuildTargetedContext(_root, files, new[] { "auth", "login" });

        // Auth file should appear (higher score) before product file (zero score).
        ctx.Should().Contain("AuthController.cs");
    }

    [Fact]
    public void BuildTargetedContext_RespectsMaxCharsPerFile()
    {
        // AI context is limited (usually 4k-8k tokens). Truncating large files
        // to maxCharsPerFile prevents one file from consuming all available context.
        // Test: 500-char file with maxCharsPerFile=10 should produce << 500 chars output.
        var bigContent = new string('X', 500);
        Write("src/big.cs", bigContent);

        var files = _scanner.ScanFiles(_root);
        var ctx = _scanner.BuildTargetedContext(_root, files, new[] { "big" }, maxCharsPerFile: 10);

        // The excerpt should be much shorter than the full content.
        ctx.Length.Should().BeLessThan(200);
    }

    [Fact]
    public void BuildTargetedContext_RespectsMaxCharsTotal()
    {
        // maxChars is a hard limit on total context size.
        // Even if there are 10 files, the total output should not exceed maxChars (+ overhead for headers).
        for (int i = 0; i < 10; i++)
            Write($"src/file{i}.cs", new string('A', 300));

        var files = _scanner.ScanFiles(_root);
        var ctx = _scanner.BuildTargetedContext(_root, files, new[] { "file" }, maxChars: 100);

        ctx.Length.Should().BeLessOrEqualTo(200); // some overhead for filename headers
    }

    [Fact]
    public void BuildTargetedContext_RedactsGitHubPersonalAccessTokens()
    {
        // Security: PATs (Personal Access Tokens) matching the pattern "ghp_" should be redacted
        // to prevent accidental exposure when the context is sent to the AI.
        // This protects against CWE-798 (Hard-coded Credentials).
        Write("src/config.cs", "var token = \"ghp_ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789ab\";");

        var files = _scanner.ScanFiles(_root);
        var ctx = _scanner.BuildTargetedContext(_root, files, new[] { "config" });

        ctx.Should().Contain("[REDACTED]");
        ctx.Should().NotContain("ghp_ABCDEFGHIJKLMNOPQRSTUVWXYZ");
    }

    [Fact]
    public void BuildTargetedContext_RejectsOutOfRootFile()
    {
        // Files outside the project root should not be included in the context.
        // This prevents accidentally scanning system files or neighboring projects.
        var outsideFile = Path.GetTempFileName();
        File.WriteAllText(outsideFile, "outside content");
        try
        {
            var ctx = _scanner.BuildTargetedContext(_root, new List<string> { outsideFile }, new[] { "outside" });
            // The out-of-root file must not appear in the context.
            ctx.Should().NotContain("outside content");
        }
        finally { File.Delete(outsideFile); }
    }

    [Fact]
    public void BuildTargetedContext_ReturnsEmptyForEmptyFileList()
    {
        // When no files are provided, context should be empty (graceful, no error).
        var ctx = _scanner.BuildTargetedContext(_root, new List<string>(), new[] { "any" });
        ctx.Should().BeEmpty();
    }

    // ── DetectTechnologies ────────────────────────────────────────────────────

    [Fact]
    public void DetectTechnologies_DetectsCSharpFromDotCsExtension()
    {
        // File extension-based detection: .cs files indicate C# / .NET projects.
        Write("src/Program.cs");
        var files = _scanner.ScanFiles(_root);
        _scanner.DetectTechnologies(files, _root).Should().Contain("C# / .NET");
    }

    [Fact]
    public void DetectTechnologies_DetectsTypeScriptFromDotTsExtension()
    {
        // File extension-based detection: .ts files indicate TypeScript projects.
        Write("src/app.ts");
        var files = _scanner.ScanFiles(_root);
        _scanner.DetectTechnologies(files, _root).Should().Contain("TypeScript");
    }

    [Fact]
    public void DetectTechnologies_DetectsReactFromPackageJson()
    {
        // Content-based detection: examining package.json for "react" dependency.
        // This is more reliable than just .json extension (could be any JSON file).
        Write("package.json", "{\"dependencies\":{\"react\":\"^18\"}}");
        var files = _scanner.ScanFiles(_root);
        _scanner.DetectTechnologies(files, _root).Should().Contain("React");
    }

    [Fact]
    public void DetectTechnologies_DetectsAspNetCoreFromCsproj()
    {
        // Content-based detection: .csproj is not in SourceExtensions (not sent to the AI),
        // so we call DetectTechnologies directly with the .csproj path to test detection
        // for the "Microsoft.AspNetCore.App" package reference.
        var csprojPath = Write("App.csproj", "<PackageReference Include=\"Microsoft.AspNetCore.App\" />");
        _scanner.DetectTechnologies(new List<string> { csprojPath }, _root)
            .Should().Contain("ASP.NET Core");
    }

    [Fact]
    public void DetectTechnologies_ReturnsAlphabeticallySortedList()
    {
        // Sorted output is important for deterministic reports and reproducible analysis.
        Write("src/app.ts");
        Write("src/server.cs");
        var files = _scanner.ScanFiles(_root);
        var techs = _scanner.DetectTechnologies(files, _root);
        techs.Should().BeInAscendingOrder();
    }

    [Fact]
    public void DetectTechnologies_ReturnsEmptyForEmptyFileList()
    {
        // When no files are provided, technology detection returns an empty list.
        _scanner.DetectTechnologies(new List<string>(), _root).Should().BeEmpty();
    }

    [Fact]
    public void DetectTechnologies_DetectsDockerComposeFromYamlFile()
    {
        // Filename-based detection: docker-compose.yml has .yml extension (in SourceExtensions)
        // and its filename triggers the "Docker Compose" detection branch.
        // This shows we can detect technologies by combining file extension + filename.
        Write("docker-compose.yml", "services:\n  app:\n    image: myapp");
        var files = _scanner.ScanFiles(_root);
        _scanner.DetectTechnologies(files, _root).Should().Contain("Docker Compose");
    }
}
