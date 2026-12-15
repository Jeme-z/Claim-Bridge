# ClaimBridge — Enterprise Insurance & Financial Operations Platform

<p align="center">
  <strong>Full-stack Insurance Claims, Document Verification, Case Escalation, Approval Governance, and MIS Reporting platform — engineered with ASP.NET Core 9, SQL Server 2022, and React 19.</strong>
</p>

<p align="center">
  <a href="https://dotnet.microsoft.com/"><img src="https://img.shields.io/badge/.NET-9.0-512BD4?style=for-the-badge&logo=dotnet&logoColor=white" alt=".NET 9" /></a>
  <a href="https://react.dev"><img src="https://img.shields.io/badge/React-19.1-61DAFB?style=for-the-badge&logo=react&logoColor=black" alt="React 19" /></a>
  <a href="https://www.typescriptlang.org"><img src="https://img.shields.io/badge/TypeScript-5.8-3178C6?style=for-the-badge&logo=typescript&logoColor=white" alt="TypeScript" /></a>
  <a href="https://www.microsoft.com/sql-server"><img src="https://img.shields.io/badge/SQL_Server-2022-CC2927?style=for-the-badge&logo=microsoftsqlserver&logoColor=white" alt="SQL Server 2022" /></a>
  <a href="https://tailwindcss.com"><img src="https://img.shields.io/badge/Tailwind_CSS-4.1-38B2AC?style=for-the-badge&logo=tailwind-css&logoColor=white" alt="Tailwind CSS" /></a>
  <a href="https://www.docker.com/"><img src="https://img.shields.io/badge/Docker-Ready-2496ED?style=for-the-badge&logo=docker&logoColor=white" alt="Docker" /></a>
  <a href="https://playwright.dev/"><img src="https://img.shields.io/badge/Playwright-E2E-2EAD33?style=for-the-badge&logo=playwright&logoColor=white" alt="Playwright" /></a>
</p>

---

## 🌟 Overview

**ClaimBridge** simulates the day-to-day back-office operations of a fictional financial & insurance enterprise (**ABC Assurance Services Pvt. Ltd.**). Built as an enterprise **Modular Monolith** rather than generic CRUD screens, it demonstrates real operational workflows across policyholder KYC onboarding, policy management, controlled claim lifecycle state machines, magic-byte document verification, SLA case escalations, managerial payout approvals, immutable audit logs, and SQL-backed MIS exports.

---

## ✨ Key Features

### 🔐 JWT Authentication, Rotating Sessions & RBAC
- **Short-Lived JWT + Refresh Rotation**: In-memory JWT access tokens paired with `HttpOnly` SHA-256 refresh token cookies, automatic reuse-detection revocation, and active session management.
- **CSRF Origin Guard & Rate Limiting**: Origin/Referer verification on cookie endpoints plus fixed-window rate limiting on sensitive auth routes.
- **20+ Granular Permissions**: Policy-based authorization enforced on every ASP.NET Core controller (`users.manage`, `claims.transition`, `claims.approve`, `documents.verify`, `cases.escalate`, `audit.read`, `reports.read`, etc.).

### 📋 Controlled Claim Lifecycle & Financial Precision
- **Server-Enforced State Machine**: Enforces valid transitions (`Draft → Submitted → AwaitingDocuments → UnderReview → VerificationPending → ApprovalPending → Approved / Rejected → Closed`) in [`ClaimLifecycleRules`](backend/src/ClaimBridge.Domain/Enums/ClaimLifecycleRules.cs), logging every change to `ClaimStatusHistory`.
- **Monetary Precision (`decimal(18,2)`)**: Coverage amounts, premiums, claimed figures, and sanctioned payouts use exact SQL Server `decimal(18,2)` columns—never floating-point arithmetic.
- **Optimistic Concurrency (`RowVersion`)**: SQL Server `rowversion` tokens detect simultaneous edits cleanly and return RFC 7807 HTTP `409 Conflict`.

### 🛡️ Secure Document Verification & Object Storage
- **Magic-Byte & Size Validation**: Validates PDF/PNG/JPEG file headers, extensions, and upload size limits before writing to S3-compatible object storage (MinIO locally / AWS S3 / R2).
- **Zero Auto-Verification**: New uploads always enter as `Received`, record SHA-256 checksums, enforce review checklists before `Verified`, support `ReplacementRequired` version chaining, and log every upload/view/download in `DocumentAccessLogs`.

