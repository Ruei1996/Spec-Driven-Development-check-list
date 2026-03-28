# SDD Checklist — Spec-Driven Development
> Project: **Spec-Driven-Development-check-list**
> Description: 
> Generated: 2026-03-28 16:14 UTC
> Version: 1.0.0
> Coverage: 1/203 (0.5%)

---

## 模組一：CRUD 功能設計

### 1.1 基本 CRUD

- [ ] **M1.1.1** The system shall implement **Create** operations with full input validation before persisting data to the database.
- [ ] **M1.1.2** The system shall implement **Read** operations with pagination (cursor-based / offset-based) and configurable page size.
- [ ] **M1.1.3** The system shall implement **Update** operations supporting both full-replace (PUT) and partial-update (PATCH) semantics.
- [ ] **M1.1.4** The system shall implement **Delete** operations with soft-delete (logical deletion) as the default strategy, retaining a `deleted_at` timestamp.
- [ ] **M1.1.5** WHEN a resource is created, the system shall return the full created resource with HTTP 201 and a `Location` header.
- [ ] **M1.1.6** IF a requested resource does not exist, THEN the system shall return HTTP 404 with a structured error body.
- [ ] **M1.1.7** IF input validation fails, THEN the system shall return HTTP 422 with field-level error details.

### 1.2 進階 CRUD

- [ ] **M1.2.1** The system shall support **bulk create** with atomic transaction semantics (all succeed or all roll back).
- [ ] **M1.2.2** The system shall support **bulk update** and **bulk delete** with partial-failure reporting.
- [ ] **M1.2.3** The system shall implement **optimistic concurrency control** using `ETag` / `version` fields to prevent lost-update conflicts.
- [ ] **M1.2.4** WHEN a concurrent write conflict is detected, the system shall return HTTP 409 Conflict with the current resource state.
- [ ] **M1.2.5** The system shall support **full-text search** with relevance ranking on designated text fields.
- [ ] **M1.2.6** The system shall support **advanced filtering** (multi-field, multi-operator: eq / ne / gt / lt / in / like) on list endpoints.
- [ ] **M1.2.7** The system shall support **multi-level sorting** on list endpoints.
- [ ] **M1.2.8** The system shall provide **field projection** (sparse fieldsets) to reduce response payload size.
- [ ] **M1.2.9** The system shall implement **cursor-based pagination** to ensure stable result ordering under concurrent mutations.
- [ ] **M1.2.10** WHILE a long-running write operation is executing, the system shall provide a status-polling endpoint to track progress.

## 模組二：身份驗證與授權

### 2.1 使用者註冊

- [ ] **M2.1.1** The system shall validate email address format and uniqueness before completing registration.
- [ ] **M2.1.2** The system shall enforce password policy: minimum 12 characters, mixed case, digits, and special characters.
- [ ] **M2.1.3** The system shall hash passwords using **bcrypt** (cost ≥ 12) or **Argon2id** before storage.
- [ ] **M2.1.4** WHEN a new user registers, the system shall send an email-verification link valid for 24 hours.
- [ ] **M2.1.5** IF an unverified account attempts login, THEN the system shall block access and prompt for verification.
- [ ] **M2.1.6** The system shall implement **CAPTCHA** or proof-of-work on the registration endpoint to mitigate bot registration.
- [ ] **M2.1.7** The system shall rate-limit registration attempts per IP (max 10 per 30 minutes).

### 2.2 登入

- [ ] **M2.2.1** The system shall issue short-lived **JWT access tokens** (TTL ≤ 15 minutes) and long-lived **refresh tokens** (TTL ≤ 7 days) upon successful login.
- [ ] **M2.2.2** The system shall rotate refresh tokens on each use (refresh token rotation).
- [ ] **M2.2.3** WHEN a refresh token is reused after rotation, the system shall immediately revoke the entire token family and force re-authentication.
- [ ] **M2.2.4** The system shall support **Multi-Factor Authentication (MFA/2FA)** via TOTP (RFC 6238, e.g., Google Authenticator) or SMS OTP.
- [ ] **M2.2.5** The system shall implement **OAuth 2.0 / OpenID Connect** third-party login (e.g., Google, GitHub).
- [ ] **M2.2.6** IF login fails 5 consecutive times, THEN the system shall enforce a progressive lockout (exponential back-off: 1 min → 5 min → 30 min → account lock).
- [ ] **M2.2.7** The system shall log every login attempt with IP, User-Agent, timestamp, and result.
- [ ] **M2.2.8** The system shall detect **suspicious login** (new device / geo-anomaly) and trigger a notification to the account owner.
- [ ] **M2.2.9** WHEN a user logs out, the system shall immediately revoke the associated refresh token.
- [ ] **M2.2.10** The system shall implement **session management** with a maximum of N concurrent sessions per user (configurable).

