# Employee Visitor Management

Full-stack take-home solution: **React (Vite)** → **ASP.NET Core 8 Web API** → **EF Core** → **SQL Server / Azure SQL**, plus **Azure Blob Storage** for visitor images and an **Azure Function** (Storage-Queue trigger) for post-save audit processing.

> **Status honesty:** see [Verification status](#verification-status). Backend and tests were built and run on the generating machine; the frontend, SQL Server, Azurite/Functions host and any Azure deployment have **not** been verified yet.

Start with [START_HERE.md](START_HERE.md) (fresh Windows machine, ~15 commands).

## Business problem and scope
Admins register expected visitors (who, company, host, purpose, when) and everyone signed in can review them. Mandatory scope of the assessment (`Docs/__Professional_Full_Stack_NET_Developer_Technical_Assessment.txt__.txt`) is implemented; 

## Architecture (short)
`Controller → Service → Repository → EF Core → SQL Server`, interfaces + DI, DTO contracts, central exception middleware, one correlation id end to end. Full diagram and request lifecycle: [Docs/ARCHITECTURE.md](Docs/ARCHITECTURE.md). API contract: [Docs/API_CONTRACT.md](Docs/API_CONTRACT.md).

```
Frontend/                         React 18 + Vite (JavaScript)
Backend/VisitorManagement.Api            controllers, middleware, auth, Swagger, Program.cs
Backend/VisitorManagement.Application    entities, DTOs, interfaces, services (business rules)
Backend/VisitorManagement.Infrastructure DbContext, EF configurations, migrations, repositories, queue and blob-storage services
Functions/VisitorManagement.Functions    Azure Function (isolated worker, .NET 8)
Tests/                                    xUnit unit + integration tests
Database/001_create_schema.sql           idempotent SQL script generated from the EF migration
Scripts/                                  PowerShell setup/run/verify scripts
Docs/                                     guides, traceability, interview material
```

## Prerequisites
.NET SDK **8.0.x**, Node.js **20 or 22 LTS**, SQL Server **Express** (or Developer) 2019/2022, optional SSMS, Azurite for local queues and blobs, and Azure Functions Core Tools v4 for the Function demo. Beginner step-by-step: [Docs/INSTALLATION_GUIDE.md](Docs/INSTALLATION_GUIDE.md).

## Configuration keys
Nothing secret is committed. Template: `Backend/VisitorManagement.Api/appsettings.Example.json`, `Functions/VisitorManagement.Functions/local.settings.example.json`, `Frontend/env.sample`.

| Key (env var form) | Used by | Notes |
|---|---|---|
| `ConnectionStrings:DefaultConnection` (`ConnectionStrings__DefaultConnection`) | API | required |
| `Jwt:SigningKey` (`Jwt__SigningKey`) | API | required, ≥ 32 chars; `setup-backend.ps1` generates a random one |
| `Seed:AdminPassword`, `Seed:UserPassword` | API | local demo accounts; user-secrets only |
| `Queue:Enabled`, `Queue:ConnectionString`, `Queue:QueueName` | API | `UseDevelopmentStorage=true` for Azurite |
| `BlobStorage:ConnectionString`, `BlobStorage:ContainerName` | API | `UseDevelopmentStorage=true` for Azurite; default container is `visitor-images` |
| `Cors:AllowedOrigins` | API | default `http://localhost:5173` |
| `ApplicationInsights:ConnectionString` | API/Function | optional |
| `SqlConnectionString`, `AzureWebJobsStorage`, `AuditQueueName` | Function | in `local.settings.json` / Function App settings |
| `VITE_API_BASE_URL` | Frontend | default `https://localhost:7080` |

## Run locally (after installing prerequisites)
```powershell
.\Scripts\setup-backend.ps1      # restore, user-secrets (random JWT key, demo passwords), build
.\Scripts\setup-database.ps1     # dotnet ef database update  (creates DB + reference data)
.\Scripts\run-backend.ps1        # https://localhost:7080/swagger  (seeds admin/user on first start)
.\Scripts\setup-frontend.ps1     # npm ci / npm install
.\Scripts\run-frontend.ps1       # http://localhost:5173
```
Optional Function demo: start Azurite, then `.\Scripts\run-function.ps1` (details in [Docs/SETUP_GUIDE.md](Docs/SETUP_GUIDE.md)). The API's Development settings already use Azurite for both queues and blobs.

### Visitor image upload

Administrators can upload a visitor image through Swagger or any multipart/form-data client:

```text
POST /api/visitors/{visitorId}/image
Authorization: Bearer <admin-token>
Content-Type: multipart/form-data
Form field: file
```

JPEG, PNG, and WebP files up to 5 MB are accepted. The API creates the `visitor-images` blob container automatically on the first upload if it does not already exist. Images are stored under `visitors/{visitorId}/...`. The upload response contains the blob name and URI. With Azurite running, the uploaded blob can be viewed in Azure Storage Explorer under **Local & Attached → (Development) → Blob Containers → visitor-images**.

## Test users (local demo only, set by `setup-backend.ps1` into user-secrets)
| Username | Password | Role |
|---|---|---|
| `admin` | `Admin#Demo2026!` | Admin – create, view, update, manage feature flags |
| `user` | `User#Demo2026!` | User – view only |

Pass `-AdminPassword` / `-UserPassword` to `setup-backend.ps1` to choose your own. These are not used anywhere else and are not stored in the repository.

## Testing
```powershell
dotnet test VisitorManagement.sln          # 17 unit + 15 integration tests
cd Frontend; npm test                       # vitest 
.\Scripts\verify-project.ps1                # everything with a PASS/FAIL summary
```

## Feature flags
Table `FeatureFlags` (`FeatureName`, `IsEnabled`, `Description`, `UpdatedAtUtc`). Flag `VisitorCsvExport` (default off) controls `GET /api/visitors/export` (404 when off) and the **Export CSV** button. Toggle as Admin in the UI (*Feature Flags* page) or `PUT /api/feature-flags/VisitorCsvExport` with `{ "isEnabled": true }`. Why a DB table instead of Azure App Configuration: [Docs/DEPLOYMENT_GUIDE.md](Docs/DEPLOYMENT_GUIDE.md#feature-flags-options).

## Azure
Function: queue-triggered `ProcessAuditEvent` (decouples save from post-processing; idempotent; correlation propagated). Additional Azure capabilities: **Azure Storage Queue** and **Azure Blob Storage** (both available through Azurite locally). Application Insights and Azure SQL are configuration-ready. Deployment steps and cost notes: [Docs/DEPLOYMENT_GUIDE.md](Docs/DEPLOYMENT_GUIDE.md). **Nothing has been deployed to Azure; no Azure subscription was used.**

## Observability
Logs are JSON on the console with scope fields `CorrelationId`, `Source` (`UI`/`API`/`DB`/`FUNCTION`), `Operation`. Search a failed request by the reference shown in the UI: `X-Correlation-ID` response header = `correlationId` in the error body = `CorrelationId` in API, DB-scope and Function logs = `AuditEvents.CorrelationId` column.

## Assumptions and trade-offs
- **Past/future rule:** visit date/time must be in the future on create (and on update only if the date is changed, so an Admin can still mark a past visit Completed).
- Status values: `Scheduled`, `Completed`, `Cancelled`; completed/cancelled records are read-only (409).
- Email is required (assessment only says "valid format").
- Local SQL Server Express stands in for Azure SQL Database; schema/config are Azure-SQL-compatible (`EnableRetryOnFailure`, no Express-only features).
- Queue publish is not atomic with the DB save; failure is logged and the unpublished `AuditEvents` row remains (outbox publisher = future work).
- No optimistic concurrency, no refresh tokens, tokens in `sessionStorage`.
- Hosts/purposes are seeded reference data without an admin UI.

## Verification status
| Item | Generated | Statically reviewed | Built | Tests executed | Deployed |
|---|---|---|---|---|---|
| Backend (Api/Application/Infrastructure) | yes | yes | **yes** (.NET 8.0.428, Release) | **yes** – 32 tests pass (SQLite in-memory, **not** SQL Server) | no |
| EF migration `InitialCreate` + `Database/001_create_schema.sql` | yes (dotnet-ef 8.0.11) | yes | compiled | **not applied** to any SQL Server | no |
| Azure Function project | yes | yes | yes | yes | no |
| Queue publisher → Azurite | yes | yes | yes | yes | no |
| React frontend | yes | yes (by reading) | yes | yes | no |
| Swagger document | yes | – | yes | yes| no |
| Azure SQL / App Insights / Azure resources | config only | – | – | **no** | **no** |


## AI usage
See [AI_USAGE_NOTE.md](AI_USAGE_NOTE.md).
