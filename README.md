# ClaimBridge — Insurance Claims & Financial Operations Platform

**ClaimBridge** is a full-stack enterprise **Insurance Claims & Financial Services Operations Management Platform** built around a fictional demonstration company, **ABC Assurance Services Pvt. Ltd.**

It demonstrates real-world back-office operational workflows across customer KYC, policy issuance, controlled claim state transitions, magic-byte document verification, SLA-tracked case escalations, managerial approval workflows, customer support ticketing, immutable operational audit logging, and SQL-backed MIS reporting with CSV and Excel exports.

---

## Technology Stack

- **Frontend:** React 19, TypeScript, Vite, Tailwind CSS, shadcn/ui components, Lucide React, React Router, TanStack Query, React Hook Form, Zod, Recharts
- **Backend:** C#, ASP.NET Core 9 Web API (Modular Monolith), Entity Framework Core 9, ASP.NET Core Identity, JWT Bearer + Rotating Refresh Cookies, FluentValidation, ClosedXML (`0.104.2`)
- **Database & Storage:** Microsoft SQL Server 2022 (`decimal(18,2)` financial precision, `rowversion` concurrency), S3-compatible object storage (MinIO locally / AWS S3 / R2)
- **Infrastructure & CI/CD:** Multi-stage Dockerfiles, Nginx reverse proxy & TLS template, Docker Compose, GitHub Actions CI & controlled release pipelines
- **Testing:** xUnit (`40` unit tests), ASP.NET Core `WebApplicationFactory` SQL Server integration suite (`18` tests), Vitest + React Testing Library (`21` tests), Playwright Chromium E2E suite

---

## Repository Structure

```text
├── backend/
│   ├── ClaimBridge.sln
│   ├── Dockerfile
│   ├── src/
│   │   ├── ClaimBridge.Domain/          # Entities, enums, RBAC permissions, claim state machine
│   │   ├── ClaimBridge.Application/     # Service interfaces, DTOs, FluentValidation validators
│   │   ├── ClaimBridge.Infrastructure/  # EF Core, SQL Server migrations, Identity, S3, ClosedXML, Seeders
│   │   └── ClaimBridge.Api/             # Controllers, JWT auth, security headers, GlobalExceptionHandler
│   └── tests/
│       ├── ClaimBridge.UnitTests/
│       └── ClaimBridge.IntegrationTests/
├── frontend/
│   ├── Dockerfile
│   ├── playwright.config.ts
│   ├── e2e/                             # Playwright end-to-end Chromium specs
│   └── src/features/                    # Feature modules (auth, reporting, claims, documents, etc.)
├── infrastructure/
│   ├── docker-compose.yml               # Local SQL Server 2022 + MinIO
│   ├── docker-compose.staging.yml       # Full containerized staging stack
│   └── nginx/                           # SPA, TLS reverse-proxy, and staging configs
└── start-local.sh                       # One-command local startup script
```

---

## Local Quickstart

1. **Configure Environment:**
   ```bash
   cp .env.example .env
   # Edit .env to set MSSQL_SA_PASSWORD, Jwt__Secret (>= 32 chars), MINIO credentials,
   # Seed__Enabled=true, and Seed__DemoPassword
   ```
2. **Start Everything with One Script:**
   ```bash
   ./start-local.sh
   ```
   Or run manually:
   ```bash
   docker compose --env-file .env -f infrastructure/docker-compose.yml up -d --wait
   set -a && source .env && set +a
   dotnet ef database update --project backend/src/ClaimBridge.Infrastructure --startup-project backend/src/ClaimBridge.Api
   dotnet run --project backend/src/ClaimBridge.Api &
   cd frontend && npm install && npm run dev
   ```

---

## Fictional Demo Accounts (`Seed__Enabled=true`)

When `Seed__Enabled=true` and `Seed__DemoPassword` are set in `.env`, the database automatically seeds 8 demo employees along with fictional customers, policies across all 4 categories (`Motor`, `Health`, `Property`, `Travel`), multi-stage claims, verification documents, cases, approvals, tickets, and audit records:

| Code | Name | Email | Role |
| :--- | :--- | :--- | :--- |
| `EMP-1001` | Arjun Mehta | `admin@abcassurance.local` | System Administrator |
| `EMP-1002` | Priya Nair | `manager@abcassurance.local` | Operations Manager |
| `EMP-1003` | Siddharth Rao | `claims@abcassurance.local` | Insurance Claims Executive |
| `EMP-1004` | Ananya Deshmukh | `docs@abcassurance.local` | Documentation Executive |
| `EMP-1005` | Vikram Joshi | `kyc@abcassurance.local` | KYC Operations Executive |
| `EMP-1006` | Neha Kapoor | `backoffice@abcassurance.local` | Back Office Executive |
| `EMP-1007` | Karthik Iyer | `finance@abcassurance.local` | Financial Operations Analyst |
| `EMP-1008` | Meera Krishnan | `support@abcassurance.local` | Customer Service Associate |

---

## Automated Verification Commands

```bash
# Backend Unit & SQL Server Integration Tests
dotnet test backend/tests/ClaimBridge.UnitTests/ClaimBridge.UnitTests.csproj
dotnet test backend/tests/ClaimBridge.IntegrationTests/ClaimBridge.IntegrationTests.csproj

# Frontend Typecheck, Build & Unit Tests
cd frontend
npm run typecheck
npm run build
npm test

# Playwright Chromium E2E (with API on :5050 and Vite on :5173)
npm run test:e2e
```