### 2.3 授權（Authorization）

- [ ] **M2.3.1** The system shall implement **Role-Based Access Control (RBAC)** with at least three roles: Admin / Member / Guest.
- [ ] **M2.3.2** The system shall enforce **Attribute-Based Access Control (ABAC)** for resource-level permissions (e.g., only resource owner may edit).
- [ ] **M2.3.3** WHILE a user's session token is valid, the system shall enforce permission checks on every protected API endpoint.
- [ ] **M2.3.4** The system shall implement **API rate limiting** per authenticated user (e.g., 100 requests/min) and per IP for unauthenticated requests.

### 2.4 密碼管理

- [ ] **M2.4.1** WHEN a user requests a password reset, the system shall send a one-time reset link (valid ≤ 30 min, single-use, HMAC-signed).
- [ ] **M2.4.2** IF a reset link is used, THEN the system shall immediately invalidate all active sessions for that user.
- [ ] **M2.4.3** The system shall maintain a password history of the last 5 hashes to prevent reuse.

## 模組三：UI / UX 最佳實踐

### 3.1 明亮 / 黑暗模式

- [ ] **M3.1.1** The system shall default the colour scheme to the OS/browser `prefers-color-scheme` media query value.
- [ ] **M3.1.2** WHEN a user manually toggles the theme, the system shall persist the preference to `localStorage` and apply it on subsequent visits.
- [ ] **M3.1.3** The system shall implement theme switching without any full-page reload (CSS custom property swap).
- [ ] **M3.1.4** The system shall provide **smooth transition animations** (≤ 200ms) when switching between light and dark modes.

### 3.2 個人資料設定

- [ ] **M3.2.1** The system shall allow users to update display name, avatar, bio, and notification preferences from a dedicated profile settings page.
- [ ] **M3.2.2** WHEN a user uploads an avatar, the system shall resize, compress, and convert the image to WebP format server-side.
- [ ] **M3.2.3** The system shall provide a **danger zone** section for account deletion with a confirmation step (type username to confirm).
- [ ] **M3.2.4** WHEN a user changes their email address, the system shall re-trigger email verification for the new address.

### 3.3 RWD / 響應式設計

- [ ] **M3.3.1** The system shall implement responsive layouts using a **mobile-first** approach with breakpoints at 480px / 768px / 1024px / 1280px / 1536px.
- [ ] **M3.3.2** The system shall render all interactive controls (buttons, inputs, dropdowns) with a minimum touch target size of 44×44 px on mobile.
- [ ] **M3.3.3** The system shall implement a **hamburger / bottom-tab navigation** pattern on viewports narrower than 768px.
- [ ] **M3.3.4** WHILE the viewport width is below 768px, the system shall collapse data tables into card-based list views.
- [ ] **M3.3.5** The system shall achieve a Lighthouse Performance score ≥ 90 on both mobile and desktop.

### 3.4 使用者體驗細節

- [ ] **M3.4.1** The system shall display **skeleton screens** during initial data loading instead of blank states.
- [ ] **M3.4.2** The system shall provide **optimistic UI updates** for common mutations, reverting on failure.
- [ ] **M3.4.3** IF an asynchronous operation fails, THEN the system shall display a non-blocking toast notification with a retry action.
- [ ] **M3.4.4** The system shall implement **keyboard navigation** and focus management conforming to WCAG 2.1 AA.
- [ ] **M3.4.5** The system shall provide meaningful empty states with guidance text and a call-to-action.
- [ ] **M3.4.6** The system shall implement **infinite scroll** or paginated navigation consistently throughout the application.

## 模組四：資料視覺化

### 4.1 圖表功能

