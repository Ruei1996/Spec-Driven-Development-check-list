# SDD Checklist 工具

> **由 GitHub Copilot AI 驅動的規格驅動開發助手**
> 人人皆可使用——使用規劃模式不需要任何程式設計經驗。

涵蓋 **18 個模組、201 項需求**：CRUD、身份驗證、UI/UX、安全性（OWASP Top 10）、測試、CI/CD、效能、資料庫、金流、可觀測性等。

---

## 這是什麼？

**SDD Checklist 工具**（`sdd`）是一個命令列工具，幫助你：

1. **規劃（Plan）** — 在寫任何程式碼之前，透過 AI 引導的對話，設計你的專案究竟需要哪些需求，最終取得一份量身定制的 SDD 需求清單，作為你的開發契約。
2. **分析（Analyze）** — 在開發中或完成後，自動掃描整個程式碼庫，取得一份詳細報告，顯示你的專案符合 SDD 標準的程度，以及優點、缺點與可執行的改善建議。

把它想像成「程式碼品質 GPS」——告訴你現在在哪裡，以及如何到達目標。

---

## 目錄

- [事前準備](#事前準備)
- [安裝](#安裝)
- [設定 GitHub Token](#設定-github-token)
- [快速開始（30 秒上手）](#快速開始30-秒上手)
- [第一部分：規劃模式——開始寫程式之前](#第一部分規劃模式開始寫程式之前)
- [第二部分：分析模式——掃描你的專案](#第二部分分析模式掃描你的專案)
- [了解輸出檔案](#了解輸出檔案)
- [解讀分析結果](#解讀分析結果)
- [迭代開發循環](#迭代開發循環)
- [環境變數參考](#環境變數參考)
- [SDD 涵蓋模組](#sdd-涵蓋模組)
- [專案架構](#專案架構)
- [第三方套件](#第三方套件)
- [開發者說明](#開發者說明)
- [常見問題 FAQ](#常見問題-faq)

---

## 事前準備

開始之前需要安裝兩樣東西：

### 1. .NET 10 SDK
從官方網站下載：**https://dotnet.microsoft.com/download**

確認安裝成功：
```bash
dotnet --version
# 應顯示：10.x.x
```

### 2. GitHub 帳號
需要一個免費的 GitHub 帳號（https://github.com），用來在下一步取得 AI Token。

就這樣。不需要付費訂閱、不需要 OpenAI 金鑰、不需要雲端設定。

---

## 安裝

```bash
# 第一步：Clone 此倉庫
git clone https://github.com/your-username/Spec-Driven-Development-check-list.git
cd Spec-Driven-Development-check-list

# 第二步：建置工具
dotnet build

# 第三步：直接執行（開發模式）
dotnet run --project src/SddChecklist.Cli -- --help
```

### 選用：安裝為全域命令

建置完成後，將 `sdd` 命令安裝至全域，即可在任何目錄使用：

```bash
# 打包工具
dotnet pack src/SddChecklist.Cli/SddChecklist.Cli.csproj -o ./nupkg

# 全域安裝
dotnet tool install --global --add-source ./nupkg SddChecklist.Cli

# 現在可以在任何地方執行：
sdd --help
```

> **注意：** 若未安裝至全域，請將本指南中所有 `sdd` 命令替換為：
> `dotnet run --project /path/to/Spec-Driven-Development-check-list/src/SddChecklist.Cli --`
> 例如：`dotnet run --project src/SddChecklist.Cli -- plan`

---

## 設定 GitHub Token

本工具使用 **GitHub Models**（GitHub 提供的免費 AI 服務）驅動 AI 功能。你需要一個 GitHub Personal Access Token（PAT）進行驗證。

### 第一步：建立 GitHub Token

1. 前往 **https://github.com/settings/tokens**
2. 點擊 **「Generate new token (classic)」**
3. 取一個名稱（例如 `sdd-tool`）
4. **不需要任何 Scope**——所有核取方塊保持未選取（GitHub Models 公開存取免費）
5. 點擊 **「Generate token」**
6. 複製 Token——它以 `ghp_` 開頭

> 請妥善保管此 Token，不要分享或提交到任何倉庫。

### 第二步：設定 Token

**方式 A — 環境變數（最簡單，日常使用推薦）：**
```bash
# macOS / Linux
export GITHUB_TOKEN=ghp_你的token

# Windows（PowerShell）
$env:GITHUB_TOKEN = "ghp_你的token"
```

**方式 B — .env 檔案（跨 Session 持久保存）：**
```bash
cp .env.example .env
```
用任何文字編輯器開啟 `.env`，設定：
```
GITHUB_TOKEN=ghp_你的token
```
工具在啟動時會自動讀取此檔案。

**方式 C — 每次命令直接傳入：**
```bash
sdd plan --token ghp_你的token
sdd analyze . --token ghp_你的token
```

---

## 快速開始（30 秒上手）

```bash
# 設定 Token
export GITHUB_TOKEN=ghp_你的token

# 方式 A：規劃新專案（互動式，由 AI 引導）
sdd plan

# 方式 B：分析現有專案
sdd analyze /path/to/your/project
```

整個介面就這樣。兩個命令，一個 Token。

---

## 第一部分：規劃模式——開始寫程式之前

### 何時使用
在**寫任何程式碼之前**執行 `sdd plan`。這幫助你定義專案需要什麼，讓你以清晰、AI 驗證過的規格開始開發。

### 需要準備的資料
- 你的**專案名稱**
- **2–3 句話**描述專案的功能
- 大致的**技術棧**想法（例如「React + Node.js + PostgreSQL」）

### 逐步操作說明

#### 第一步 — 啟動規劃 Session
```bash
sdd plan
# 可選：指定輸出目錄
sdd plan --output ./docs
```

工具會在終端機開啟一個互動式引導 Session。

#### 第二步 — 輸入專案資訊
工具會詢問：
- 專案名稱
- 專案描述
- 專案類型（Web 應用程式 / REST API / 行動 App / 桌面應用程式 / CLI 工具 / 微服務）

#### 第三步 — 選擇相關 SDD 模組
畫面出現包含全部 18 個模組的多選選單。按**空白鍵**選取適用的模組，按 **Enter** 確認。

```
選擇範例：
  ✅ M1  — CRUD 功能設計          （有資料操作時選取）
  ✅ M2  — 身份驗證與授權          （有使用者登入時選取）
  ✅ M8  — 安全性 (OWASP Top 10)  （公開 App 強烈建議）
  ⬜ M11 — 金流整合               （無付款功能時略過）
```

#### 第四步 — 與 GitHub Copilot AI 對話
AI 會針對你的專案規模、限制和具體需求詢問 3–5 個問題。用白話文回答即可，不需要技術背景。

```
AI：「這個 App 需要支援超過 1,000 人同時使用嗎？」
你：「不需要，是個人專案，大概 10 個人用。」

AI：「需要使用者註冊和登入功能嗎？」
你：「需要，如果可以支援 Google 登入最好。」
```

隨時輸入 `done` 可跳過到下一步。

#### 第五步 — 審閱並儲存
AI 產生一份量身定制的 SDD 需求清單，只包含與你的專案相關的需求項目。摘要表格顯示包含了哪些模組及選取了多少條需求。

確認後儲存檔案：
```
✓ 已儲存：./docs/SDD-Plan-MyProject-20260328-1430.md
```

#### 第六步 — 審閱產生的 SDD 文件

開啟儲存的 `.md` 檔案，檢查以下項目：

| 問題 | 若答案為「否」，應採取的行動 |
|------|--------------------|
| 需求清單是否符合實際需求？ | 直接手動編輯檔案 |
| 有打勾的項目其實不適用？ | 取消勾選（`[x]` → `[ ]`） |
| 有遺漏的需求項目？ | 手動新增或重新執行 |
| 範圍是否符合團隊的能力？ | 移除較低優先的項目 |

**依專案類型常見的調整建議：**

| 專案類型 | 通常可略過 | 通常需要包含 |
|---|---|---|
| 個人 / 興趣專案 | M9（效能）、M11（金流）、M10.2（DR） | M1、M8（基本） |
| 公開 Web 應用程式 | M4（視覺化）、M16（進度 UI） | M2、M8、M5、M6 |
| 企業系統 | 無——包含所有相關模組 | 全部模組 |
| 內部工具 | M3.3（RWD）、M11、M4 | M1、M2、M7、M13 |

#### 第七步 — 以 SDD 文件作為開發契約

```markdown
# 開發過程中，這樣引用需求項目：
- [x] **M1.1.1** Create 操作 ← 已在 UserController.cs 完成
- [ ] **M1.1.2** 含分頁的 Read ← TODO：Sprint 3
```

---

## 第二部分：分析模式——掃描你的專案

### 何時使用
在**開發中或完成後**執行 `sdd analyze`，客觀評估程式碼庫符合 SDD 標準的程度。

### 逐步操作說明

#### 第一步 — 執行分析器

```bash
# 分析當前目錄
sdd analyze .

# 分析指定路徑
sdd analyze /Users/me/my-project

# 將報告儲存到自訂資料夾
sdd analyze ./my-project --output ./reports
```

#### 第二步 — 等待分析完成
工具會：
1. 掃描專案中的所有原始碼檔案
2. 自動偵測你的技術棧
3. 分批（4 個模組群組）將程式碼傳送給 GitHub Copilot AI
4. 顯示即時進度條

依專案大小和 AI 回應時間，需要 **30 秒到 2 分鐘**。

#### 第三步 — 閱讀終端機摘要
完成後，終端機顯示：
- 附視覺化進度條的整體 SDD 涵蓋率百分比
- 偵測到的技術棧
- 含狀態圖示的逐模組涵蓋率表格
- 主要優點與缺點
- 優先改善建議

#### 第四步 — 審閱輸出檔案

兩個檔案儲存到你的輸出目錄：

**`SDD-Report-<專案>-<日期>.md`** — 完整分析報告：
```
┌──────────────────────────────────────────────┐
│  整體 SDD 涵蓋率：47.3%                      │
│  201 項需求中已實作 95 項                    │
├──────────────────────────────────────────────┤
│  模組涵蓋率表格                              │
│  ✅ M1  CRUD             82%  (14/17)        │
│  ⚠️  M2  身份驗證         50%  (12/24)       │
│  ❌ M6  測試             14%  (2/14)         │
├──────────────────────────────────────────────┤
│  整體優點                                    │
│  ✅ 良好的輸入驗證模式                      │
│  ✅ 結構化的錯誤回應                        │
│                                              │
│  整體缺點                                    │
│  ❌ 未找到自動化測試                        │
│  ❌ 未設定安全性 HTTP Headers               │
│                                              │
│  優先改善建議                                │
│  1. 為業務邏輯新增單元測試                  │
│  2. 實作 JWT Refresh Token 輪換             │
│  3. 新增速率限制中介軟體                    │
└──────────────────────────────────────────────┘
```

**`SDD-Checklist-<專案>-<日期>.md`** — 自動勾選的 SDD 文件：
```markdown
- [x] **M1.1.1** 含輸入驗證的 Create 操作（在程式碼中找到）
- [x] **M1.1.2** 含分頁的 Read（在 Repository 層偵測到）
- [ ] **M1.1.3** 含 PUT/PATCH 語義的 Update（未偵測到）
- [ ] **M2.2.2** Refresh Token 輪換（未偵測到）
```

---

## 了解輸出檔案

| 檔案 | 用途 | 何時使用 |
|------|------|---------|
| `SDD-Plan-*.md` | 規劃輸出——你的開發契約 | 開始寫程式前；分享給團隊 |
| `SDD-Checklist-*.md` | 分析輸出——目前的實作狀態 | 追蹤進度；納入 PR Review |
| `SDD-Report-*.md` | 分析輸出——詳細稽核報告 | Code Review；發布前；利害關係人報告 |

所有檔案都是純 Markdown——可用任何編輯器、GitHub、Notion 或 Obsidian 開啟。

---

## 解讀分析結果

### 涵蓋率分數

| 涵蓋率 | 狀態 | 代表意義 |
|--------|------|---------|
| ≥ 80% | ✅ 優秀 | 符合生產品質；專注剩餘缺口 |
| 50–79% | ⚠️ 良好 | 基礎扎實；上線前解決缺點 |
| 20–49% | 🔶 發展中 | 功能可用但需大量工作才能上生產環境 |
| < 20% | ❌ 早期階段 | 先執行 `sdd plan` 定義適當範圍 |

### 模組狀態圖示

| 圖示 | 意義 |
|------|------|
| ✅ 良好 | ≥ 80% 的模組需求已實作 |
| ⚠️ 部分 | 50–79% 已實作 |
| 🔶 偏低 | 20–49% 已實作 |
| ❌ 缺失 | < 20% 已實作 |

### 時間有限時的改善優先順序

1. **M8 — 安全性**（OWASP Top 10）——永遠最高優先；安全問題不能等
2. **M2 — 身份驗證**——有使用者帳號的 App 上線前必須完成
3. **M6 — 測試**——支援 M5（CI/CD）所必需；及早發現迴歸
4. **M13 — 環境設定**——任何部署環境的基礎
5. **M1 — CRUD 完整性**——核心功能缺口影響所有使用者
6. 其後依照業務優先順序排列

---

## 迭代開發循環

在整個專案生命週期中反覆使用本工具，而不只是用一次：

```
┌──────────────────────────────────────────────────────┐
│                                                      │
│   專案啟動        Sprint 1–N         發布前          │
│      │                │                 │           │
│   sdd plan        sdd analyze       sdd analyze     │
│      │            （每 1–2 Sprint）   （最終品質關卡）│
│   定義需求             │                 │           │
│      │            修復缺口          正式上線 ✅      │
│      └────────────────┘                            │
│                                                      │
└──────────────────────────────────────────────────────┘
```

**建議頻率：**
- **專案啟動前**——執行 `sdd plan` 讓團隊對需求達成共識
- **每 1–2 個 Sprint**——執行 `sdd analyze` 追蹤進度並發現迴歸
- **每次發布前**——執行 `sdd analyze` 作為最終品質關卡
- **大型重構後**——執行 `sdd analyze` 確認沒有破壞現有實作

---

## 環境變數參考

| 變數 | 是否必填 | 預設值 | 說明 |
|------|----------|--------|------|
| `GITHUB_TOKEN` | **是** | — | GitHub Models AI 用的 GitHub Personal Access Token |
| `SDD_AI_MODEL` | 否 | `gpt-4o-mini` | 使用的 AI 模型。選項：`gpt-4o`、`gpt-4o-mini` |
| `SDD_OUTPUT_DIR` | 否 | 當前目錄 | 儲存產生檔案的預設目錄 |

可在 `.env` 檔案中設定（從 `.env.example` 複製），或設定為 OS 環境變數。

```bash
# .env 範例
GITHUB_TOKEN=ghp_xxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxx
SDD_AI_MODEL=gpt-4o
SDD_OUTPUT_DIR=./sdd-reports
```

> **模型選擇：** `gpt-4o` 分析更準確；`gpt-4o-mini` 更快速且使用較少 API 配額。大型專案建議使用 `gpt-4o`。

---

## SDD 涵蓋模組

| # | 模組 | 涵蓋主題 | 需求數 |
|---|------|---------|:---:|
| M1 | CRUD 功能設計 | 建立、讀取、更新、刪除、批次操作、分頁、搜尋 | 17 |
| M2 | 身份驗證與授權 | 註冊、登入、JWT、MFA、OAuth、RBAC、ABAC、密碼管理 | 24 |
| M3 | UI/UX 最佳實踐 | 深色模式、個人資料設定、響應式設計、無障礙（WCAG 2.1） | 18 |
| M4 | 資料視覺化 | 圖表、儀表板、下鑽、即時串流、匯出 | 9 |
| M5 | CI/CD | Git 規範、CI Pipeline、CD Pipeline、分支保護 | 17 |
| M6 | 測試策略 | 單元、整合、E2E、負載測試、涵蓋率報告 | 14 |
| M7 | 程式碼品質與文件 | 程式碼註解、README、API 文件、CONTRIBUTING、CHANGELOG | 9 |
| M8 | 安全性（OWASP） | 全部 OWASP Top 10、CSRF、XSS、機敏資訊管理、滲透測試 | 17 |
| M9 | 效能 / 高併發 | 連線池、多層快取、訊息佇列、自動擴容、斷路器 | 16 |
| M10 | 資料庫與雲端 | DB Migration、連線池、備份、跨區複製、DR | 10 |
| M11 | 金流整合 | 金流閘道、PCI DSS、冪等性、Webhook、稽核日誌 | 7 |
| M12 | 可觀測性 / 監控 | 結構化日誌、分散式追蹤、Prometheus 指標、Grafana 告警 | 11 |
| M13 | 環境變數管理 | 12-Factor App 設定、.env.example、啟動驗證、機敏資訊管理 | 6 |
| M14 | 套件版本管理 | 依賴鎖定檔、Dependabot、漏洞掃描 | 5 |
| M15 | 防呆 / 容錯 | 輸入驗證、冪等 API、優雅關閉、DLQ | 6 |
| M16 | 進度視覺化 | 進度條、SSE/WebSocket 狀態、任務佇列儀表板 | 4 |
| M17 | 程式碼效能 | 演算法複雜度、N+1 查詢、資料庫索引、Lazy Loading | 5 |
| M18 | 專案架構規劃 | Clean/Hexagonal Architecture、SRP、介面契約、Feature Flag | 6 |
| | **合計** | | **201** |

---

## 專案架構

```
Spec-Driven-Development-check-list/
│
├── src/
│   ├── SddChecklist.Core/               # 業務邏輯——無 UI 依賴
│   │   ├── Models/
│   │   │   ├── SddChecklistItem.cs      # 單一 SDD 需求項目
│   │   │   ├── SddModule.cs             # 模組與子章節分組
│   │   │   ├── SddDocument.cs           # 含統計資料的完整 SDD 文件
│   │   │   └── ProjectAnalysisReport.cs # 分析結果模型
│   │   ├── Services/
│   │   │   ├── GitHubCopilotService.cs  # GitHub Models AI 客戶端（Azure.AI.Inference）
│   │   │   ├── SddMarkdownParser.cs     # SDD .md ↔ Domain Model 解析器
│   │   │   ├── ProjectScanner.cs        # 檔案掃描、技術棧偵測
│   │   │   ├── ProjectAnalyzerService.cs# 協調第二部分分析流程
│   │   │   ├── ReportGenerator.cs       # 產生 Markdown 輸出檔案
│   │   │   ├── DotenvLoader.cs          # 啟動時讀取 .env
│   │   │   └── GitAutoCommitService.cs  # 自動 git commit（M5.1.3）
│   │   └── Resources/
│   │       └── SddChecklist.md          # 嵌入的完整需求清單（201 項）
│   │
│   └── SddChecklist.Cli/                # CLI 入口
│       ├── Commands/
│       │   ├── PlanCommand.cs           # 第一部分：互動式規劃
│       │   └── AnalyzeCommand.cs        # 第二部分：專案分析
│       └── Program.cs                   # System.CommandLine 連接
│
├── SDD-SOP.md                           # 標準操作流程（SOP）
├── .env.example                         # 環境變數參考範本
├── .gitignore
├── README.md                            # 英文版說明文件
├── README.zh-TW.md                      # 本檔案（繁體中文版）
└── SddChecklist.slnx                    # .NET 解決方案檔
```

### AI 如何運作

本工具連接至 **GitHub Models**——GitHub 提供的免費 AI 推論服務，透過你的 GitHub 帳號存取 `gpt-4o` 和 `gpt-4o-mini`。

- **端點：** `https://models.inference.ai.azure.com`
- **驗證：** 你的 GitHub Personal Access Token
- **SDK：** `Azure.AI.Inference`（GitHub 官方推薦的 C# SDK）
- **不需要 OpenAI 訂閱**——GitHub Models 是獨立且免費的服務，只需 GitHub 帳號

### 自動 Git Commit（M5.1.3）

當分析的專案是 git 倉庫時，工具會在每執行 3 次分析後自動執行 `git commit`。這實作了 SDD 需求 M5.1.3：

> *「當 AI Agent 完成 3 輪迭代實作後，系統應自動執行 git commit 並附上描述性的 commit 訊息。」*

Commit 訊息遵循 **Conventional Commits** 格式：
```
chore: auto-commit after 3 AI iteration rounds

Summary: SDD analysis: 47.3% coverage (95/201 items)
Iteration: 3
Generated by SDD Checklist Tool (M5.1.3 compliance)
```

---

## 第三方套件

| 套件 | 版本 | 用途 | 授權 |
|------|------|------|------|
| `Azure.AI.Inference` | 1.0.0-beta.5 | C# 的 GitHub Models / GitHub Copilot API 客戶端 | MIT |
| `Azure.Core` | 1.52.0 | Azure 憑證與 HTTP Pipeline 基礎元件 | MIT |
| `Spectre.Console` | 0.54.0 | 豐富的終端機 UI：表格、進度條、提示、面板 | MIT |
| `System.CommandLine` | 3.0.0-preview.2 | CLI 引數與子命令解析 | MIT |

**套件管理命令：**

```bash
# 還原所有套件
dotnet restore

# 檢查已知安全漏洞
dotnet list package --vulnerable

# 更新特定套件
dotnet add src/SddChecklist.Core package Azure.AI.Inference --prerelease

# 列出所有套件及版本
dotnet list package
```

---

## 開發者說明

### 開發環境執行

```bash
# 僅建置
dotnet build

# 執行 plan 命令
dotnet run --project src/SddChecklist.Cli -- plan

# 執行 analyze 命令
dotnet run --project src/SddChecklist.Cli -- analyze /path/to/project

# 指定輸出目錄並執行
dotnet run --project src/SddChecklist.Cli -- analyze . --output ./test-output
```

### 專案慣例

- 所有 Commit 訊息遵循 **Conventional Commits**（`feat:`、`fix:`、`docs:`、`chore:` 等）
- **Clean Architecture**：`Core` 對 UI 零依賴；`Cli` 依賴 `Core`
- **嵌入資源**：SDD 需求清單嵌入在 `Core.dll` 中——執行時不需要外部檔案
- **快速失敗設定**：缺少 `GITHUB_TOKEN` 時立即提示使用者，而非在執行到一半時才失敗

### 新增 SDD 模組

1. 將模組新增至 `src/SddChecklist.Core/Resources/SddChecklist.md`
2. 解析器自動識別——不需要修改程式碼
3. 重新建置以重新嵌入資源：`dotnet build`

### Git Commit 規範

```
feat:     新功能
fix:      Bug 修復
docs:     文件變更
chore:    維護工作（建置、依賴、設定）
refactor: 不改變行為的程式碼重構
test:     新增或更新測試
perf:     效能改善
```

---

## 常見問題 FAQ

**Q：我不是程式設計師，可以使用這個工具嗎？**
A：可以。`sdd plan` 模式使用選單和提示——你只需要用白話文描述你的專案。不需要閱讀或撰寫程式碼。

**Q：如何安裝 .NET 10？**
A：前往 https://dotnet.microsoft.com/download，下載適合你作業系統（Windows/Mac/Linux）的安裝程式並執行。安裝後，終端機就能使用 `dotnet` 命令。

**Q：如何開啟終端機？**
A：在 **Mac**：按 `⌘ + 空白鍵`，輸入「終端機」，按 Enter。在 **Windows**：按 `Win + R`，輸入「cmd」或「powershell」，按 Enter。在 **Linux**：在應用程式中找「終端機」。

**Q：GitHub Token 需要付費嗎？**
A：不需要。GitHub 帳號免費，本工具使用的 GitHub Models（AI 服務）對標準 GitHub 帳號免費開放。不需要信用卡。

**Q：自動分析（第二部分）有多準確？**
A：AI（`gpt-4o`）能準確偵測明確的模式——例如 JWT 驗證、資料庫 Migration、測試檔案。非常客製化或不尋常的實作可能會漏偵。建議使用 `gpt-4o` 以獲得最佳準確度（設定 `SDD_AI_MODEL=gpt-4o`），並在輸出後人工審閱。

**Q：我的專案很大（1000 多個檔案），可以運作嗎？**
A：可以。工具會智能限制上下文到 ~120,000 個字元，並選取最相關的檔案。非常大的 Monorepo 準確度可能較低——此時建議分別分析各個服務目錄。

**Q：可以編輯產生的 SDD 文件嗎？**
A：當然可以。所有輸出檔案都是純 Markdown（`.md`）。用任何文字編輯器、VS Code、Notion 或 Obsidian 開啟並自由編輯。用 `[x]` 勾選項目，用 `[ ]` 取消勾選，可在項目後新增備註。

**Q：應該多久執行一次分析？**
A：最低標準：每次發布前。理想：每 1–2 個 Sprint。分析只需 30–120 秒，頻繁執行的成本很低。

**Q：自動 git commit 實際上做了什麼？**
A：在 git 倉庫中，每執行 3 次分析後，工具會暫存所有變更並建立一個包含分析結果摘要的 commit。這實作了 SDD 需求 M5.1.3。若不需要此功能，可忽略它——只有在有未提交的變更時才會 commit。

**Q：可以在任何程式語言的專案上使用嗎？**
A：第二部分（分析）可以。掃描器支援 `.cs`、`.ts`、`.js`、`.py`、`.go`、`.java`、`.kt`、`.rs`、`.rb`、`.php`、`.vue`、`.svelte` 等格式。第一部分（規劃）與語言無關——適用於任何技術棧。

---

*SDD Checklist 工具——由 GitHub Copilot AI 驅動 | 以 C# .NET 10 建置*
