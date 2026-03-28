# SDD Usage Flow SOP
## Spec-Driven Development — Standard Operating Procedure
> Version: v1.1.0 | Format: EARS

---

## Overview

This SOP describes the complete workflow for using the SDD Checklist to design, plan, and validate software projects. There are **two usage modes**:

| Mode | Command | When to Use |
|------|---------|-------------|
| **Part 1 — Planning** | `sdd plan` | Before writing any code |
| **Part 2 — Analysis** | `sdd analyze <path>` | After/during development |

---

## Part 1: SDD Planning SOP (Before Development)

### Goal
Generate a customized SDD checklist tailored to your specific project, so you have a clear contract before starting development.

---

### Step-by-Step Flow

#### Step 1: Preparation
Before running the tool, have these ready:
- Your **project idea** (name + 2-3 sentence description)
- Your **tech stack** (e.g., "React + Node.js + PostgreSQL")
- Your **target scale** (personal / startup / enterprise)

```bash
# Set your GitHub token (one-time setup)
export GITHUB_TOKEN=ghp_your_token_here

# OR create a .env file
cp .env.example .env
# Edit .env and set GITHUB_TOKEN
```

---

#### Step 2: Start the Planning Session

```bash
sdd plan
# or specify output directory:
sdd plan --output ./docs
```

The tool will guide you through:

```
┌──────────────────────────────────────────────────────────┐
│  1. Enter project name and description                   │
│  2. Select which SDD modules apply (multi-select)        │
│  3. Chat with GitHub Copilot AI (3-5 rounds)             │
│  4. AI generates your customized SDD checklist           │
│  5. Review and save the SDD document                     │
└──────────────────────────────────────────────────────────┘
```

---

#### Step 3: Review the Generated SDD

The tool outputs a `SDD-Plan-<ProjectName>-<Date>.md` file. Review it:

**Check for:**
- [ ] Does the checklist reflect your actual requirements?
- [ ] Are there items checked that don't apply? (uncheck them)
- [ ] Are there items missing that should be included? (add them)
- [ ] Does the scope match your team's capacity?

**Common adjustments:**
- A simple CRUD app likely doesn't need M9 (high concurrency) or M11 (payments)
- A public-facing app always needs M2 (auth) and M8 (security)
- An internal tool may skip M3 (advanced UI/UX) and M4 (data visualization)

---

#### Step 4: Sign Off and Begin Development

Once you've reviewed and adjusted the SDD:

1. **Save** the final version to your project's `/docs` folder
2. **Share** with your team for review
3. **Reference** specific items during development: "This feature implements M1.1.1"
4. **Track** progress by checking items as they're implemented

---

#### Quick Reference: SDD Item Format

```
- [ ] **M1.1.1** The system shall implement Create operations with full input validation.
  └── Not started
- [x] **M1.1.1** The system shall implement Create operations with full input validation.
  └── Implemented
```

---

## Part 2: SDD Analysis SOP (After/During Development)

### Goal
Automatically scan your codebase to generate an SDD compliance report showing what's implemented, what's missing, and how to improve.

---

### Step-by-Step Flow

#### Step 1: Run the Analyzer

```bash
# Analyze current directory
sdd analyze .

# Analyze a specific project
sdd analyze /path/to/your/project

# Save report to a specific folder
sdd analyze ./my-project --output ./sdd-reports
```

---

#### Step 2: What Gets Analyzed

The tool scans these file types:
```
Source:   .cs .ts .tsx .js .jsx .py .go .java .kt .rs .rb .php
Config:   .yaml .yml .json .toml .env.example
Infra:    Dockerfile docker-compose.* k8s/**
Docs:     .md .sql
```

Excluded (too noisy):
```
node_modules/  .git/  bin/  obj/  dist/  build/
__pycache__/   .venv/  vendor/  coverage/
```

---

#### Step 3: Review the Output Files

Two files are generated:

**`SDD-Report-<Project>-<Date>.md`** — Analysis report containing:
```
┌─────────────────────────────────────────┐
│ Overall SDD Coverage: 47.3%             │
│ 95 of 201 requirements implemented      │
├─────────────────────────────────────────┤
│ Module-by-Module breakdown              │
│ ✅ Strengths found                      │
│ ❌ Weaknesses identified                │
│ 💡 Priority improvement suggestions    │
│ Implemented vs. Missing items per module│
└─────────────────────────────────────────┘
```

**`SDD-Checklist-<Project>-<Date>.md`** — Auto-checked SDD document:
```markdown
- [x] **M1.1.1** Create operations (found in code)
- [ ] **M1.1.3** Update operations (not detected)
```

---

#### Step 4: Interpret the Results

| Coverage | Meaning | Recommended Action |
|----------|---------|-------------------|
| ≥ 80% | Excellent | Focus on missing high-priority items |
| 50–79% | Good | Address cons and apply top suggestions |
| 20–49% | Developing | Plan sprints around missing modules |
| < 20% | Early stage | Use Part 1 (planning mode) first |

**Focus order for improvements:**
1. Security (M8) — always highest priority for production
2. Auth/AuthZ (M2) — required before launch
3. Testing (M6) — needed for CI/CD (M5)
4. Then by business priority

---

#### Step 5: Iterative Improvement Cycle

```
┌──────────────────────────────────────────────────┐
│                                                  │
│  Plan  →  Implement  →  Analyze  →  Improve     │
│   │                         │           │       │
│   └──────── Repeat ─────────┘           │       │
│                                         │       │
│              (every sprint/milestone) ──┘       │
│                                                  │
└──────────────────────────────────────────────────┘
```

Recommended cadence:
- **Before kickoff**: Run `sdd plan` to define requirements
- **During development**: Run `sdd analyze` every 1-2 sprints
- **Before each release**: Run `sdd analyze` to verify compliance

---

## Environment Setup Reference

```bash
# Required
GITHUB_TOKEN=ghp_xxxx          # GitHub PAT for Copilot AI

# Optional
SDD_AI_MODEL=gpt-4o-mini       # AI model (default: gpt-4o-mini)
SDD_OUTPUT_DIR=./sdd-output    # Default output directory
```

**Getting a GitHub Token:**
1. Go to https://github.com/settings/tokens
2. Click "Generate new token (classic)"
3. Select no scopes required for GitHub Models public access
4. Copy the `ghp_xxxx` token

---

## Frequently Asked Questions

**Q: I'm not a programmer. Can I use this tool?**
A: Yes! The `sdd plan` mode is fully guided with menus and prompts. No code knowledge needed. Just describe your project in plain language.

**Q: How accurate is the auto-analysis?**
A: The AI uses `gpt-4o` to analyze your code against the 201 requirements. It's accurate for detecting explicit implementations but may miss implicit patterns. Always review the output.

**Q: Can I customize the SDD checklist?**
A: Yes. After generating a document, edit the `.md` file directly — check/uncheck items and add notes.

**Q: What if my project is very large?**
A: The tool limits file context to ~120,000 characters. For very large projects, it intelligently selects the most relevant files. Focus on key source files.

**Q: How often should I run the analysis?**
A: At minimum: before each release. Ideally: every 1-2 sprints.

---

*Generated by SDD Checklist Tool — powered by GitHub Copilot AI*