- [ ] **M4.1.1** The system shall render interactive charts (line, bar, pie, area, scatter) using a maintained charting library (e.g., Recharts, Chart.js, ECharts).
- [ ] **M4.1.2** WHEN data is loading, the system shall show animated placeholder charts to maintain layout stability.
- [ ] **M4.1.3** The system shall support **drill-down interactions**: clicking a chart segment navigates to the corresponding detail view.
- [ ] **M4.1.4** The system shall support **cross-chart filtering**: selecting a dimension in one chart filters all related charts on the page.
- [ ] **M4.1.5** The system shall implement **real-time data streaming** for live dashboards using WebSocket or SSE.

### 4.2 控制與匯出

- [ ] **M4.2.1** The system shall provide a **date-range picker** to control the time window of all charts on a dashboard.
- [ ] **M4.2.2** The system shall allow users to **export chart data** as CSV and export chart images as PNG/SVG.
- [ ] **M4.2.3** The system shall ensure all charts are **accessible**: providing alternative text descriptions and keyboard-navigable data points.

### 4.3 統計儀表板

- [ ] **M4.3.1** The system shall dedicate a **Statistics Dashboard** page displaying system-wide KPIs, usage trends, and infrastructure metrics with interactive charts.

## 模組五：版本控制 / CI / CD

### 5.1 Git 版本控制

- [ ] **M5.1.1** The system shall follow **Git Flow** or **Trunk-based Development** branching strategy (defined in CONTRIBUTING.md).
- [ ] **M5.1.2** The system shall enforce **Conventional Commits** message format (`feat:`, `fix:`, `chore:`, `docs:`, etc.).
- [ ] **M5.1.3** WHEN an AI agent completes 3 iterative implementation rounds, the system shall automatically execute `git commit` with a descriptive message summarising the changes.
- [ ] **M5.1.4** The system shall protect the `main` / `production` branch: no direct push, require PR review and CI pass.
- [ ] **M5.1.5** The system shall use **semantic versioning (SemVer)** and auto-generate CHANGELOG.md via `conventional-changelog`.

### 5.2 CI Pipeline

- [ ] **M5.2.1** WHEN a pull request is opened, the CI system shall automatically run: lint → type-check → unit tests → integration tests → security scan.
- [ ] **M5.2.2** The CI system shall enforce **code coverage threshold ≥ 80%**; build fails if below.
- [ ] **M5.2.3** The CI system shall run **SAST (Static Application Security Testing)** on every PR (e.g., Semgrep, CodeQL).
- [ ] **M5.2.4** The CI system shall run **dependency vulnerability scanning** (e.g., `npm audit`, `trivy`, Snyk) on every build.
- [ ] **M5.2.5** The CI system shall enforce **auto-formatting** (Prettier / gofmt / black) and fail the build if unformatted code is pushed.
- [ ] **M5.2.6** The CI system shall enforce **linting** (ESLint / golangci-lint / flake8) with zero errors allowed.
- [ ] **M5.2.7** The CI system shall generate and publish a **test coverage report** as a PR comment.

### 5.3 CD Pipeline

- [ ] **M5.3.1** WHEN a PR is merged to `main`, the CD system shall automatically deploy to the **staging environment**.
- [ ] **M5.3.2** WHEN a version tag is pushed, the CD system shall automatically deploy to the **production environment** after human approval.
- [ ] **M5.3.3** The CD system shall implement **blue-green** or **canary deployment** to eliminate downtime during releases.
- [ ] **M5.3.4** IF a deployment health check fails, THEN the CD system shall automatically roll back to the previous stable version.
- [ ] **M5.3.5** The CD system shall send deployment notifications (success / failure) to a designated Slack / webhook endpoint.

## 模組六：測試策略

### 6.1 單元測試

- [ ] **M6.1.1** The system shall achieve **unit test coverage ≥ 100%** for all business logic, utility functions, and service layers.
- [ ] **M6.1.2** Each unit test shall follow the **AAA pattern** (Arrange / Act / Assert) with no external dependencies (all mocked).
- [ ] **M6.1.3** The system shall include unit tests for all **boundary conditions**, **error paths**, and **edge cases**.

### 6.2 整合測試

- [ ] **M6.2.1** The system shall include integration tests covering every **API endpoint** (happy path + error paths).
- [ ] **M6.2.2** The system shall include integration tests for **database layer**: CRUD operations, transactions, and constraint violations.
- [ ] **M6.2.3** The system shall include integration tests for **authentication flows**: registration, login, token refresh, logout, MFA.
- [ ] **M6.2.4** The system shall include integration tests for **third-party integrations**: payment gateway, external APIs (using contract tests).

