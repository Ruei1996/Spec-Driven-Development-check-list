namespace SddChecklist.Core.Services;

public class ProjectScanner
{
    private static readonly HashSet<string> SourceExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".cs", ".ts", ".tsx", ".js", ".jsx", ".py", ".go", ".java", ".kt",
        ".rb", ".rs", ".php", ".swift", ".dart", ".vue", ".svelte",
        ".yaml", ".yml", ".json", ".toml",
        // NOTE: .env.example intentionally excluded — env/config files may contain
        // real or placeholder credentials that must not be sent to the AI endpoint.
        ".md", ".sql", ".dockerfile", ".sh", ".bash"
    };

    // Credential patterns to redact before transmitting file content to the AI endpoint.
    // Matches common secret prefixes; value is replaced with [REDACTED].
    private static readonly System.Text.RegularExpressions.Regex CredentialPattern =
        new(@"(?i)(ghp_[A-Za-z0-9]{36}|sk-[A-Za-z0-9]{32,}|AKIA[A-Z0-9]{16}|" +
            @"-----BEGIN [A-Z ]+PRIVATE KEY-----|" +
            @"(?:password|secret|token|api[_-]?key)\s*[:=]\s*\S+)",
            System.Text.RegularExpressions.RegexOptions.Compiled);

    private static readonly HashSet<string> IgnoredDirectories = new(StringComparer.OrdinalIgnoreCase)
    {
        "node_modules", ".git", "bin", "obj", "dist", "build", ".next",
        "__pycache__", ".venv", "venv", "vendor", ".idea", ".vs",
        "coverage", ".nyc_output", "target", "out"
    };

    private const int MaxFileSizeBytes = 50_000;
    private const int MaxTotalContextChars = 120_000;

    // Characters read from each file's header for keyword scoring.
    // The first 600 chars reliably contain imports, class names, and annotations.
    private const int ScoringHeaderSampleBytes = 600;

    // Score weights for file relevance: path matches are stronger signals than content.
    private const int PathMatchScore = 3;
    private const int ContentMatchScore = 1;

    // Maximum bytes read from package.json / *.csproj for tech detection.
    // Dependency declarations appear near the top, so 8 KB is always sufficient.
    private const int TechDetectionMaxBytes = 8_192;

    /// <summary>
    /// Builds a compact, keyword-targeted code context string.
    /// Files are scored by how many module keywords appear in their path and
    /// opening bytes; only the highest-scoring excerpts are included, capped at
    /// <paramref name="maxChars"/> total characters.
    /// Keeps each AI request well under the 8,000-token GitHub Models limit.
    ///
    /// SECURITY: All file content is scrubbed for credential patterns before
    /// being included in the payload sent to the external AI endpoint.
    /// </summary>
    public string BuildTargetedContext(
        string projectPath,
        List<string> files,
        string[] keywords,
        int maxChars = 2_500,
        int maxCharsPerFile = 350)
    {
        // Canonical root with trailing separator — prevents symlinks or caller-supplied paths
        // from reading files outside the project tree (CWE-22 directory traversal).
        var canonicalRoot = Path.GetFullPath(projectPath).TrimEnd(Path.DirectorySeparatorChar)
                            + Path.DirectorySeparatorChar;

        // Tuple includes relativePath to avoid recomputing it in the output loop.
        var scored = new List<(string filePath, string relativePath, int score, string content)>();

        foreach (var filePath in files)
        {
            try
            {
                // SECURITY HIGH-02: Reject any file whose resolved path escapes the project root.
                // This prevents symlinks inside the project from reading files outside the tree.
                var canonicalFile = Path.GetFullPath(filePath);
                if (!canonicalFile.StartsWith(canonicalRoot, StringComparison.OrdinalIgnoreCase))
                {
                    System.Diagnostics.Debug.WriteLine(
                        $"[ProjectScanner] Skipping out-of-root path: {filePath}");
                    continue;
                }

                var relativePath = Path.GetRelativePath(projectPath, filePath);
                var lowerPath = relativePath.ToLowerInvariant();
                var raw = File.ReadAllText(filePath);

                // SECURITY HIGH-03: Redact credential patterns before the content is used
                // in any AI payload. Applies to both scoring sample and excerpt.
                var scrubbed = CredentialPattern.Replace(raw, "[REDACTED]");

                var lowerSample = scrubbed[..Math.Min(scrubbed.Length, ScoringHeaderSampleBytes)]
                    .ToLowerInvariant();

                var score = keywords.Sum(kw =>
                    (lowerPath.Contains(kw) ? PathMatchScore : 0) +
                    (lowerSample.Contains(kw) ? ContentMatchScore : 0));

                scored.Add((filePath, relativePath, score, scrubbed));
            }
            catch (OperationCanceledException)
            {
                throw; // respect CancellationToken
            }
            catch (IOException ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"[ProjectScanner.BuildTargetedContext] Skipping '{filePath}': {ex.Message}");
            }
            catch (UnauthorizedAccessException ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"[ProjectScanner.BuildTargetedContext] Access denied '{filePath}': {ex.Message}");
            }
        }

        // High-score files first; append up to 2 zero-score files for baseline context.
        var selected = scored
            .Where(f => f.score > 0)
            .OrderByDescending(f => f.score)
            .Concat(scored.Where(f => f.score == 0).Take(2))
            .ToList();

        var sb = new System.Text.StringBuilder();
        var totalChars = 0;

        foreach (var (_, relativePath, _, content) in selected)
        {
            if (totalChars >= maxChars) break;

            // relativePath already computed during scoring — no second Path.GetRelativePath call.
            var excerpt = content[..Math.Min(content.Length, maxCharsPerFile)];
            var entry = $"=== {relativePath} ===\n{excerpt}\n\n";

            if (totalChars + entry.Length > maxChars) break;

            sb.Append(entry);
            totalChars += entry.Length;
        }

        return sb.ToString();
    }

    /// <summary>
    /// Recursively scans <paramref name="projectPath"/> and returns all source files,
    /// skipping ignored directories and files exceeding <see cref="MaxFileSizeBytes"/>.
    /// Rejects filesystem-root paths and symlinks that escape the project boundary.
    /// </summary>
    public List<string> ScanFiles(string projectPath)
    {
        if (!Directory.Exists(projectPath))
            throw new DirectoryNotFoundException($"Project path not found: {projectPath}");

        // SECURITY LOW-03: Reject root filesystem paths to prevent full-disk traversal.
        var canonical = Path.GetFullPath(projectPath);
        if (canonical == Path.GetPathRoot(canonical))
            throw new ArgumentException(
                "Refusing to scan the filesystem root. Please specify a project subdirectory.");

        var canonicalRoot = canonical.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;

        var files = new List<string>();
        ScanDirectory(new DirectoryInfo(projectPath), files, canonicalRoot);
        return files.OrderBy(f => f).ToList();
    }

    private static void ScanDirectory(DirectoryInfo dir, List<string> files, string canonicalRoot)
    {
        foreach (var subDir in dir.GetDirectories())
        {
            // Skip ignored directory names.
            if (IgnoredDirectories.Contains(subDir.Name)) continue;

            // SECURITY HIGH-02: Skip symlinked directories that escape the project root.
            if ((subDir.Attributes & FileAttributes.ReparsePoint) != 0) continue;

            ScanDirectory(subDir, files, canonicalRoot);
        }

        foreach (var file in dir.GetFiles())
        {
            // Skip symlinked files (they could point outside the project tree).
            if ((file.Attributes & FileAttributes.ReparsePoint) != 0) continue;

            if (SourceExtensions.Contains(file.Extension) && file.Length <= MaxFileSizeBytes)
                files.Add(file.FullName);
        }
    }

    /// <summary>
    /// Builds a full code context string from all scanned files, up to
    /// <paramref name="maxChars"/> characters (large files are truncated).
    /// Used for non-targeted analysis passes.
    /// </summary>
    public string BuildCodeContext(string projectPath, List<string> files, int maxChars = MaxTotalContextChars)
    {
        // Canonical root guard — same pattern as BuildTargetedContext — prevents a symlink or
        // caller-supplied path from reading files outside the project tree (CWE-22).
        var canonicalRoot = Path.GetFullPath(projectPath).TrimEnd(Path.DirectorySeparatorChar)
                            + Path.DirectorySeparatorChar;

        var sb = new System.Text.StringBuilder();
        var totalChars = 0;

        foreach (var filePath in files)
        {
            if (totalChars >= maxChars) break;

            try
            {
                // Reject paths that escape the project root after resolution.
                var canonicalFile = Path.GetFullPath(filePath);
                if (!canonicalFile.StartsWith(canonicalRoot, StringComparison.OrdinalIgnoreCase))
                {
                    System.Diagnostics.Debug.WriteLine(
                        $"[ProjectScanner.BuildCodeContext] Skipping out-of-root path: {filePath}");
                    continue;
                }

                var relativePath = Path.GetRelativePath(projectPath, filePath);
                var raw = File.ReadAllText(filePath);

                // Redact credential patterns before content is used in any AI payload (CWE-312).
                var content = CredentialPattern.Replace(raw, "[REDACTED]");

                if (content.Length + relativePath.Length + 100 + totalChars > maxChars)
                {
                    var remaining = maxChars - totalChars - relativePath.Length - 100;
                    if (remaining < 200) break;
                    content = content[..remaining] + "\n... [truncated]";
                }

                sb.AppendLine($"=== File: {relativePath} ===");
                sb.AppendLine(content);
                sb.AppendLine();

                totalChars += content.Length + relativePath.Length + 50;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (IOException ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"[ProjectScanner.BuildCodeContext] Skipping '{filePath}': {ex.Message}");
            }
        }

        return sb.ToString();
    }

    /// <summary>
    /// Detects the technologies used in the project by examining file extensions
    /// and the first <see cref="TechDetectionMaxBytes"/> bytes of key config files
    /// (package.json, *.csproj, requirements.txt, pyproject.toml).
    /// </summary>
    public List<string> DetectTechnologies(List<string> files, string projectPath)
    {
        var techs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var file in files)
        {
            var name = Path.GetFileName(file).ToLowerInvariant();
            var ext = Path.GetExtension(file).ToLowerInvariant();

            switch (ext)
            {
                case ".cs":              techs.Add("C# / .NET");    break;
                case ".ts" or ".tsx":    techs.Add("TypeScript");   break;
                case ".js" or ".jsx":    techs.Add("JavaScript");   break;
                case ".py":              techs.Add("Python");        break;
                case ".go":              techs.Add("Go");            break;
                case ".java":            techs.Add("Java");          break;
                case ".kt":              techs.Add("Kotlin");        break;
                case ".rs":              techs.Add("Rust");          break;
                case ".rb":              techs.Add("Ruby");          break;
                case ".vue":             techs.Add("Vue.js");        break;
                case ".svelte":          techs.Add("Svelte");        break;
            }

            if (name == "dockerfile")                                   techs.Add("Docker");
            if (name is "docker-compose.yml" or "docker-compose.yaml") techs.Add("Docker Compose");
            if (name.Contains("kubernetes") || name.Contains("k8s"))   techs.Add("Kubernetes");

            if (name == "package.json")
            {
                var content = ReadFirstChunk(file);
                if (content == null) continue;
                if (content.Contains("\"react\""))                        techs.Add("React");
                if (content.Contains("\"next\""))                         techs.Add("Next.js");
                if (content.Contains("\"vue\""))                          techs.Add("Vue.js");
                if (content.Contains("\"express\""))                      techs.Add("Express.js");
                if (content.Contains("\"nestjs\"") || content.Contains("\"@nestjs\"")) techs.Add("NestJS");
                if (content.Contains("\"jest\""))                         techs.Add("Jest");
                if (content.Contains("\"playwright\""))                   techs.Add("Playwright");
                if (content.Contains("\"cypress\""))                      techs.Add("Cypress");
            }

            if (name.EndsWith(".csproj"))
            {
                var content = ReadFirstChunk(file);
                if (content == null) continue;
                if (content.Contains("aspnetcore"))          techs.Add("ASP.NET Core");
                if (content.Contains("entityframeworkcore")) techs.Add("Entity Framework Core");
                if (content.Contains("xunit"))               techs.Add("xUnit");
                if (content.Contains("nunit"))               techs.Add("NUnit");
            }

            if (name is "requirements.txt" or "pyproject.toml")
            {
                var content = ReadFirstChunk(file);
                if (content == null) continue;
                if (content.Contains("django"))  techs.Add("Django");
                if (content.Contains("fastapi")) techs.Add("FastAPI");
                if (content.Contains("flask"))   techs.Add("Flask");
                if (content.Contains("pytest"))  techs.Add("pytest");
            }
        }

        return techs.OrderBy(t => t).ToList();
    }

    /// <summary>
    /// Reads at most <see cref="TechDetectionMaxBytes"/> bytes from a file and returns
    /// a lowercased string, or null if the file cannot be read.
    /// Avoids loading multi-MB config files into memory when only the header is needed.
    /// </summary>
    private static string? ReadFirstChunk(string filePath)
    {
        try
        {
            using var stream = File.OpenRead(filePath);
            using var reader = new StreamReader(stream);
            var buffer = new char[TechDetectionMaxBytes];
            var charsRead = reader.ReadBlock(buffer, 0, TechDetectionMaxBytes);
            return new string(buffer, 0, charsRead).ToLowerInvariant();
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }
}
