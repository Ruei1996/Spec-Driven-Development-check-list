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
- [測試](#測試)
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

工具被設定為最多進行 3 輪討論（程式碼中可設定），以平衡蒐集完整需求與保持互動簡潔、避免使用者疲勞之間的關係。

```
AI：「這個 App 需要支援超過 1,000 位並行使用者嗎？」
你：「不需要，這是一個供 10 人小團隊使用的個人專案。」

AI：「需要使用者註冊和登入嗎？」
你：「需要，最好可以用 Google 登入。」
```

你可以隨時輸入 `done` 跳過至下一步。

#### 第五步 — 檢視並保存
AI 會產生一份量身定制的 SDD 檢查清單，只包含與你專案相關的需求。摘要表格會顯示哪些模組被納入，以及選擇了多少項需求。

確認保存檔案：
```
✓ Saved: ./docs/SDD-Plan-MyProject-20260328-1430.md
```

#### 第六步 — 檢閱生成的 SDD 文件

打開儲存的 `.md` 檔案，並檢查：

| 問題 | 如果回答「否」的行動 |
|----------|---------------|
| 檢查清單是否反映你的實際需求？ | 手動編輯檔案 |
| 是否有不適用的已勾選項目？ | 取消勾選（`[x]` → `[ ]`） |
| 是否有遺漏的項目？ | 手動新增或重新執行 |
| 範圍是否符合你的團隊容量？ | 移除優先級較低的項目 |

**按專案類型常見的調整：**

| 專案類型 | 通常略過 | 通常包含 |
|---|---|---|
| 個人/嗜好應用 | M9（效能）、M11（金流）、M10.2（災難復舊） | M1、M8（基礎） |
| 公開網頁應用 | M4（視覺化）、M16（進度 UI） | M2、M8、M5、M6 |
| 企業系統 | 無——包含所有相關項目 | 所有模組 |
| 內部工具 | M3.3（響應式）、M11、M4 | M1、M2、M7、M13 |

#### 第七步 — 開始開發，以 SDD 作為契約

```markdown
# 開發期間，像這樣引用項目：
- [x] **M1.1.1** 建立操作 ← 在 UserController.cs 完成
- [ ] **M1.1.2** 分頁讀取 ← TODO：第三衝刺
```

---

## 第二部分：分析模式——掃描你的專案

### 何時使用
在開發過程中或完成後執行 `sdd analyze`，客觀地了解你的程式碼庫對 SDD 標準的符合程度。

### 逐步操作說明

#### 第一步 — 執行分析器

```bash
# 分析目前目錄
sdd analyze .

# 分析特定路徑
sdd analyze /Users/me/my-project

# 將報告保存至自訂資料夾
sdd analyze ./my-project --output ./reports
```

#### 第二步 — 等候分析
工具會：
1. 掃描專案中的所有原始檔案
2. 自動偵測你的技術棧
3. 分批向 GitHub Copilot AI 傳送程式碼（4 個模組群組）
4. 顯示即時進度條

分析耗時 **30 秒至 2 分鐘**，取決於專案大小與 AI 回應時間。

#### 第三步 — 閱讀終端機摘要
完成時，終端機會顯示：
- 整體 SDD 覆蓋率百分比與視覺化條狀圖
- 偵測到的技術
- 各模組覆蓋率表格與狀態圖示
- 主要優點和缺點
- 優先改善建議

#### 第四步 — 檢視輸出檔案

兩個檔案會保存至輸出目錄：

**`SDD-Report-<Project>-<Date>.md`** — 完整分析報告：
```
┌──────────────────────────────────────────────┐
│  整體 SDD 覆蓋率：47.3%                      │
│  201 項需求中的 95 項已實作                  │
├──────────────────────────────────────────────┤
│  各模組覆蓋率表格                            │
│  ✅ M1  CRUD             82%  (14/17)       │
│  ⚠️  M2  身份驗證         50%  (12/24)      │
│  ❌ M6  測試             14%  (2/14)        │
├──────────────────────────────────────────────┤
│  整體優點                                    │
│  ✅ 良好的輸入驗證模式                       │
│  ✅ 結構化的錯誤回應                         │
│                                              │
│  整體缺點                                    │
│  ❌ 未發現自動化測試                         │
│  ❌ 未配置安全性標頭                         │
│                                              │
│  優先改善項目                                │
│  1. 為商業邏輯新增單位測試                  │
│  2. 實作 JWT 重新整理 Token 輪轉             │
│  3. 新增速率限制中介軟體                    │
└──────────────────────────────────────────────┘
```

**`SDD-Checklist-<Project>-<Date>.md`** — 自動勾選的 SDD 文件：
```markdown
- [x] **M1.1.1** 建立具有輸入驗證的操作（在程式碼中找到）
- [x] **M1.1.2** 分頁讀取（在存放庫層偵測到）
- [ ] **M1.1.3** 使用 PUT/PATCH 語意的更新（未偵測到）
- [ ] **M2.2.2** 重新整理 Token 輪轉（未偵測到）
```

---

## 了解輸出檔案

| 檔案 | 用途 | 何時使用 |
|------|---------|-------------|
| `SDD-Plan-*.md` | 規劃輸出——你的開發契約 | 開始編碼前；與團隊分享 |
| `SDD-Checklist-*.md` | 分析輸出——目前實作狀態 | 追蹤進度；包含在 PR 檢視中 |
| `SDD-Report-*.md` | 分析輸出——詳細稽核報告 | 程式碼檢視；發布前；利害關係人報告 |

所有檔案都是純 Markdown——可以用任何編輯器、GitHub、Notion 或 Obsidian 打開。

**安全性與隱私注意：** 所有輸出檔案中的主目錄路徑會被編輯（例如 `/Users/alice/project` 變為 `~/project`），以防在分享報告或提交至版本控制時不慎洩露你的系統使用者名稱或檔案系統配置。這適用於專案路徑和完整掃描檔案清單。

---

## 解讀分析結果

### 覆蓋率分數

| 覆蓋率 | 狀態 | 含義 |
|----------|--------|---------------|
| ≥ 80% | ✅ 優秀 | 生產就緒品質；專注於剩餘的缺陷 |
| 50–79% | ⚠️ 良好 | 堅實基礎；發布前解決缺點 |
| 20–49% | 🔶 開發中 | 功能完整但需要大幅改進才能投入生產 |
| < 20% | ❌ 早期階段 | 先執行 `sdd plan` 定義適當的範圍 |

### 模組狀態圖示

| 圖示 | 含義 |
|------|---------|
| ✅ 良好 | 模組需求的 ≥ 80% 已實作 |
| ⚠️ 部分 | 50–79% 已實作 |
| 🔶 不足 | 20–49% 已實作 |
| ❌ 缺失 | < 20% 已實作 |

### 改善優先級順序

時間有限時，按此順序優先改善：

1. **M8 — 安全性**（OWASP Top 10）——永遠是最高優先；安全問題不能等待
2. **M2 — 身份驗證**——任何有使用者帳號的 App 發布前必須備妥
3. **M6 — 測試**——支援 M5（CI/CD）所需；及早發現迴歸
4. **M13 — 環境變數管理**——任何部署環境的基礎
5. **M1 — CRUD 完整性**——核心功能缺陷影響所有使用者
6. 之後按你的業務優先級

---

## 迭代開發循環

在整個專案生命週期中重複使用此工具，不只一次：

```
┌──────────────────────────────────────────────────────┐
│                                                      │
│   專案啟動      衝刺 1–N           發布              │
│      │             │                │                │
│   sdd plan      sdd analyze      sdd analyze        │
│      │          (每 1-2           (最終 QA           │
│   定義          衝刺)             門禁)             │
│   需求             │                │                │
│      │         修復缺陷          出貨! ✅             │
│      └─────────────┘                                 │
│                                                      │
└──────────────────────────────────────────────────────┘
```

**建議頻率：**
- **專案啟動前** — 執行 `sdd plan` 與團隊對齊需求
- **每 1–2 衝刺** — 執行 `sdd analyze` 追蹤進度與發現迴歸
- **各版本發布前** — 執行 `sdd analyze` 作為最終品質門禁
- **重大重構後** — 執行 `sdd analyze` 確認未損壞任何內容

---

## 環境變數參考

| 變數 | 必須 | 預設值 | 說明 |
|----------|----------|---------|-------------|
| `GITHUB_TOKEN` | **是** | — | GitHub Models AI 的 Personal Access Token |
| `SDD_AI_MODEL` | 否 | `gpt-4o-mini` | 使用的 AI 模型。選項：`gpt-4o`、`gpt-4o-mini` |
| `SDD_OUTPUT_DIR` | 否 | 目前目錄 | 保存生成檔案的預設目錄 |

在 `.env` 檔案（從 `.env.example` 複製）或作為 OS 環境變數中設定這些變數。

```bash
# .env 檔案範例
GITHUB_TOKEN=ghp_xxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxx
SDD_AI_MODEL=gpt-4o
SDD_OUTPUT_DIR=./sdd-reports
```

> **模型選擇：** `gpt-4o` 提供更準確的分析；`gpt-4o-mini` 更快且 API 點數使用較少。大型專案建議使用 `gpt-4o`。

---

## SDD 涵蓋模組

| # | 模組 | 主題 | 需求數 |
|---|--------|-------|:---:|
| M1 | CRUD 功能設計 | 建立、讀取、更新、刪除、批量操作、分頁、搜尋 | 17 |
| M2 | 身份驗證與授權 | 註冊、登入、JWT、MFA、OAuth、RBAC、ABAC、密碼管理 | 24 |
| M3 | UI/UX 最佳實踐 | 深色模式、設定檔設置、響應式設計、無障礙（WCAG 2.1） | 18 |
| M4 | 資料視覺化 | 圖表、儀表板、向下探索、實時串流、匯出 | 9 |
| M5 | CI/CD | Git 慣例、CI 管道、CD 管道、分支保護 | 17 |
| M6 | 測試策略 | 單位、整合、E2E、負載測試、覆蓋率報告 | 14 |
| M7 | 程式碼品質與文件 | 程式碼註解、README、API 文件、CONTRIBUTING、CHANGELOG | 9 |
| M8 | 安全性 (OWASP) | 所有 OWASP Top 10、CSRF、XSS、秘密管理、滲透測試 | 17 |
| M9 | 效能 / 高併發 | 連線池、快取、訊息佇列、自動擴展、斷路器 | 16 |
| M10 | 資料庫與雲端 | DB 遷移、連線池、備份、跨區域複寫、災難復舊 | 10 |
| M11 | 金流整合 | 支付閘道、PCI DSS、冪等性、Webhook、稽核日誌 | 7 |
| M12 | 可觀測性 / 監控 | 結構化日誌、分散式追蹤、Prometheus 度量、Grafana 警示 | 11 |
| M13 | 環境變數管理 | 12-Factor App 設定、.env.example、啟動驗證、秘密管理 | 6 |
| M14 | 套件版本管理 | 相依性鎖定檔、Dependabot、漏洞掃描 | 5 |
| M15 | 防呆 / 容錯 | 輸入驗證、冪等 API、優雅關閉、DLQ | 6 |
| M16 | 進度視覺化 | 進度條、SSE/WebSocket 狀態、工作佇列儀表板 | 4 |
| M17 | 程式碼效能 | 演算法複雜度、N+1 查詢、資料庫索引、延遲載入 | 5 |
| M18 | 專案架構規劃 | 清晰/六邊形架構、SRP、介面契約、功能旗標 | 6 |
| | **合計** | | **201** |

---

## 專案架構

```
Spec-Driven-Development-check-list/
│
├── src/
│   ├── SddChecklist.Core/               # 業務邏輯——無 UI 相依
│   │   ├── Models/
│   │   │   ├── SddChecklistItem.cs      # 單一 SDD 需求項目
│   │   │   ├── SddModule.cs             # 模組 + 小節分組
│   │   │   ├── SddDocument.cs           # 完整 SDD 文件與統計
│   │   │   └── ProjectAnalysisReport.cs # 分析結果模型
│   │   ├── Services/
│   │   │   ├── GitHubCopilotService.cs  # GitHub Models AI 用戶端
│   │   │   ├── SddMarkdownParser.cs     # 解析 SDD .md ↔ 領域模型
│   │   │   ├── ProjectScanner.cs        # 掃描檔案、偵測技術棧
│   │   │   ├── ProjectAnalyzerService.cs# 協調第二部分分析
│   │   │   ├── ReportGenerator.cs       # 生成 Markdown 輸出檔案
│   │   │   ├── DotenvLoader.cs          # 啟動時讀取 .env
│   │   │   └── GitAutoCommitService.cs  # 自動 git 提交 (M5.1.3)
│   │   └── Resources/
│   │       └── SddChecklist.md          # 內嵌完整檢查清單
│   │
│   └── SddChecklist.Cli/                # CLI 入口
│       ├── Commands/
│       │   ├── PlanCommand.cs           # 第一部分：互動式規劃
│       │   └── AnalyzeCommand.cs        # 第二部分：專案分析
│       └── Program.cs                   # System.CommandLine 配線
│
├── SDD-SOP.md                           # 標準作業程序 (SOP)
├── .env.example                         # 環境變數參考範本
├── .gitignore
├── README.md                            # 本檔案
└── SddChecklist.slnx                    # .NET 解決方案檔
```

### AI 如何運作

此工具連線至 **GitHub Models** — GitHub 提供的免費 AI 推理服務，提供對 `gpt-4o` 和 `gpt-4o-mini` 的存取。

- **端點：** `https://models.inference.ai.azure.com`
- **驗證：** 你的 GitHub Personal Access Token
- **SDK：** `Azure.AI.Inference`（GitHub 推薦的官方 C# SDK）
- **不需要 OpenAI 訂閱** — GitHub Models 獨立於 GitHub 帳號免費提供

### 自動 Git 提交 (M5.1.3)

在分析 git 存放庫的專案時，工具會在每 3 次分析執行後自動執行 `git commit`。這實作 SDD 需求 M5.1.3：

> *「當 AI 代理完成 3 輪迭代實作時，系統應自動執行 `git commit`，並包含描述性訊息。」*

提交訊息遵循**慣例提交**格式：
```
chore: auto-commit after 3 AI iteration rounds

Summary: SDD analysis: 47.3% coverage (95/201 items)
Iteration: 3
Generated by SDD Checklist Tool (M5.1.3 compliance)
```

自動提交功能：
- 搜尋最多 20 個父目錄以找到 `.git` 根目錄（可設定常數 `MaxGitParentSearchDepth`）
- 不會提交部分結果（AI 分析逾時時）
- 僅提交內部生成的摘要，永不提交原始使用者輸入或 AI 回應
- 使用安全的子程序呼叫，搭配引數清單（永不使用 Shell 字串），以防止命令注入

---

## 第三方套件

| 套件 | 版本 | 用途 | 授權 |
|---------|---------|---------|---------|
| `Azure.AI.Inference` | 1.0.0-beta.5 | GitHub Models / GitHub Copilot API C# 用戶端 | MIT |
| `Azure.Core` | 1.52.0 | Azure 認證與 HTTP 管道基礎 | MIT |
| `Spectre.Console` | 0.54.0 | 豐富終端 UI：表格、進度條、提示、面板 | MIT |
| `System.CommandLine` | 3.0.0-preview.2 | CLI 引數與子命令解析 | MIT |

**套件管理命令：**

```bash
# 還原所有套件
dotnet restore

# 檢查已知安全漏洞
dotnet list package --vulnerable

# 更新特定套件
dotnet add src/SddChecklist.Core package Azure.AI.Inference --prerelease

# 列出所有套件與版本
dotnet list package
```

---

## 開發者說明

### 開發時執行

```bash
# 僅建置
dotnet build

# 執行規劃命令
dotnet run --project src/SddChecklist.Cli -- plan

# 執行分析命令
dotnet run --project src/SddChecklist.Cli -- analyze /path/to/project

# 執行並將詳細輸出保存至特定目錄
dotnet run --project src/SddChecklist.Cli -- analyze . --output ./test-output
```

### 專案慣例

- **慣例提交**用於所有提交訊息（`feat:`、`fix:`、`docs:`、`chore:` 等）
- **清晰架構**：`Core` 無 UI 相依；`Cli` 相依於 `Core`
- **內嵌資源**：SDD 檢查清單內嵌在 `Core.dll` 中——執行時無需外部檔案
- **快速失敗配置**：遺漏 `GITHUB_TOKEN` 時立即提示使用者，而非執行中途失敗

### 新增 SDD 模組

1. 將模組新增至 `src/SddChecklist.Core/Resources/SddChecklist.md`
2. 解析器會自動偵測——無需程式碼變更
3. 重新建置以重新內嵌資源：`dotnet build`

### Git 提交慣例

```
feat:     新功能
fix:      Bug 修復
docs:     文件變更
chore:    維護（建置、相依性、配置）
refactor: 程式碼重構，不改變行為
test:     新增或更新測試
perf:     效能改進
```

### 程式碼品質說明

**效能最佳化：**
- 進度條使用 `string.Create()` 進行單一分配渲染（而非多個字串串接）
- 用於樣式配對（ID 擷取、Markdown 解析、驗證）的正規表達式以 `RegexOptions.Compiled` 編譯一次，以消除重複的解釋開銷
- 適當位置使用對話歷史與結果快取以減少 API 呼叫

**安全強化：**
- 輸出報告中的所有檔案路徑編輯使用者主目錄（CWE-200 資訊洩露防止）——包括專案路徑和完整掃描檔案清單
- 輸出目錄路徑針對路徑遍歷攻擊驗證（CWE-22）
- git 操作的程序呼叫使用引數清單，永不使用 Shell 字串（注入防止）

---

## 測試

### 測試套件概覽

本專案包含一套完整的測試組合，共 **103 項測試**，涵蓋單位與整合測試情境：

- **單位測試：** 95 項測試涵蓋模型與服務
- **整合測試：** 8 項端對端情境測試
- **框架：** xUnit、Moq、FluentAssertions、coverlet
- **測試結構：**
  - `tests/SddChecklist.Tests/Models/` — 資料模型測試
  - `tests/SddChecklist.Tests/Services/` — 服務層測試
  - `tests/SddChecklist.Tests/Integration/` — 完整棧疊整合測試

### 如何執行測試

#### 基本測試執行

```bash
# 執行所有測試
dotnet test

# 執行並顯示詳細輸出，看到每個測試名稱與結果
dotnet test --verbosity normal

# 執行並顯示最小輸出
dotnet test --verbosity quiet
```

#### 篩選測試執行

```bash
# 僅執行單位測試（排除整合測試）
dotnet test --filter "Category!=Integration"

# 僅執行整合測試
dotnet test --filter "Category=Integration"

# 執行特定服務的測試（例如 ProjectScanner）
dotnet test --filter "ClassName~ProjectScanner"

# 按完全限定名稱執行單一測試
dotnet test --filter "FullyQualifiedName~SddChecklist.Tests.Services.DotenvLoaderTests.Load_ParsesBasicKeyValue"
```

#### 程式碼覆蓋率分析

```bash
# 生成程式碼覆蓋率報告（XPlat 格式）
dotnet test --collect:"XPlat Code Coverage"

# 生成覆蓋率並保存至特定目錄
dotnet test --collect:"XPlat Code Coverage" --results-directory ./coverage

# 檢視覆蓋率結果
# 覆蓋率檔案另存為 .coverage 檔案；使用適當的工具開啟
# 或轉換為 HTML/XML 用於報告
```

### 各檔案測試覆蓋率表

| 測試檔案 | 測試的元件 | 關鍵測試情境 |
|-----------|------------------|-------------------|
| **DotenvLoaderTests.cs** | `DotenvLoader` 服務 | 基本鍵值解析、註解/空白行處理、帶引號值、內聯註解、環境變數優先級、無效鍵名、遺失檔案、token/model/output-dir getter |
| **GitAutoCommitServiceTests.cs** | `GitAutoCommitService` | Git 存放庫偵測、迭代記錄閾值、強制提交行為、透過程序呼叫實際建立 git 提交 |
| **GitHubCopilotServiceTests.cs** | `GitHubCopilotService` | Markdown 程式碼柵欄去除、JSON 陣列解析搭配正規表達式後備、文件深度複製、參數驗證（逾時界限）、對話重設/訊息新增 |
| **ProjectAnalyzerServiceTests.cs** | `ProjectAnalyzerService` | 已勾選 ID 與模組分析的 JSON 回應解析、各模組實作/遺漏項目對應、JSON 無效時的正規表達式後備、批次 ID 限制執行（最多 500）、未知模組的優雅處理、進度報告、逾時處理（部分結果）、使用者取消傳播 |
| **ProjectScannerTests.cs** | `ProjectScanner` 服務 | 目錄驗證、支援檔案副檔名篩選、排除目錄（node_modules、bin、obj）、檔案大小限制（最多 50 KB）、排序輸出、關鍵字型檔案優先化、內容字元限制、GitHub PAT 編輯（安全性）、根外檔案拒絕 |
| **ReportGeneratorTests.cs** | `ReportGenerator` 服務 | 進度條渲染（0%-100%）、檔名消毒、輸出目錄路徑驗證（允許主目錄/CWD、拒絕系統路徑）、路徑規範化、分析報告 Markdown 生成搭配部分結果警告、模組摘要表格、優點/缺點/建議章節、往返 Markdown 保留、報告與規劃文件檔案 I/O |
| **SddMarkdownParserTests.cs** | `SddMarkdownParser` | 模組/小節標題偵測、多模組解析、檢查清單項目解析（已勾選/未勾選搭配 'x' 和 'X'）、孤立項目/小節處理、無法辨識行忽略、模組間上下文重設、Markdown 序列化格式驗證、註解以區塊引用渲染、往返保留 |
| **ProjectAnalysisReportTests.cs** | `ProjectAnalysisReport` 模型 | 預設屬性值、委託 SddDocument 的覆蓋率度量、部分結果旗標、略過模組群組追蹤 |
| **SddChecklistItemTests.cs** | `SddChecklistItem` 模型 | 所有屬性 getter/setter（Id、Description、IsChecked、Evidence、Notes）、物件初始化器建構 |
| **SddDocumentTests.cs** | `SddDocument` 模型 | 各模組間的總計/已勾選項目彙總、完成百分比計算搭配適當四捨五入與邊界情況（0 項、100% 已勾選） |
| **SddModuleTests.cs** | `SddModule` 模型 | 各小節間的總計/已勾選項目彙總、計數快取搭配無效化、AllItems 扁平化、快取清除行為 |
| **SddMarkdownParserIntegrationTests.cs** | 完整內嵌資源管道 | 內嵌 SddChecklist.md 資源解析（18 個模組、201 項）、模組順序驗證、項目格式遵循（M*.*.* 模式）、所有項目預設為未勾選、完整檢查清單往返保留 |

### 編寫新測試

#### 測試位置與命名

- **位置：** 將測試檔案放在 `tests/SddChecklist.Tests/` 並鏡像 `src/` 結構
  - 服務 → `tests/SddChecklist.Tests/Services/ServiceNameTests.cs`
  - 模型 → `tests/SddChecklist.Tests/Models/ModelNameTests.cs`
  - 整合 → `tests/SddChecklist.Tests/Integration/ScenarioNameIntegrationTests.cs`
- **命名：** 一律使用 `ClassName + "Tests"` 後綴（例如 `DotenvLoaderTests`）
- **測試方法名稱：** 描述性蛇形命名，遵循模式 `MethodUnderTest_Scenario_ExpectedOutcome`（例如 `Load_ParsesBasicKeyValue`）

#### AAA 模式 — 準備、執行、驗證

每個測試應遵循 **AAA 模式**以清晰：

```csharp
[Fact]
public void Parse_DetectsModuleHeader()
{
    // 準備 — 設定測試資料與 mock
    var markdown = "## 模組一：CRUD Operations\n";
    var parser = new SddMarkdownParser();

    // 執行 — 叫用測試中的方法
    var doc = parser.Parse(markdown);

    // 驗證 — 驗證預期結果
    doc.Modules.Should().ContainSingle();
    doc.Modules[0].Number.Should().Be("一");
    doc.Modules[0].Name.Should().Be("CRUD Operations");
}
```

#### 使用 Moq 對比真實實作

- **使用 Moq（Mock）** 當：
  - 測試與外部服務整合（GitHub API、資料庫）
  - 避免緩慢 I/O 操作（網路呼叫、檔案讀取）
  - 將測試中的單位與相依性隔離
  - 範例：`Mock<IAnalysisAiService>` 以避免實際 API 呼叫

- **使用真實實作** 當：
  - 測試多個元件的協調
  - 元件輕量（例如解析、格式化）
  - 你在測試整合情境
  - 範例：真實 `SddMarkdownParser` + 整合測試中的真實檔案系統

#### 測試隔離實踐

- **使用 `IDisposable`** 清理暫存目錄和檔案（參見 `ProjectScannerTests`、`ReportGeneratorTests`）
- **唯一命名**環境變數與暫存路徑，以避免測試衝突（使用 `Guid.NewGuid()`）
- **設定平行執行為關閉**，用於會改變全域狀態的測試（例如 `DotenvLoaderTests` 改變 `Environment` 變數）— 在 `.csproj` 中設定為 `<ParallelizeTestCollections>false</ParallelizeTestCollections>`

#### 判斷提示庫

將 **FluentAssertions** 用於所有判斷提示——它提供可讀的、可鏈結的判斷提示：

```csharp
// 佳 — 流暢、可讀
result.Should().NotBeNull().And.HaveCount(5);
result.Should().Contain("expected-value");
action.Should().Throw<ArgumentException>().WithMessage("*contains*");

// 避免 — 較不可讀
Assert.NotNull(result);
Assert.Equal(5, result.Count);
```

---

## 常見問題 FAQ

**Q：我不是程式設計師。我可以使用此工具嗎？**
A：可以。`sdd plan` 模式使用菜單與提示——你只需用白話文描述你的專案。不需要閱讀或編寫程式碼。

**Q：如何安裝 .NET 10？**
A：前往 https://dotnet.microsoft.com/download，下載適用於你作業系統的安裝程式（Windows/Mac/Linux），並執行。`dotnet` 命令會在你的終端機中可用。

**Q：如何開啟終端機？**
A：在 **Mac** 上：按 `⌘ + Space`、輸入「終端機」、按 Enter。在 **Windows** 上：按 `Win + R`、輸入「cmd」或「powershell」、按 Enter。在 **Linux** 上：在應用程式中尋找「終端機」。

**Q：GitHub Token 免費嗎？**
A：是的。GitHub 帳號免費，此工具使用的 GitHub Models（AI 服務）可透過標準 GitHub 帳號免費存取。無需信用卡。

**Q：自動分析（第二部分）準確性如何？**
A：AI（`gpt-4o`）善於偵測明確的模式——例如 JWT 身份驗證、資料庫遷移、測試檔案。它可能會漏掉非常自訂或不尋常的實作。務必檢視輸出並在需要時手動調整。使用 `gpt-4o` 以獲得最佳準確性（`SDD_AI_MODEL=gpt-4o`）。

**Q：我的專案很大（1000+ 個檔案）。會運作嗎？**
A：會。工具聰慧地將內容限制在約 120,000 字元，並選擇最相關的檔案。非常大的單一程式碼庫的準確性可能較低——在此情況下，分別分析個別服務目錄。

**Q：我可以編輯生成的 SDD 文件嗎？**
A：當然可以。所有輸出檔案都是純 Markdown（`.md`）。用任何文字編輯器、VS Code、Notion 或 Obsidian 開啟並自由編輯。用 `[x]` 勾選項目、用 `[ ]` 取消勾選、在項目後新增註解。

**Q：多久應執行分析一次？**
A：最少：各版本發布前。理想情況：每 1–2 衝刺。分析耗時 30–120 秒，所以頻繁執行成本不高。

**Q：自動 git 提交究竟做什麼？**
A：在 git 存放庫上執行分析 3 次後，工具會暫存所有變更並以分析結果摘要建立提交。這實作 SDD 需求 M5.1.3。如果你不想要這功能可以安全地忽視——只有在有未提交變更時才會提交。

**Q：我可以將此工具用於任何程式設計語言嗎？**
A：第二部分（分析）可以。掃描器偵測並讀取 `.cs`、`.ts`、`.js`、`.py`、`.go`、`.java`、`.kt`、`.rs`、`.rb`、`.php`、`.vue`、`.svelte` 等。第一部分（規劃）與語言無關——適用於任何技術棧。

---

*SDD Checklist 工具 — 由 GitHub Copilot AI 驅動 | 以 C# .NET 10 建置*