### 6.3 E2E 測試

- [ ] **M6.3.1** WHERE a browser-based UI exists, the system shall implement E2E tests (e.g., Playwright / Cypress) covering critical user journeys.
- [ ] **M6.3.2** E2E tests shall include: registration → login → profile update → core feature → logout flow.

### 6.4 效能與負載測試

- [ ] **M6.4.1** The system shall include **load tests** (e.g., k6 / Locust) simulating 100,000 concurrent users for core API endpoints.
- [ ] **M6.4.2** WHEN a load test is executed, the system shall report: p50 / p95 / p99 latencies, error rate, and throughput (RPS).
- [ ] **M6.4.3** The system shall define **SLO targets**: p99 latency ≤ 500ms, error rate ≤ 0.1% under peak load.

### 6.5 測試執行與監控

- [ ] **M6.5.1** WHEN any test suite is executed, the system shall display real-time system metrics alongside test results: CPU usage (%), memory usage (%), disk I/O, and network throughput.
- [ ] **M6.5.2** The system shall generate a consolidated test report in HTML and JUnit XML formats after each test run.
- [ ] **M6.5.3** The README shall contain a complete section describing: how to run each test type, how to interpret results, and how to validate test coverage.

## 模組七：程式碼品質與文件

### 7.1 程式碼註解

- [ ] **M7.1.1** The system shall include **function-level documentation comments** (JSDoc / GoDoc / docstring) for all public functions and methods.
- [ ] **M7.1.2** The system shall include **inline comments** for all complex or non-obvious logic blocks.
- [ ] **M7.1.3** All TODO / FIXME comments shall include: author, date, and linked issue number.

### 7.2 專案文件

- [ ] **M7.2.1** The system shall provide a `README.md` containing: project overview, architecture diagram, prerequisites, installation steps, environment variable reference, development workflow, test instructions, deployment guide, and troubleshooting.
- [ ] **M7.2.2** The system shall provide an `ARCHITECTURE.md` describing the system design, component interactions, and data flow.
- [ ] **M7.2.3** The system shall provide an `API.md` or OpenAPI (Swagger) specification covering all endpoints.
- [ ] **M7.2.4** The system shall provide a `CONTRIBUTING.md` with branching strategy, commit conventions, and PR process.
- [ ] **M7.2.5** The system shall maintain a `CHANGELOG.md` auto-generated from Conventional Commits on each release.
- [ ] **M7.2.6** The system shall document all third-party packages with: name, version, purpose, licence, and relevant commands (install / update / audit).

## 模組八：安全性（OWASP Top 10 / CWE / CVE）

### 8.1 當前年度的 OWASP Top 10 防護

- [ ] **M8.1.1** **A01 - Broken Access Control**: The system shall enforce server-side authorisation on every request; the client must never be trusted as the sole authority.
- [ ] **M8.1.2** **A02 - Cryptographic Failures**: The system shall encrypt all sensitive data at rest (AES-256) and in transit (TLS 1.2+); no sensitive data in logs or URLs.
- [ ] **M8.1.3** **A03 - Injection**: The system shall use parameterised queries / prepared statements for all database interactions; never interpolate user input into SQL/NoSQL/LDAP/OS commands.
- [ ] **M8.1.4** **A04 - Insecure Design**: The system shall implement threat modelling (STRIDE) and define security requirements before implementation.
- [ ] **M8.1.5** **A05 - Security Misconfiguration**: The system shall disable all debug endpoints, unused ports, and default credentials in all environments.
- [ ] **M8.1.6** **A06 - Vulnerable Components**: The system shall run automated dependency vulnerability scanning on every CI build and block deployment if critical CVEs are found.
- [ ] **M8.1.7** **A07 - Identification and Authentication Failures**: (See M2.1 ~ M2.4 — full MFA, token rotation, lockout policies.)
- [ ] **M8.1.8** **A08 - Software and Data Integrity Failures**: The system shall verify integrity of CI/CD pipeline artifacts; use signed commits and verified dependency checksums.
- [ ] **M8.1.9** **A09 - Security Logging and Monitoring Failures**: The system shall log all security-relevant events (auth failures, privilege escalation, anomalous access) and alert within 60 seconds of detecting anomalous patterns.
- [ ] **M8.1.10** **A10 - SSRF**: The system shall validate and whitelist all server-side URL fetch targets; block internal IP ranges.