### ⚖️ Case Escalations, Dual-Role Approvals & Customer Support
- **Operational Case Queue**: Tracks priority, due dates, overdue SLA flags, internal notes, employee workload metrics, and dedicated escalations.
- **Accountable Approvals**: Separates claim registration from approval authority (`claims.approve`), requiring mandatory decision reasons and recording payout history.
- **Customer Support Ticketing**: Separates internal staff notes from simulated customer replies with automatic waiting-state reopening and mandatory resolution notes.

### 📊 Real-Time Dashboards, Audit Explorer & MIS Exports
- **SQL-Backed Dashboards**: Management KPIs and Recharts pipeline/throughput visualizations paired with a role-scoped **Employee Workstation** view.
- **Immutable Audit Trails**: EF Core `SaveChanges` interception blocks modifications or deletions on `AuditLogs`, `DocumentAccessLogs`, and `ClaimStatusHistory`.
- **8 Parameterized MIS Reports**: Date/status/search filters, pagination, CSV export (UTF-8 BOM + spreadsheet formula-injection protection), and styled `.xlsx` exports via **ClosedXML**.

---

## 🛠️ Tech Stack

| Category | Technology |
|---|---|
| **Backend API** | [C# / ASP.NET Core 9](https://dotnet.microsoft.com/) (Modular Monolith, FluentValidation, OpenAPI) |
| **ORM & Database** | [Entity Framework Core 9](https://learn.microsoft.com/ef/core/) + [Microsoft SQL Server 2022](https://www.microsoft.com/sql-server) |
| **Identity & Auth** | ASP.NET Core Identity + JWT Bearer + `HttpOnly` Refresh Sessions |
| **Object Storage & Export** | S3-Compatible Storage (`AWSSDK.S3` / MinIO) + `ClosedXML 0.104.2` |
| **Frontend SPA** | [React 19.1](https://react.dev/) + [TypeScript 5.8](https://www.typescriptlang.org/) + [Vite 7](https://vitejs.dev/) |
| **UI, State & Charts** | [Tailwind CSS 4.1](https://tailwindcss.com/), shadcn/ui, TanStack Query, React Hook Form, Zod, Recharts |
| **Infra & CI/CD** | Multi-stage Dockerfiles, Nginx Reverse Proxy, Docker Compose, GitHub Actions CI & Release |
| **Testing** | xUnit, `WebApplicationFactory` (SQL Server), Vitest, React Testing Library, [Playwright](https://playwright.dev/) |

---

## 📂 Project Structure

```text
Claim-Bridge/
├── .github/workflows/
│   ├── ci.yml                           # SQL Server CI, Vitest, Production Build & Docker Verification
│   └── release.yml                      # Controlled release pipeline + GHCR push + EF migration bundle
├── backend/
│   ├── ClaimBridge.sln
│   ├── Dockerfile                       # Non-root multi-stage ASP.NET Core 9 container
│   ├── src/
│   │   ├── ClaimBridge.Domain/          # Entities, enums, RBAC permissions, lifecycle rules
│   │   ├── ClaimBridge.Application/     # Service contracts, DTOs, FluentValidation validators
│   │   ├── ClaimBridge.Infrastructure/  # EF Core, SQL migrations, Identity, S3, ClosedXML, Seeders
│   │   └── ClaimBridge.Api/             # 16 REST controllers, JWT auth, security headers, ProblemDetails
│   └── tests/
│       ├── ClaimBridge.UnitTests/       # Domain, auth, validation, and export unit tests (40 passing)
│       └── ClaimBridge.IntegrationTests/# End-to-end WebApplicationFactory + SQL Server tests (18 passing)
├── frontend/
│   ├── Dockerfile                       # Multi-stage Vite + Nginx 1.27 SPA container
│   ├── playwright.config.ts             # Headless Chromium E2E test configuration
│   ├── e2e/                             # Playwright browser workflow specs
│   └── src/
│       ├── components/                  # AppShell navigation, shared DataTable, ErrorBoundary, UI kit
│       └── features/                    # auth, reporting, claims, documents, cases, approvals, support, audit, admin
├── infrastructure/
│   ├── docker-compose.yml               # Local SQL Server 2022 + MinIO S3 storage
│   ├── docker-compose.staging.yml       # Full containerized staging verification stack
│   └── nginx/                           # SPA routing, TLS termination, and gateway proxy configs
├── .env.example                         # Local development environment template
├── .env.production.example              # Secret-free cloud production environment template
└── start-local.sh                       # One-command local startup script (Docker + EF + API + Vite)
```

---

## 🚀 Getting Started

### Prerequisites
- **[.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0)** & `dotnet-ef` CLI tool
- **[Node.js](https://nodejs.org/) v22+** & `npm`
- **[Docker](https://www.docker.com/)** & Docker Compose (for SQL Server 2022 & MinIO)

### 1. Clone the Repository
```bash
git clone https://github.com/Jeme-z/Claim-Bridge.git
cd Claim-Bridge
```

### 2. Configure Environment Variables
```bash
cp .env.example .env
# Edit .env to set MSSQL_SA_PASSWORD, Jwt__Secret (32+ chars),
# MinIO credentials, Seed__Enabled=true, and Seed__DemoPassword
```

### 3. Launch Everything with One Command
```bash
./start-local.sh
```

Or run the services individually:
```bash
# 1. Start SQL Server & MinIO containers
docker compose --env-file .env -f infrastructure/docker-compose.yml up -d --wait

# 2. Apply EF Core migrations & start ASP.NET Core API (http://localhost:5050)
set -a && source .env && set +a
dotnet ef database update --project backend/src/ClaimBridge.Infrastructure --startup-project backend/src/ClaimBridge.Api
dotnet run --project backend/src/ClaimBridge.Api &

# 3. Start Vite React frontend (http://localhost:5173)
cd frontend && npm install && npm run dev
```

---

## 👥 Fictional Demo Accounts (`Seed__Enabled=true`)

When `Seed__Enabled=true` and `Seed__DemoPassword` are configured in `.env`, ClaimBridge idempotently seeds **8 demo employee roles**, **6 fictional policyholders**, **7 policies** (`Motor`, `Health`, `Property`, `Travel`), **7 multi-stage claims**, sample PDF verification documents, escalated cases, approvals, support tickets, and audit records:

| Code | Employee | Corporate Email | Assigned Role |
|---|---|---|---|
| `EMP-1001` | Arjun Mehta | `admin@abcassurance.local` | System Administrator |
| `EMP-1002` | Priya Nair | `manager@abcassurance.local` | Operations Manager |
| `EMP-1003` | Siddharth Rao | `claims@abcassurance.local` | Insurance Claims Executive |
| `EMP-1004` | Ananya Deshmukh | `docs@abcassurance.local` | Documentation Executive |
| `EMP-1005` | Vikram Joshi | `kyc@abcassurance.local` | KYC Operations Executive |
| `EMP-1006` | Neha Kapoor | `backoffice@abcassurance.local` | Back Office Executive |
| `EMP-1007` | Karthik Iyer | `finance@abcassurance.local` | Financial Operations Analyst |
| `EMP-1008` | Meera Krishnan | `support@abcassurance.local` | Customer Service Associate |

---

## 🧪 Available Scripts & Verification

| Command | Description |
|---|---|
| `./start-local.sh` | Starts SQL Server, MinIO, EF migrations, ASP.NET Core API (`:5050`), and Vite (`:5173`) |
| `dotnet test backend/tests/ClaimBridge.UnitTests/ClaimBridge.UnitTests.csproj` | Runs **40** xUnit unit tests across domain, auth, files, and MIS exports |
| `dotnet test backend/tests/ClaimBridge.IntegrationTests/ClaimBridge.IntegrationTests.csproj` | Runs **18** `WebApplicationFactory` integration tests against live SQL Server |
| `cd frontend && npm run typecheck` | Runs strict TypeScript checks (`tsc -b --noEmit`) |
| `cd frontend && npm run build` | Builds vendor-chunked production SPA bundle (`dist/`) |
| `cd frontend && npm test` | Runs **21** Vitest & React Testing Library component tests across 11 suites |
| `cd frontend && npm run test:e2e` | Runs Playwright headless Chromium E2E tests against live API + Vite + SQL Server |

---

## ⚙️ Security & Architectural Controls

- **Zero Secrets in Source Control**: `.env` and `appsettings.Production.json` remain gitignored; configuration flows strictly from environment variables / secret stores.
- **HTTP Security Headers & Correlation**: Custom middleware attaches `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy`, `Permissions-Policy`, and `X-Correlation-Id` across API responses.
- **Reverse-Proxy Ready**: `ForwardedHeadersMiddleware` (`X-Forwarded-For`, `X-Forwarded-Proto`) + HSTS and configurable startup migration flags support managed cloud containers behind Nginx or cloud ALBs.

---

## 📬 Contact & Connect

- **Name**: Jeme (Jenish Logesh)
- **Email**: [jenishlogesh@gmail.com](mailto:jenishlogesh@gmail.com)
- **LinkedIn**: [linkedin.com/in/jenish-m-b225171a9](https://linkedin.com/in/jenish-m-b225171a9)
- **Location**: From India

---

## 📄 License

Licensed under the **MIT License** — see [`LICENSE`](LICENSE) for details.
