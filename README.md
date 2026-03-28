# SDD Checklist Tool

A **Spec-Driven Development** assistant powered by GitHub Copilot AI.
Covers all 18 SDD modules and 201 requirements across CRUD, Auth, UI/UX, Security, Testing, CI/CD, and more.

---

## Two Modes

### Part 1 — `plan`: Interactive SDD Planning
Before you start coding, use this mode to design your project's SDD requirements with AI guidance.

```
sdd plan
```

**Flow:**
1. Enter your project name and description
2. Select which SDD modules apply to your project
3. Chat with GitHub Copilot AI to refine requirements
4. AI generates a **customized SDD checklist** with only the items relevant to your project
5. Review the checklist, then use it as your development contract

---

### Part 2 — `analyze`: Automated Project Analysis
After (or during) development, scan your codebase to see how well it covers the SDD checklist.

```
sdd analyze /path/to/your/project
```

**Output:**
- `SDD-Checklist-<project>-<date>.md` — Checklist with auto-checked items
- `SDD-Report-<project>-<date>.md` — Detailed analysis report including:
  - Overall SDD coverage percentage
  - Per-module coverage breakdown
  - **Pros** (good practices found)
  - **Cons** (weaknesses detected)
  - **Improvement suggestions**
  - List of implemented vs. missing requirements

---

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- A **GitHub Personal Access Token** with access to [GitHub Models](https://github.com/marketplace/models)

---

## Installation

```bash
# Clone the repository
git clone https://github.com/your-username/Spec-Driven-Development-check-list.git
cd Spec-Driven-Development-check-list

# Build the CLI tool
dotnet build

# (Optional) Install as a global tool
dotnet pack src/SddChecklist.Cli/SddChecklist.Cli.csproj -o ./nupkg
dotnet tool install --global --add-source ./nupkg SddChecklist.Cli
```

---

## Configuration

**Option 1: Environment variable (recommended)**

```bash
export GITHUB_TOKEN=ghp_your_token_here
```

**Option 2: .env file**

```bash
cp .env.example .env
# Edit .env and set GITHUB_TOKEN
```

**Option 3: Pass via flag**

```bash
sdd plan --token ghp_your_token_here
sdd analyze ./my-project --token ghp_your_token_here
```

---

## Usage Examples

```bash
# Interactive planning session, save output to ./docs
sdd plan --output ./docs

# Analyze a project in the current directory
sdd analyze .

# Analyze a specific project with custom output directory
sdd analyze /Users/me/my-project --output ./reports

# Use a specific AI model (gpt-4o for better analysis)
# Set SDD_AI_MODEL=gpt-4o in .env
```

---

## SDD Modules Covered

| # | Module | Requirements |
|---|--------|--------------|
| M1 | CRUD 功能設計 | 17 |
| M2 | 身份驗證與授權 | 24 |
| M3 | UI/UX 最佳實踐 | 18 |
| M4 | 資料視覺化 | 9 |
| M5 | CI/CD | 17 |
| M6 | 測試策略 | 14 |
| M7 | 程式碼品質與文件 | 9 |
| M8 | 安全性 (OWASP) | 17 |
| M9 | 效能 / 高併發 | 16 |
| M10 | 資料庫與雲端 | 10 |
| M11 | 金流整合 | 7 |
| M12 | 可觀測性 / 監控 | 11 |
| M13 | 環境變數管理 | 6 |
| M14 | 套件版本管理 | 5 |
| M15 | 防呆 / 容錯 | 6 |
| M16 | 進度視覺化 | 4 |
| M17 | 程式碼效能 | 5 |
| M18 | 專案架構規劃 | 6 |
| **Total** | | **201** |

---

## Third-Party Packages

| Package | Version | Purpose | License |
|---------|---------|---------|---------|
| Azure.AI.Inference | 1.0.0-beta.5 | GitHub Copilot / GitHub Models API client | MIT |
| Azure.Core | 1.52.0 | Azure credential types for AI Inference | MIT |
| Spectre.Console | 0.54.0 | Rich terminal UI (tables, progress bars, panels) | MIT |
| System.CommandLine | 3.0.0-preview | CLI argument parsing | MIT |

**Install / Update commands:**

```bash
# Restore all packages
dotnet restore

# Check for vulnerabilities
dotnet list package --vulnerable

# Update packages
dotnet add package <PackageName> --version <version>
```

---

## Development

```bash
# Run in development
dotnet run --project src/SddChecklist.Cli -- plan
dotnet run --project src/SddChecklist.Cli -- analyze /path/to/project

# Build solution
dotnet build

# Run all tests (when tests are added)
dotnet test
```

---

## Architecture

```
Spec-Driven-Development-check-list/
├── src/
│   ├── SddChecklist.Core/          # Business logic (no UI dependencies)
│   │   ├── Models/                 # Data models (SddDocument, Report, etc.)
│   │   ├── Services/               # Core services
│   │   │   ├── GitHubCopilotService.cs   # GitHub Models AI integration
│   │   │   ├── ProjectAnalyzerService.cs # Part 2: code analysis orchestration
│   │   │   ├── ProjectScanner.cs         # File scanning and tech detection
│   │   │   ├── ReportGenerator.cs        # Markdown report generation
│   │   │   └── SddMarkdownParser.cs      # SDD checklist parser
│   │   └── Resources/
│   │       └── SddChecklist.md     # Embedded full SDD checklist (201 items)
│   └── SddChecklist.Cli/           # CLI entry point
│       ├── Commands/
│       │   ├── PlanCommand.cs      # Part 1: interactive planning
│       │   └── AnalyzeCommand.cs   # Part 2: project analysis
│       └── Program.cs              # CLI wiring (System.CommandLine)
├── .env.example                    # Environment variable reference
├── .gitignore
├── README.md
└── SddChecklist.sln
```

---

## How GitHub Copilot AI Is Used

This tool uses the **GitHub Models** inference API, which gives access to models like `gpt-4o` and `gpt-4o-mini` through your GitHub account.

- **Endpoint:** `https://models.inference.ai.azure.com`
- **Auth:** GitHub Personal Access Token
- **SDK:** `Azure.AI.Inference` (official GitHub recommendation for C#)

No OpenAI API key needed — just a GitHub token with access to GitHub Models.

---

## Git Commit Convention

This project follows **Conventional Commits**. Every 3 implementation iterations, a commit is created automatically:

```
feat: add project scanning and technology detection
fix: handle malformed JSON in AI response parsing
docs: update README with architecture section
chore: add .gitignore and .env.example
```