### 8.2 額外防護措施

- [ ] **M8.2.1** The system shall set security HTTP headers on all responses: `Strict-Transport-Security`, `Content-Security-Policy`, `X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy`, `Permissions-Policy`.
- [ ] **M8.2.2** The system shall implement **CSRF protection** (SameSite cookies + Double-Submit Cookie pattern) for all state-changing operations.
- [ ] **M8.2.3** The system shall sanitise and validate all user-supplied input on the server side before processing (allowlist approach preferred).
- [ ] **M8.2.4** The system shall implement **output encoding** to prevent XSS on all rendered HTML/JSON responses.
- [ ] **M8.2.5** IF a file upload feature is present, THEN the system shall validate MIME type, file extension, file size, and scan for malware before storing.
- [ ] **M8.2.6** The system shall implement **secrets management** (e.g., HashiCorp Vault, AWS Secrets Manager) and never commit credentials to version control.
- [ ] **M8.2.7** The system shall conduct **penetration testing** at least once per major release cycle.

## 模組九：效能 / 高併發 / 擴容

### 9.1 高併發支援（10萬+ TPS）

- [ ] **M9.1.1** The system shall implement a **connection pool** for database connections (configurable min/max pool size).
- [ ] **M9.1.2** The system shall implement **multi-layer caching**: in-process cache (LRU) → distributed cache (Redis) → CDN for static assets.
- [ ] **M9.1.3** The system shall implement a **message queue** (e.g., Kafka / RabbitMQ / SQS) to decouple high-volume write operations from the request lifecycle.
- [ ] **M9.1.4** The system shall implement **read replicas** for read-heavy workloads and **write-ahead log (WAL) streaming** for replication.
- [ ] **M9.1.5** The system shall implement **database sharding** or **horizontal partitioning** strategy for tables projected to exceed 100M rows.
- [ ] **M9.1.6** WHILE the system is under sustained load > 80% CPU, the system shall trigger auto-scaling to add compute capacity within 60 seconds.
- [ ] **M9.1.7** The system shall implement **backpressure mechanisms** (queue depth limits, circuit breakers) to prevent cascading failures under overload.

### 9.2 動態擴容

- [ ] **M9.2.1** The system shall deploy on a container orchestration platform (Kubernetes / ECS) supporting **Horizontal Pod Autoscaler (HPA)**.
- [ ] **M9.2.2** The system shall define resource **requests and limits** for every service container to ensure QoS.
- [ ] **M9.2.3** The system shall implement **health check endpoints** (`/health/live` and `/health/ready`) for liveness and readiness probes.
- [ ] **M9.2.4** WHEN a service instance fails a readiness probe, the system shall remove it from the load balancer immediately without dropping in-flight requests.

### 9.3 容錯機制

- [ ] **M9.3.1** The system shall implement **Circuit Breaker** (e.g., Resilience4j / go-resilience) on all external service calls with configurable failure thresholds.
- [ ] **M9.3.2** The system shall implement **retry with exponential back-off and jitter** for transient failures.
- [ ] **M9.3.3** WHEN a network connection is interrupted and later restored, the system shall automatically reconnect and resume operation without crashing or requiring manual restart.
- [ ] **M9.3.4** IF a downstream dependency is unavailable, THEN the system shall serve a **degraded response** (cached data or a graceful fallback) rather than returning an error.
- [ ] **M9.3.5** The system shall implement **timeout budgets** on all outbound calls (database, HTTP, cache) to prevent resource exhaustion.

## 模組十：資料庫與雲端整合

### 10.1 資料庫

- [ ] **M10.1.1** The system shall support **on-premises** databases (PostgreSQL, MySQL, MongoDB) via configurable DSN environment variables.
- [ ] **M10.1.2** The system shall support cloud-managed databases: **AWS RDS / Aurora**, **GCP Cloud SQL**, **Azure Database for PostgreSQL/MySQL**.
- [ ] **M10.1.3** The system shall run **database migration scripts** (e.g., Flyway / golang-migrate / Alembic) automatically on startup, with rollback capability.
- [ ] **M10.1.4** WHEN opening a database connection, the system shall use a connection pool and close connections via deferred calls or context cancellation.
- [ ] **M10.1.5** WHEN opening any file or resource, the system shall guarantee closure via `defer` / `finally` / `with` / `using` patterns regardless of error paths.

