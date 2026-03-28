namespace SddChecklist.Core.Services;

public class ProjectScanner
{
    private static readonly HashSet<string> SourceExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".cs", ".ts", ".tsx", ".js", ".jsx", ".py", ".go", ".java", ".kt",
        ".rb", ".rs", ".php", ".swift", ".dart", ".vue", ".svelte",
        ".yaml", ".yml", ".json", ".toml", ".env.example",
        ".md", ".sql", ".dockerfile", ".sh", ".bash"
    };

    private static readonly HashSet<string> IgnoredDirectories = new(StringComparer.OrdinalIgnoreCase)
    {
        "node_modules", ".git", "bin", "obj", "dist", "build", ".next",
        "__pycache__", ".venv", "venv", "vendor", ".idea", ".vs",
        "coverage", ".nyc_output", "target", "out"
    };

    private const int MaxFileSizeBytes = 50_000;
    private const int MaxTotalContextChars = 120_000;

    public List<string> ScanFiles(string projectPath)
    {
        var files = new List<string>();

        if (!Directory.Exists(projectPath))
            throw new DirectoryNotFoundException($"Project path not found: {projectPath}");

        ScanDirectory(new DirectoryInfo(projectPath), files);
        return files.OrderBy(f => f).ToList();
    }

    private static void ScanDirectory(DirectoryInfo dir, List<string> files)
    {
        foreach (var subDir in dir.GetDirectories())
        {
            if (!IgnoredDirectories.Contains(subDir.Name))
                ScanDirectory(subDir, files);
        }

        foreach (var file in dir.GetFiles())
        {
            if (SourceExtensions.Contains(file.Extension) && file.Length <= MaxFileSizeBytes)
                files.Add(file.FullName);
        }
    }

    public string BuildCodeContext(string projectPath, List<string> files, int maxChars = MaxTotalContextChars)
    {
        var sb = new System.Text.StringBuilder();
        var totalChars = 0;

        foreach (var filePath in files)
        {
            if (totalChars >= maxChars) break;

            try
            {
                var relativePath = Path.GetRelativePath(projectPath, filePath);
                var content = File.ReadAllText(filePath);

                if (content.Length + relativePath.Length + 100 + totalChars > maxChars)
                {
                    // Truncate large files
                    var remaining = maxChars - totalChars - relativePath.Length - 100;
                    if (remaining < 200) break;
                    content = content[..remaining] + "\n... [truncated]";
                }

                sb.AppendLine($"=== File: {relativePath} ===");
                sb.AppendLine(content);
                sb.AppendLine();

                totalChars += content.Length + relativePath.Length + 50;
            }
            catch
            {
                // Skip unreadable files
            }
        }

        return sb.ToString();
    }

    public List<string> DetectTechnologies(List<string> files, string projectPath)
    {
        var techs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var file in files)
        {
            var name = Path.GetFileName(file).ToLowerInvariant();
            var ext = Path.GetExtension(file).ToLowerInvariant();

            switch (ext)
            {
                case ".cs": techs.Add("C# / .NET"); break;
                case ".ts" or ".tsx": techs.Add("TypeScript"); break;
                case ".js" or ".jsx": techs.Add("JavaScript"); break;
                case ".py": techs.Add("Python"); break;
                case ".go": techs.Add("Go"); break;
                case ".java": techs.Add("Java"); break;
                case ".kt": techs.Add("Kotlin"); break;
                case ".rs": techs.Add("Rust"); break;
                case ".rb": techs.Add("Ruby"); break;
                case ".vue": techs.Add("Vue.js"); break;
                case ".svelte": techs.Add("Svelte"); break;
            }

            if (name == "dockerfile") techs.Add("Docker");
            if (name is "docker-compose.yml" or "docker-compose.yaml") techs.Add("Docker Compose");
            if (name.Contains("kubernetes") || name.Contains("k8s")) techs.Add("Kubernetes");

            if (name == "package.json")
            {
                try
                {
                    var json = File.ReadAllText(file).ToLower();
                    if (json.Contains("\"react\"")) techs.Add("React");
                    if (json.Contains("\"next\"")) techs.Add("Next.js");
                    if (json.Contains("\"vue\"")) techs.Add("Vue.js");
                    if (json.Contains("\"express\"")) techs.Add("Express.js");
                    if (json.Contains("\"nestjs\"") || json.Contains("\"@nestjs\"")) techs.Add("NestJS");
                    if (json.Contains("\"jest\"")) techs.Add("Jest");
                    if (json.Contains("\"playwright\"")) techs.Add("Playwright");
                    if (json.Contains("\"cypress\"")) techs.Add("Cypress");
                }
                catch { }
            }

            if (name.EndsWith(".csproj"))
            {
                try
                {
                    var content = File.ReadAllText(file).ToLower();
                    if (content.Contains("aspnetcore")) techs.Add("ASP.NET Core");
                    if (content.Contains("entityframeworkcore")) techs.Add("Entity Framework Core");
                    if (content.Contains("xunit")) techs.Add("xUnit");
                    if (content.Contains("nunit")) techs.Add("NUnit");
                }
                catch { }
            }

            if (name == "requirements.txt" || name == "pyproject.toml")
            {
                try
                {
                    var content = File.ReadAllText(file).ToLower();
                    if (content.Contains("django")) techs.Add("Django");
                    if (content.Contains("fastapi")) techs.Add("FastAPI");
                    if (content.Contains("flask")) techs.Add("Flask");
                    if (content.Contains("pytest")) techs.Add("pytest");
                }
                catch { }
            }
        }

        return techs.OrderBy(t => t).ToList();
    }
}
