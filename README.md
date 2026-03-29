# SDD Checklist Tool

> **Spec-Driven Development assistant powered by GitHub Copilot AI**
> For everyone — no programming experience required to use the planning mode.

Covers **201 requirements across 18 modules**: CRUD, Authentication, UI/UX, Security (OWASP Top 10), Testing, CI/CD, Performance, Database, Payments, Observability, and more.

---

## What Is This?

The **SDD Checklist Tool** (`sdd`) is a command-line tool that helps you:

1. **Plan** — Before writing any code, have an AI-guided conversation to design exactly which requirements your project needs, then get a customized SDD checklist as your development contract.
2. **Analyze** — After (or during) development, automatically scan your entire codebase and get a detailed report showing how much of the SDD standard your project covers, plus pros, cons, and actionable improvement suggestions.

Think of it as a "code quality GPS" — it tells you where you are and how to get where you need to be.

---

## Table of Contents

- [Prerequisites](#prerequisites)
- [Installation](#installation)
- [Configuration — Get Your GitHub Token](#configuration--get-your-github-token)
- [Quick Start (30 seconds)](#quick-start-30-seconds)
- [Part 1: Planning Mode — Before You Code](#part-1-planning-mode--before-you-code)
- [Part 2: Analysis Mode — Scan Your Project](#part-2-analysis-mode--scan-your-project)
- [Understanding the Output Files](#understanding-the-output-files)
- [Interpreting Your Results](#interpreting-your-results)
- [The Iterative Development Cycle](#the-iterative-development-cycle)
- [Environment Variables Reference](#environment-variables-reference)
- [SDD Modules Covered](#sdd-modules-covered)
- [Project Architecture](#project-architecture)
- [Third-Party Packages](#third-party-packages)
- [For Developers](#for-developers)
- [Testing](#testing)
- [FAQ](#faq)

---

## Prerequisites

You need two things installed before starting:

### 1. .NET 10 SDK
Download from the official site: **https://dotnet.microsoft.com/download**

Verify it's installed:
```bash
dotnet --version
# Should print: 10.x.x
```

### 2. A GitHub Account
You need a free GitHub account at **https://github.com** to get the AI token in the next step.

That's it. No paid subscriptions, no OpenAI key, no cloud setup required.

---

## Installation

```bash
# Step 1: Clone this repository
git clone https://github.com/your-username/Spec-Driven-Development-check-list.git
cd Spec-Driven-Development-check-list

# Step 2: Build the tool
dotnet build

# Step 3: Run directly (development mode)
dotnet run --project src/SddChecklist.Cli -- --help
```

### Optional: Install as a Global Command

After building, install the `sdd` command globally so you can use it from any directory:

```bash
# Pack the tool
dotnet pack src/SddChecklist.Cli/SddChecklist.Cli.csproj -o ./nupkg

# Install globally
dotnet tool install --global --add-source ./nupkg SddChecklist.Cli

# Now you can run from anywhere:
sdd --help
```

> **Note:** If you don't install globally, replace every `sdd` command in this guide with:
> `dotnet run --project /path/to/Spec-Driven-Development-check-list/src/SddChecklist.Cli --`
> For example: `dotnet run --project src/SddChecklist.Cli -- plan`

---

## Configuration — Get Your GitHub Token

The tool uses **GitHub Models** (a free AI service provided by GitHub) to power the AI features. You need a GitHub Personal Access Token (PAT) to authenticate.

### Step 1: Create a GitHub Token

1. Go to **https://github.com/settings/tokens**
2. Click **"Generate new token (classic)"**
3. Give it a name (e.g., `sdd-tool`)
4. **No scopes needed** — leave all checkboxes unchecked (GitHub Models public access is free)
5. Click **"Generate token"**
6. Copy the token — it starts with `ghp_`

> Keep this token private. Never share it or commit it to a repository.

### Step 2: Set the Token

**Option A — Environment variable (simplest, recommended for daily use):**
```bash
# macOS / Linux
export GITHUB_TOKEN=ghp_your_token_here

# Windows (PowerShell)
$env:GITHUB_TOKEN = "ghp_your_token_here"
```

**Option B — .env file (persists across sessions):**
```bash
cp .env.example .env
```
Open `.env` in any text editor and set:
```
GITHUB_TOKEN=ghp_your_token_here
```
The tool automatically reads this file at startup.

**Option C — Pass it directly on each command:**
```bash
sdd plan --token ghp_your_token_here
sdd analyze . --token ghp_your_token_here
```

---

## Quick Start (30 seconds)

```bash
# Set your token
export GITHUB_TOKEN=ghp_your_token_here

# Option A: Plan a new project (interactive, guided by AI)
sdd plan

# Option B: Analyze an existing project
sdd analyze /path/to/your/project
```

That's the whole interface. Two commands, one token.

---

## Part 1: Planning Mode — Before You Code

### When to Use
Run `sdd plan` **before writing any code**. This helps you define exactly what your project needs so you start development with a clear, AI-validated spec.

### What You Need Ready
- Your **project name**
- A **2–3 sentence description** of what the project does
- A rough idea of your **tech stack** (e.g., "React + Node.js + PostgreSQL")

### Step-by-Step Walkthrough

#### Step 1 — Start the session
```bash
sdd plan
# Optional: specify where to save the output
sdd plan --output ./docs
```

The tool opens an interactive guided session in your terminal.

#### Step 2 — Enter project info
The tool will ask:
- Project name
- Project description
- Project type (Web App / REST API / Mobile / Desktop / CLI / Microservices)

#### Step 3 — Select relevant SDD modules
A multi-select menu appears showing all 18 modules. Press **Space** to select the ones that apply to your project, then **Enter** to confirm.

```
Example selections:
  ✅ M1  — CRUD 功能設計          (if you have data operations)
  ✅ M2  — 身份驗證與授權          (if you have user login)
  ✅ M8  — 安全性 (OWASP Top 10)  (always recommended for public apps)
  ⬜ M11 — 金流整合               (skip if no payments)
```

#### Step 4 — Chat with GitHub Copilot AI
The AI will ask you 3–5 targeted questions about your project's scale, constraints, and specific needs. Answer in plain language — no technical knowledge required.

The tool is configured to ask up to 3 discussion rounds (configurable in code) to balance gathering comprehensive requirements with keeping the interaction concise and user-friendly.

```
AI:   "Will this app handle more than 1,000 concurrent users?"
You:  "No, it's a personal project for about 10 people."

AI:   "Do you need user registration and login?"
You:  "Yes, with Google login if possible."
```

You can type `done` at any point to skip to the next step.

#### Step 5 — Review and save
The AI generates a customized SDD checklist with only the requirements relevant to your project. A summary table shows which modules are included and how many requirements are selected.

Confirm to save the file:
```
✓ Saved: ./docs/SDD-Plan-MyProject-20260328-1430.md
```

#### Step 6 — Review the generated SDD document

Open the saved `.md` file and check:

| Question | Action if "No" |
|----------|---------------|
| Does the checklist reflect your actual requirements? | Edit the file manually |
| Are there items checked that don't apply? | Uncheck them (`[x]` → `[ ]`) |
| Are there items missing? | Add them manually or re-run |
| Does the scope match your team's capacity? | Remove lower-priority items |

**Common adjustments by project type:**

| Project Type | Usually Skip | Usually Include |
|---|---|---|
| Personal/hobby app | M9 (performance), M11 (payments), M10.2 (DR) | M1, M8 (basic) |
| Public web app | M4 (visualization), M16 (progress UI) | M2, M8, M5, M6 |
| Enterprise system | Nothing — include all relevant | All modules |
| Internal tool | M3.3 (RWD), M11, M4 | M1, M2, M7, M13 |

#### Step 7 — Begin development using the SDD as your contract

```markdown
# During development, reference items like this:
- [x] **M1.1.1** Create operations ← Done in UserController.cs
- [ ] **M1.1.2** Read with pagination ← TODO: Sprint 3
```

---

## Part 2: Analysis Mode — Scan Your Project

### When to Use
Run `sdd analyze` **during or after development** to get an objective view of how well your codebase covers the SDD standard.

### Step-by-Step Walkthrough

#### Step 1 — Run the analyzer

```bash
# Analyze current directory
sdd analyze .

# Analyze a specific path
sdd analyze /Users/me/my-project

# Save report to a custom folder
sdd analyze ./my-project --output ./reports
```

#### Step 2 — Wait for analysis
The tool:
1. Scans all source files in your project
2. Detects your tech stack automatically
3. Sends the code to GitHub Copilot AI in batches (4 groups of modules)
4. Shows a real-time progress bar

This takes **30 seconds to 2 minutes** depending on project size and AI response time.

#### Step 3 — Read the terminal summary
When done, the terminal displays:
- Overall SDD coverage percentage with a visual bar
- Detected technologies
- Module-by-module coverage table with status icons
- Top strengths and weaknesses
- Priority improvement suggestions

#### Step 4 — Review the output files

Two files are saved to your output directory:

**`SDD-Report-<Project>-<Date>.md`** — The full analysis report:
```
┌──────────────────────────────────────────────┐
│  Overall SDD Coverage: 47.3%                 │
│  95 of 201 requirements implemented          │
├──────────────────────────────────────────────┤
│  Module Coverage Table                       │
│  ✅ M1  CRUD             82%  (14/17)        │
│  ⚠️  M2  Auth             50%  (12/24)       │
│  ❌ M6  Testing           14%  (2/14)        │
├──────────────────────────────────────────────┤
│  Overall Strengths                           │
│  ✅ Good input validation patterns           │
│  ✅ Structured error responses               │
│                                              │
│  Overall Weaknesses                          │
│  ❌ No automated tests found                 │
│  ❌ Security headers not configured          │
│                                              │
│  Priority Improvements                       │
│  1. Add unit tests for business logic        │
│  2. Implement JWT refresh token rotation     │
│  3. Add rate limiting middleware             │
└──────────────────────────────────────────────┘
```

**`SDD-Checklist-<Project>-<Date>.md`** — Auto-checked SDD document:
```markdown
- [x] **M1.1.1** Create operations with input validation (found in code)
- [x] **M1.1.2** Read with pagination (detected in repository layer)
- [ ] **M1.1.3** Update with PUT/PATCH semantics (not detected)
- [ ] **M2.2.2** Refresh token rotation (not detected)
```

---

## Understanding the Output Files

| File | Purpose | When to Use |
|------|---------|-------------|
| `SDD-Plan-*.md` | Planning output — your development contract | Before coding; share with team |
| `SDD-Checklist-*.md` | Analysis output — current implementation state | Track progress; include in PR reviews |
| `SDD-Report-*.md` | Analysis output — detailed audit report | Code reviews; before releases; stakeholder reports |

All files are plain Markdown — open them in any editor, GitHub, Notion, or Obsidian.

**Security and Privacy Note:** All output files have home-directory paths redacted (e.g., `/Users/alice/project` becomes `~/project`) to prevent accidentally exposing your system username or filesystem layout when sharing reports or committing them to version control. This applies to both the project path and the complete list of scanned files.

---

## Interpreting Your Results

### Coverage Score

| Coverage | Status | What It Means |
|----------|--------|---------------|
| ≥ 80% | ✅ Excellent | Production-ready quality; focus on remaining gaps |
| 50–79% | ⚠️ Good | Solid foundation; address cons before launch |
| 20–49% | 🔶 Developing | Functional but needs significant work for production |
| < 20% | ❌ Early stage | Run `sdd plan` first to define a proper scope |

### Module Status Icons

| Icon | Meaning |
|------|---------|
| ✅ Good | ≥ 80% of module requirements implemented |
| ⚠️ Partial | 50–79% implemented |
| 🔶 Low | 20–49% implemented |
| ❌ Missing | < 20% implemented |

### Priority Order for Improvements

When you have limited time, tackle improvements in this order:

1. **M8 — Security** (OWASP Top 10) — Always highest priority; security issues can't wait
2. **M2 — Authentication** — Required for any app with user accounts before launch
3. **M6 — Testing** — Needed to support M5 (CI/CD); catch regressions early
4. **M13 — Environment Config** — Foundational for any deployment environment
5. **M1 — CRUD completeness** — Core functionality gaps affect all users
6. Then by your specific business priority

---

## The Iterative Development Cycle

Use this tool repeatedly throughout your project lifecycle, not just once:

```
┌──────────────────────────────────────────────────────┐
│                                                      │
│   KICKOFF          SPRINT 1–N          RELEASE       │
│      │                 │                  │          │
│   sdd plan         sdd analyze        sdd analyze    │
│      │             (every 1-2          (final QA     │
│   Defines          sprints)            gate)         │
│   requirements         │                  │          │
│      │             Fix gaps            Ship! ✅      │
│      └─────────────────┘                            │
│                                                      │
└──────────────────────────────────────────────────────┘
```

**Recommended cadence:**
- **Before kickoff** — Run `sdd plan` to align team on requirements
- **Every 1–2 sprints** — Run `sdd analyze` to track progress and catch regressions
- **Before each release** — Run `sdd analyze` as a final quality gate
- **After major refactors** — Run `sdd analyze` to verify nothing was broken

---

## Environment Variables Reference

| Variable | Required | Default | Description |
|----------|----------|---------|-------------|
| `GITHUB_TOKEN` | **Yes** | — | GitHub Personal Access Token for GitHub Models AI |
| `SDD_AI_MODEL` | No | `gpt-4o-mini` | AI model to use. Options: `gpt-4o`, `gpt-4o-mini` |
| `SDD_OUTPUT_DIR` | No | Current directory | Default directory to save generated files |

Set these in a `.env` file (copy from `.env.example`) or as OS environment variables.

```bash
# .env file example
GITHUB_TOKEN=ghp_xxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxx
SDD_AI_MODEL=gpt-4o
SDD_OUTPUT_DIR=./sdd-reports
```

> **Model choice:** `gpt-4o` gives more accurate analysis; `gpt-4o-mini` is faster and uses fewer API credits. For large projects, `gpt-4o` is recommended.

---

## SDD Modules Covered

| # | Module | Topic | Requirements |
|---|--------|-------|:---:|
| M1 | CRUD 功能設計 | Create, Read, Update, Delete, bulk ops, pagination, search | 17 |
| M2 | 身份驗證與授權 | Registration, login, JWT, MFA, OAuth, RBAC, ABAC, password management | 24 |
| M3 | UI/UX 最佳實踐 | Dark mode, profile settings, responsive design, accessibility (WCAG 2.1) | 18 |
| M4 | 資料視覺化 | Charts, dashboards, drill-down, real-time streaming, export | 9 |
| M5 | CI/CD | Git conventions, CI pipeline, CD pipeline, branch protection | 17 |
| M6 | 測試策略 | Unit, integration, E2E, load testing, coverage reporting | 14 |
| M7 | 程式碼品質與文件 | Code comments, README, API docs, CONTRIBUTING, CHANGELOG | 9 |
| M8 | 安全性 (OWASP) | All OWASP Top 10, CSRF, XSS, secrets management, pen testing | 17 |
| M9 | 效能 / 高併發 | Connection pooling, caching, message queues, auto-scaling, circuit breakers | 16 |
| M10 | 資料庫與雲端 | DB migrations, connection pooling, backups, cross-region replication, DR | 10 |
| M11 | 金流整合 | Payment gateway, PCI DSS, idempotency, webhooks, audit log | 7 |
| M12 | 可觀測性 / 監控 | Structured logging, distributed tracing, Prometheus metrics, Grafana alerts | 11 |
| M13 | 環境變數管理 | 12-Factor App config, .env.example, startup validation, secrets management | 6 |
| M14 | 套件版本管理 | Dependency lock files, Dependabot, vulnerability scanning | 5 |
| M15 | 防呆 / 容錯 | Input validation, idempotent APIs, graceful shutdown, DLQ | 6 |
| M16 | 進度視覺化 | Progress bars, SSE/WebSocket status, job queue dashboard | 4 |
| M17 | 程式碼效能 | Algorithm complexity, N+1 queries, database indexes, lazy loading | 5 |
| M18 | 專案架構規劃 | Clean/Hexagonal Architecture, SRP, interface contracts, feature flags | 6 |
| | **Total** | | **201** |

---

## Project Architecture

```
Spec-Driven-Development-check-list/
│
├── src/
│   ├── SddChecklist.Core/               # Business logic — no UI dependencies
│   │   ├── Models/
│   │   │   ├── SddChecklistItem.cs      # Single SDD requirement item
│   │   │   ├── SddModule.cs             # Module + subsection grouping
│   │   │   ├── SddDocument.cs           # Full SDD document with stats
│   │   │   └── ProjectAnalysisReport.cs # Analysis results model
│   │   ├── Services/
│   │   │   ├── GitHubCopilotService.cs  # GitHub Models AI client (Azure.AI.Inference)
│   │   │   ├── SddMarkdownParser.cs     # Parses SDD .md ↔ domain models
│   │   │   ├── ProjectScanner.cs        # Scans files, detects tech stack
│   │   │   ├── ProjectAnalyzerService.cs# Orchestrates Part 2 analysis
│   │   │   ├── ReportGenerator.cs       # Generates Markdown output files
│   │   │   ├── DotenvLoader.cs          # Reads .env at startup
│   │   │   └── GitAutoCommitService.cs  # Auto git-commit (M5.1.3)
│   │   └── Resources/
│   │       └── SddChecklist.md          # Embedded full checklist (201 items)
│   │
│   └── SddChecklist.Cli/                # CLI entry point
│       ├── Commands/
│       │   ├── PlanCommand.cs           # Part 1: interactive planning
│       │   └── AnalyzeCommand.cs        # Part 2: project analysis
│       └── Program.cs                   # System.CommandLine wiring
│
├── SDD-SOP.md                           # Standard Operating Procedure (SOP)
├── .env.example                         # Environment variable reference template
├── .gitignore
├── README.md                            # This file
└── SddChecklist.slnx                    # .NET solution file
```

### How the AI Works

This tool connects to **GitHub Models** — a free AI inference service provided by GitHub that gives access to `gpt-4o` and `gpt-4o-mini` through your GitHub account.

- **Endpoint:** `https://models.inference.ai.azure.com`
- **Auth:** Your GitHub Personal Access Token
- **SDK:** `Azure.AI.Inference` (official GitHub-recommended C# SDK)
- **No OpenAI subscription required** — GitHub Models is separate and free with a GitHub account

### Auto Git Commit (M5.1.3)

When analyzing a project that is a git repository, the tool automatically executes a `git commit` after every 3 analysis runs. This implements SDD requirement M5.1.3:

> *"WHEN an AI agent completes 3 iterative implementation rounds, the system shall automatically execute `git commit` with a descriptive message."*

Commit messages follow the **Conventional Commits** format:
```
chore: auto-commit after 3 AI iteration rounds

Summary: SDD analysis: 47.3% coverage (95/201 items)
Iteration: 3
Generated by SDD Checklist Tool (M5.1.3 compliance)
```

The auto-commit feature:
- Searches up to 20 parent directories to find the `.git` root (configurable constant `MaxGitParentSearchDepth`)
- Will not commit partial results (when AI analysis timed out)
- Only commits internally-generated summaries, never raw user input or AI responses
- Uses safe subprocess invocation with argument lists (never shell strings) to prevent command injection

---

## Third-Party Packages

| Package | Version | Purpose | License |
|---------|---------|---------|---------|
| `Azure.AI.Inference` | 1.0.0-beta.5 | GitHub Models / GitHub Copilot API client for C# | MIT |
| `Azure.Core` | 1.52.0 | Azure credential and HTTP pipeline primitives | MIT |
| `Spectre.Console` | 0.54.0 | Rich terminal UI: tables, progress bars, prompts, panels | MIT |
| `System.CommandLine` | 3.0.0-preview.2 | CLI argument and subcommand parsing | MIT |

**Package management commands:**

```bash
# Restore all packages
dotnet restore

# Check for known security vulnerabilities
dotnet list package --vulnerable

# Update a specific package
dotnet add src/SddChecklist.Core package Azure.AI.Inference --prerelease

# List all packages with versions
dotnet list package
```

---

## For Developers

### Running in Development

```bash
# Build only
dotnet build

# Run plan command
dotnet run --project src/SddChecklist.Cli -- plan

# Run analyze command
dotnet run --project src/SddChecklist.Cli -- analyze /path/to/project

# Run with verbose output to a specific directory
dotnet run --project src/SddChecklist.Cli -- analyze . --output ./test-output
```

### Project Conventions

- **Conventional Commits** for all commit messages (`feat:`, `fix:`, `docs:`, `chore:`, etc.)
- **Clean Architecture**: `Core` has zero UI dependencies; `Cli` depends on `Core`
- **Embedded Resources**: The SDD checklist is embedded in `Core.dll` — no external file needed at runtime
- **Fail-fast config**: Missing `GITHUB_TOKEN` prompts the user immediately rather than failing mid-execution

### Adding a New SDD Module

1. Add the module to `src/SddChecklist.Core/Resources/SddChecklist.md`
2. The parser automatically picks it up — no code changes needed
3. Rebuild to re-embed the resource: `dotnet build`

### Git Commit Convention

```
feat:     New feature
fix:      Bug fix
docs:     Documentation changes
chore:    Maintenance (build, deps, config)
refactor: Code restructure without behavior change
test:     Adding or updating tests
perf:     Performance improvement
```

### Code Quality Notes

**Performance Optimizations:**
- Progress bars use `string.Create()` for single-allocation rendering (vs. multiple string concatenations)
- Regular expressions used for pattern matching (ID extraction, markdown parsing, validation) are compiled once with `RegexOptions.Compiled` to eliminate repeated interpretation overhead
- Conversation history and result caching are used where appropriate to reduce API calls

**Security Hardening:**
- All file paths in output reports redact the user's home directory (CWE-200 Information Exposure prevention) — both the project path and the complete scanned-files list
- Output directory paths are validated against path-traversal attacks (CWE-22)
- Process invocation for git operations uses argument lists, never shell strings (injection prevention)

---

## Testing

### Test Suite Overview

The project includes a comprehensive test suite with **103 total tests** covering both unit and integration scenarios:

- **Unit Tests:** 95 tests covering Models and Services
- **Integration Tests:** 8 tests for end-to-end scenarios
- **Frameworks:** xUnit, Moq, FluentAssertions, coverlet
- **Test Structure:**
  - `tests/SddChecklist.Tests/Models/` — Data model tests
  - `tests/SddChecklist.Tests/Services/` — Service layer tests
  - `tests/SddChecklist.Tests/Integration/` — Full-stack integration tests

### How to Run Tests

#### Basic test execution

```bash
# Run all tests
dotnet test

# Run with verbose output to see each test name and result
dotnet test --verbosity normal

# Run with minimal output
dotnet test --verbosity quiet
```

#### Filtered test execution

```bash
# Run only unit tests (exclude integration tests)
dotnet test --filter "Category!=Integration"

# Run only integration tests
dotnet test --filter "Category=Integration"

# Run tests for a specific service (e.g., ProjectScanner)
dotnet test --filter "ClassName~ProjectScanner"

# Run a single test by fully qualified name
dotnet test --filter "FullyQualifiedName~SddChecklist.Tests.Services.DotenvLoaderTests.Load_ParsesBasicKeyValue"
```

#### Code coverage analysis

```bash
# Generate code coverage report (XPlat format)
dotnet test --collect:"XPlat Code Coverage"

# Generate coverage and save to specific directory
dotnet test --collect:"XPlat Code Coverage" --results-directory ./coverage

# View coverage results
# Coverage files are saved as .coverage files; open with appropriate tools
# or convert to HTML/XML for reporting
```

### Per-File Test Coverage Table

| Test File | Component Tested | Key Test Scenarios |
|-----------|------------------|-------------------|
| **DotenvLoaderTests.cs** | `DotenvLoader` service | Basic key=value parsing, comment/blank line handling, quoted values, inline comments, env var precedence, invalid key names, missing files, token/model/output-dir getters |
| **GitAutoCommitServiceTests.cs** | `GitAutoCommitService` | Git repo detection, iteration recording threshold, force commit behavior, actual git commit creation via process invocation |
| **GitHubCopilotServiceTests.cs** | `GitHubCopilotService` | Markdown code fence stripping, JSON array parsing with fallback to regex, document deep-cloning, parameter validation (timeout bounds), conversation reset/message addition |
| **ProjectAnalyzerServiceTests.cs** | `ProjectAnalyzerService` | JSON response parsing for checked IDs and module analysis, per-module implementation/missing item mapping, fallback to regex when JSON invalid, batch ID limit enforcement (500 max), graceful handling of unknown modules, progress reporting, timeout handling (partial results), user cancellation propagation |
| **ProjectScannerTests.cs** | `ProjectScanner` service | Directory validation, supported file extension filtering, excluded directories (node_modules, bin, obj), file size limits (50 KB max), sorted output, keyword-based file prioritization, context char limits, GitHub PAT redaction (security), out-of-root file rejection |
| **ReportGeneratorTests.cs** | `ReportGenerator` service | Progress bar rendering for 0%-100%, filename sanitization, output directory path validation (home/CWD allowed, system paths rejected), path canonicalization, analysis report markdown generation with partial result warnings, module summary tables, strengths/weaknesses/suggestions sections, round-trip markdown preservation, file I/O for report and planning docs |
| **SddMarkdownParserTests.cs** | `SddMarkdownParser` | Module/subsection header detection, multi-module parsing, checklist item parsing (checked/unchecked with both 'x' and 'X'), orphan item/subsection handling, unrecognized line ignoring, module context reset between modules, markdown serialization format verification, notes rendering as blockquotes, round-trip preservation |
| **ProjectAnalysisReportTests.cs** | `ProjectAnalysisReport` model | Default property values, delegation to SddDocument for coverage metrics, partial-result flags, skipped module group tracking |
| **SddChecklistItemTests.cs** | `SddChecklistItem` model | All property getters/setters (Id, Description, IsChecked, Evidence, Notes), object initializer construction |
| **SddDocumentTests.cs** | `SddDocument` model | Total/checked item aggregation across modules, completion percentage calculation with proper rounding and edge cases (0 items, 100% checked) |
| **SddModuleTests.cs** | `SddModule` model | Total/checked item aggregation across subsections, count caching with invalidation, AllItems flattening, cache busting behavior |
| **SddMarkdownParserIntegrationTests.cs** | Full embedded resource pipeline | Embedded SddChecklist.md resource parsing (18 modules, 201 items), module ordering validation, item format compliance (M*.*.* pattern), all items unchecked by default, round-trip preservation of full checklist |

### Writing New Tests

#### Test placement and naming

- **Location:** Place test files in `tests/SddChecklist.Tests/` mirroring the `src/` structure
  - Services → `tests/SddChecklist.Tests/Services/ServiceNameTests.cs`
  - Models → `tests/SddChecklist.Tests/Models/ModelNameTests.cs`
  - Integration → `tests/SddChecklist.Tests/Integration/ScenarioNameIntegrationTests.cs`
- **Naming:** Always use `ClassName + "Tests"` suffix (e.g., `DotenvLoaderTests`)
- **Test method names:** Descriptive snake_case following pattern `MethodUnderTest_Scenario_ExpectedOutcome` (e.g., `Load_ParsesBasicKeyValue`)

#### AAA Pattern — Arrange, Act, Assert

Every test should follow the **AAA pattern** for clarity:

```csharp
[Fact]
public void Parse_DetectsModuleHeader()
{
    // Arrange — set up test data and mocks
    var markdown = "## 模組一：CRUD Operations\n";
    var parser = new SddMarkdownParser();

    // Act — invoke the method under test
    var doc = parser.Parse(markdown);

    // Assert — verify the expected outcome
    doc.Modules.Should().ContainSingle();
    doc.Modules[0].Number.Should().Be("一");
    doc.Modules[0].Name.Should().Be("CRUD Operations");
}
```

#### Using Moq vs. Real Implementations

- **Use Moq (mocks)** when:
  - Testing integration with external services (GitHub API, database)
  - Avoiding slow I/O operations (network calls, file reads)
  - Isolating the unit under test from dependencies
  - Example: `Mock<IAnalysisAiService>` to avoid actual API calls

- **Use real implementations** when:
  - Testing the orchestration of multiple components
  - The component is lightweight (e.g., parsing, formatting)
  - You're testing an integration scenario
  - Example: Real `SddMarkdownParser` + real file system in integration tests

#### Test isolation practices

- **Use `IDisposable`** to clean up temp directories and files (see `ProjectScannerTests`, `ReportGeneratorTests`)
- **Unique naming** for environment variables and temp paths to avoid test collisions (use `Guid.NewGuid()`)
- **Set parallel execution to false** for tests that mutate global state (e.g., `DotenvLoaderTests` modifies `Environment` vars) — configured in `.csproj` as `<ParallelizeTestCollections>false</ParallelizeTestCollections>`

#### Assertion library

Use **FluentAssertions** for all assertions — it provides readable, chainable assertions:

```csharp
// Good — fluent, readable
result.Should().NotBeNull().And.HaveCount(5);
result.Should().Contain("expected-value");
action.Should().Throw<ArgumentException>().WithMessage("*contains*");

// Avoid — less readable
Assert.NotNull(result);
Assert.Equal(5, result.Count);
```

---

## FAQ

**Q: I'm not a programmer. Can I use this?**
A: Yes. The `sdd plan` mode uses menus and prompts — you just describe your project in plain English. No code reading or writing required.

**Q: How do I install .NET 10?**
A: Go to https://dotnet.microsoft.com/download, download the installer for your OS (Windows/Mac/Linux), and run it. The `dotnet` command will then be available in your terminal.

**Q: How do I open a terminal?**
A: On **Mac**: press `⌘ + Space`, type "Terminal", press Enter. On **Windows**: press `Win + R`, type "cmd" or "powershell", press Enter. On **Linux**: look for "Terminal" in your applications.

**Q: Is the GitHub Token free?**
A: Yes. GitHub accounts are free, and GitHub Models (the AI service this tool uses) is free to access with a standard GitHub account. No credit card required.

**Q: How accurate is the auto-analysis (Part 2)?**
A: The AI (`gpt-4o`) is accurate for detecting explicit patterns — e.g., JWT auth, database migrations, test files. It may miss very custom or unusual implementations. Always review the output and adjust manually if needed. Use `gpt-4o` for best accuracy (`SDD_AI_MODEL=gpt-4o`).

**Q: My project is huge (1000+ files). Will it work?**
A: Yes. The tool intelligently limits context to ~120,000 characters and selects the most relevant files. Very large monorepos may have lower accuracy — in that case, analyze individual service directories separately.

**Q: Can I edit the generated SDD documents?**
A: Absolutely. All output files are plain Markdown (`.md`). Open them in any text editor, VS Code, Notion, or Obsidian and edit freely. Check items with `[x]`, uncheck with `[ ]`, add notes after items.

**Q: How often should I run the analysis?**
A: Minimum: before each release. Ideal: every 1–2 sprints. The analysis takes 30–120 seconds, so it's not expensive to run frequently.

**Q: What does the auto git-commit do exactly?**
A: After every 3 analysis runs on a git repository, the tool stages all changes and creates a commit with a summary of the analysis results. This implements SDD requirement M5.1.3. You can safely ignore this if you don't want it — it only commits if there are uncommitted changes.

**Q: Can I use this with any programming language?**
A: Yes for Part 2 (analysis). The scanner detects and reads `.cs`, `.ts`, `.js`, `.py`, `.go`, `.java`, `.kt`, `.rs`, `.rb`, `.php`, `.vue`, `.svelte`, and more. Part 1 (planning) is language-agnostic — it works with any tech stack.

---

*SDD Checklist Tool — powered by GitHub Copilot AI | Built with C# .NET 10*