### 10.2 備份 / 異地備援

- [ ] **M10.2.1** The system shall perform **scheduled automated backups** of all databases (daily full backup + hourly incremental) with configurable retention (default 30 days).
- [ ] **M10.2.2** The system shall implement **cross-region replication** for all primary databases (RPO ≤ 1 hour, RTO ≤ 4 hours).
- [ ] **M10.2.3** WHEN a backup completes, the system shall verify integrity by performing a test restore to an isolated environment.
- [ ] **M10.2.4** The system shall implement a **disaster recovery runbook** and conduct DR drills at least quarterly.
- [ ] **M10.2.5** The system shall implement **geo-redundant object storage** (e.g., S3 Cross-Region Replication) for all uploaded assets.

## 模組十一：金流整合

### 11.1 基本串接

- [ ] **M11.1.1** The system shall integrate with at least one payment gateway (e.g., Stripe, Braintree, TapPay, ECPay) via their official SDK.
- [ ] **M11.1.2** The system shall achieve **PCI DSS compliance** by never storing raw card data; use tokenisation provided by the payment gateway.
- [ ] **M11.1.3** WHEN a payment transaction is initiated, the system shall use **idempotency keys** to prevent duplicate charges.
- [ ] **M11.1.4** IF a payment fails, THEN the system shall return a user-friendly error message and log the gateway error code for debugging.

### 11.2 安全與審計

- [ ] **M11.2.1** The system shall implement **webhook signature verification** for all payment gateway callbacks.
- [ ] **M11.2.2** The system shall maintain a complete, immutable **transaction audit log** (amount, currency, status, timestamps, gateway reference ID).
- [ ] **M11.2.3** The system shall support **refund** and **partial refund** operations with corresponding audit trail entries.

## 模組十二：可觀測性 / 日誌 / 監控

### 12.1 日誌（Logging）

- [ ] **M12.1.1** The system shall emit **structured logs in JSON format** including: timestamp, log level, service name, trace ID, span ID, and message.
- [ ] **M12.1.2** The system shall implement **centralised log aggregation** (e.g., ELK Stack, Grafana Loki, Datadog, Google Cloud Logging).
- [ ] **M12.1.3** The system shall apply log levels: `DEBUG` / `INFO` / `WARN` / `ERROR` / `FATAL`; production environments shall default to `INFO` or higher.
- [ ] **M12.1.4** The system shall implement **distributed tracing** (OpenTelemetry) to correlate requests across all microservices.
- [ ] **M12.1.5** IF an error occurs, THEN the system shall include the full stack trace, correlation ID, and relevant request context in the log entry.

### 12.2 監控與告警

- [ ] **M12.2.1** The system shall expose **Prometheus-compatible metrics** from every service (request count, error rate, latency histograms, saturation).
- [ ] **M12.2.2** The system shall provide **pre-built Grafana dashboards** for: service health, API performance, database performance, cache hit rate, and queue depth.
- [ ] **M12.2.3** The system shall define **alerting rules** for: error rate > 1%, p99 latency > 1s, CPU > 90%, memory > 85%, disk > 80%.
- [ ] **M12.2.4** WHEN any alert fires, the system shall notify the on-call channel via PagerDuty / Slack / email within 60 seconds.
- [ ] **M12.2.5** The system shall implement **Synthetic Monitoring** (uptime checks) from at least 3 geographic regions.
- [ ] **M12.2.6** WHEN any test suite runs, the system shall record and display machine metrics: CPU (%), memory (%), disk (%), and network I/O alongside test results.

## 模組十三：環境變數與組態管理

### 13.1 組態設計

- [x] **M13.1.1** The system shall load all runtime configuration from **environment variables** following the 12-Factor App methodology.
- [ ] **M13.1.2** The system shall provide a `.env.example` file documenting every required and optional environment variable with type, default value, and description.
- [ ] **M13.1.3** The system shall validate all required environment variables at startup and **fail fast** with a clear error message if any are missing or malformed.
- [ ] **M13.1.4** IF the application starts with invalid configuration, THEN the system shall log a human-readable error listing every invalid variable and terminate with a non-zero exit code.

### 13.2 機敏資訊保護

- [ ] **M13.2.1** The system shall never commit `.env` files containing real secrets to version control; `.env` must be listed in `.gitignore`.
- [ ] **M13.2.2** The system shall use **secrets management** (Vault / AWS SSM Parameter Store / GCP Secret Manager) for production credentials.

## 模組十四：第三方套件版本管理

### 14.1 版本鎖定

- [ ] **M14.1.1** The system shall pin all direct and transitive dependency versions using a lock file (`package-lock.json` / `yarn.lock` / `go.sum` / `requirements.txt`).
- [ ] **M14.1.2** The system shall configure **Dependabot** or **Renovate** to open automated PRs for dependency updates weekly.
- [ ] **M14.1.3** WHEN a dependency update introduces a breaking change, the system CI shall catch it before it reaches main.

### 14.2 安全與文件

- [ ] **M14.2.1** The system shall document all third-party packages with: name, version, purpose, licence, and relevant CLI commands in the README.
- [ ] **M14.2.2** The system shall avoid packages with known security vulnerabilities (CVSS score ≥ 7.0) unless a mitigating control is documented.

## 模組十五：防呆 / 容錯機制

### 15.1 輸入防護

- [ ] **M15.1.1** The system shall validate all user inputs at the **API boundary** using schema validation (e.g., Zod, Joi, class-validator, go-validator).
- [ ] **M15.1.2** The system shall implement **idempotent API design** for all write operations to safely handle duplicate requests.
- [ ] **M15.1.3** IF an unhandled exception occurs, THEN the system shall catch it at the global error handler, log it with context, and return a sanitised error response (never expose stack traces to clients in production).

### 15.2 系統穩定性

- [ ] **M15.2.1** The system shall implement **dead-letter queues (DLQ)** for all message queue consumers to capture and retain unprocessable messages.
- [ ] **M15.2.2** The system shall implement **graceful shutdown**: upon receiving SIGTERM, the process shall stop accepting new requests, drain in-flight requests within 30 seconds, then exit cleanly.
- [ ] **M15.2.3** The system shall validate every external API response schema before consuming it; IF the schema is invalid, THEN the system shall alert and fall back gracefully.

## 模組十六：進度視覺化

### 16.1 前端互動

- [ ] **M16.1.1** The system shall display a **progress bar or stepper component** for any multi-step workflow (e.g., onboarding, checkout, file upload).
- [ ] **M16.1.2** WHEN a long-running background task is in progress, the system shall provide a real-time progress indicator via WebSocket or Server-Sent Events (SSE).
- [ ] **M16.1.3** The system shall display **percentage completion and estimated time remaining** for file uploads and bulk operations.

### 16.2 後台任務

- [ ] **M16.2.1** WHERE batch processing is available, the system shall show a **job queue dashboard** with position, progress, and status for each job.

## 模組十七：程式碼效能

### 17.1 演算法與查詢

- [ ] **M17.1.1** The system shall use the **optimal time complexity** algorithm for every data processing function (documented with Big-O notation in comments).
- [ ] **M17.1.2** The system shall avoid **N+1 query problems** by using eager loading / DataLoader / query batching patterns.
- [ ] **M17.1.3** WHEN a database query accesses a column used in WHERE / JOIN / ORDER BY clauses, the system shall define the appropriate index.

### 17.2 前端效能

- [ ] **M17.2.1** The system shall profile application performance using APM tooling (e.g., Pyroscope, pprof, Clinic.js) in staging before each major release.
- [ ] **M17.2.2** The system shall implement **lazy loading** and **code splitting** for frontend bundles to minimise initial load time.

## 模組十八：專案架構規劃

### 18.1 架構設計

- [ ] **M18.1.1** The system shall follow a well-defined architectural pattern: **Clean Architecture**, **Hexagonal Architecture**, or **DDD** (documented in ARCHITECTURE.md).
- [ ] **M18.1.2** The system shall decompose features into independent, loosely coupled modules following the **Single Responsibility Principle**.
- [ ] **M18.1.3** The system shall define clear **interface contracts** (interfaces / ports) between layers to enable independent testing and future replacement.

### 18.2 擴充性設計

- [ ] **M18.2.1** The system shall implement a **feature flag / toggle system** to enable or disable features without redeployment.
- [ ] **M18.2.2** The system shall provide a **modular plugin architecture** for third-party integrations so new integrations can be added without modifying core business logic.
- [ ] **M18.2.3** The system shall design all database schemas and API contracts to be **backward compatible** across minor versions.

