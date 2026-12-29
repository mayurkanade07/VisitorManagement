# Visitor Management Architecture

## Overview

Visitor Management is a .NET 8 solution organized around a layered architecture with a separate asynchronous audit-processing worker.

```text
Clients
   |
   v
VisitorManagement.Api (ASP.NET Core Web API)
   |
   v
VisitorManagement.Application (use cases, DTOs, contracts)
   |
   v
VisitorManagement.Infrastructure (SQL Server, repositories, Azure services)

VisitorManagement.Api -- audit event --> Azure Storage Queue
                                             |
                                             v
                               VisitorManagement.Functions
                                             |
                                             v
                                      Audit processing
```

The API is the synchronous entry point for client requests. Business operations are exposed through application services, while infrastructure details are accessed through interfaces defined by the Application project. Audit events can be published to an Azure Storage Queue and processed independently by an Azure Function.

## Projects

### `Backend/VisitorManagement.Api`

The HTTP adapter and composition root for the web application.

Responsibilities:

- Expose controllers for authentication, visitors, hosts, purposes, and feature flags.
- Configure dependency injection for the Application and Infrastructure layers.
- Configure JWT bearer authentication and fallback authorization.
- Configure CORS, rate limiting, Swagger, health checks, JSON serialization, and telemetry.
- Add correlation IDs and centralized exception handling to the HTTP pipeline.
- Optionally initialize the database and apply migrations during startup.

The API should contain transport concerns only. Business rules belong in the Application layer.

### `Backend/VisitorManagement.Application`

The application/use-case layer. It is the central abstraction boundary for business operations.

Contents include:

- Application services such as `AuthService`, `VisitorService`, `HostService`, `PurposeService`, and `FeatureFlagService`.
- Domain entities and DTOs.
- Repository and service interfaces.
- Application exceptions and shared logging abstractions.

This layer defines contracts for persistence, token generation, password handling, blob storage, correlation IDs, and audit publishing without depending on concrete infrastructure implementations.

### `Backend/VisitorManagement.Infrastructure`

The implementation layer for external systems and persistence.

Responsibilities:

- Configure Entity Framework Core and SQL Server through `VisitorDbContext`.
- Implement repositories declared by the Application layer.
- Store entity mappings and EF Core migrations.
- Provide password hashing, Azure Blob Storage, and audit-event publishing implementations.
- Initialize and seed the database when enabled by configuration.

SQL Server transient retry handling is enabled for database operations. Audit publishing uses either the Azure Storage Queue implementation or a disabled implementation, selected by configuration.

### `Functions/VisitorManagement.Functions`

An isolated-process Azure Functions worker for asynchronous audit processing.

- `ProcessAuditEventFunction` consumes messages from an Azure Storage Queue.
- `AuditEventProcessor` performs the processing work.
- Invalid messages and unhandled processing failures are allowed to follow Azure Functions retry and poison-queue behavior.
- Application Insights is configured for worker telemetry.

The Function project currently references Infrastructure types for queue contracts and data access. If the worker grows to contain substantial business behavior, that behavior should be moved into Application services so the API and worker share the same use cases.

### `Tests`

- `VisitorManagement.UnitTests` contains unit-level tests.
- `VisitorManagement.IntegrationTests` contains integration-level tests against the application boundary and external infrastructure configuration.

## Dependency direction

The intended dependency direction is:

```text
Api ---------------> Application
 |                    ^
 +------------------> Infrastructure

Functions ---------> Infrastructure
Functions ---------> Application contracts/types where required
Infrastructure ----> Application
```

`Application` should remain independent of API and Infrastructure implementations. Controllers should call application service interfaces rather than repositories or `DbContext` directly. Infrastructure is registered from the API composition root through `AddInfrastructure`, and application services are registered through `AddApplicationServices`.

## Synchronous request flow

1. A client sends an HTTP request to an API controller.
2. Middleware assigns or propagates a correlation ID and converts unhandled exceptions into the standard error response.
3. Authentication validates the JWT. Authorization is secure by default through the fallback policy; public endpoints must explicitly opt in with `AllowAnonymous`.
4. Model binding and validation produce the standard validation response for invalid requests.
5. A controller invokes an Application service.
6. The Application service uses repository/service interfaces.
7. Infrastructure implementations execute SQL Server, storage, or messaging operations.
8. The controller returns a DTO and the correlation ID is available for diagnostics.

## Asynchronous audit flow

1. An application operation publishes an audit event through `IAuditEventPublisher`.
2. When queueing is enabled, `QueueAuditEventPublisher` writes the event to the configured Azure Storage Queue.
3. `ProcessAuditEventFunction` receives the message using the `AuditQueueName` setting.
4. The Function deserializes the event and passes it to `AuditEventProcessor`.
5. Failures are rethrown so the Functions runtime can retry and eventually move the message to the poison queue.
6. When queueing is disabled, `DisabledAuditEventPublisher` prevents external queue delivery while keeping the application contract unchanged.

## Cross-cutting concerns

- **Authentication:** JWT bearer tokens.
- **Authorization:** authenticated by default; controller actions can explicitly allow anonymous access.
- **Validation:** centralized ASP.NET Core model-state response with field-level errors.
- **Error handling:** `ExceptionHandlingMiddleware` provides a consistent error contract.
- **Observability:** structured JSON console logging, correlation IDs, health checks, and optional Application Insights.
- **Abuse protection:** fixed-window rate limiting on login requests.
- **CORS:** configured frontend origins only; defaults to the local frontend origin when not configured.
- **Resilience:** SQL Server retry-on-failure and queue retry/poison-message handling.

## Configuration boundaries

Configuration is supplied through normal ASP.NET Core configuration sources, user secrets, environment variables, or deployment settings. Secrets must not be committed to source control.

Important settings include:

| Area | Setting | Used by |
| --- | --- | --- |
| Database | `ConnectionStrings:DefaultConnection` | API and Infrastructure |
| JWT | `Jwt:Issuer`, `Jwt:Audience`, `Jwt:SigningKey` | API authentication |
| CORS | `Cors:AllowedOrigins` | API |
| Queue | `Queue:Enabled` and queue settings | Infrastructure |
| Blob storage | Blob storage settings | Infrastructure |
| Startup | `Database:InitializeOnStartup`, `Database:ApplyMigrations` | API |
| Telemetry | `ApplicationInsights:ConnectionString` | API |
| Functions | `SqlConnectionString`, `AuditQueueName`, `AzureWebJobsStorage` | Functions worker |

## Data and deployment model

- SQL Server is the primary relational data store.
- Entity Framework Core migrations are stored in `Backend/VisitorManagement.Infrastructure/Migrations`.
- Azure Storage Queue provides asynchronous audit delivery.
- Azure Blob Storage is available through `IBlobStorageService`.
- The API and Functions worker can be deployed independently, allowing audit processing to scale separately from HTTP traffic.

For production deployments, database migrations should normally be applied as a controlled deployment step rather than relying on application startup. Startup migration is available for environments where `Database:ApplyMigrations` is explicitly enabled.

## Architectural conventions

1. Keep controllers thin and delegate use cases to Application services.
2. Keep external-system code in Infrastructure behind Application interfaces.
3. Use DTOs at the API boundary; do not expose EF entities directly from controllers.
4. Keep secrets in user secrets, environment variables, or managed deployment configuration.
5. Preserve correlation IDs in logs and downstream processing where applicable.
6. Make audit processing idempotent because queue delivery may be retried.
7. Add new business rules to Application services so both HTTP and background workflows can reuse them.
8. Add health checks for dependencies that are required for serving traffic.

## Current architectural note

The solution is best described as a pragmatic layered architecture, with elements of Clean Architecture: the Application project owns contracts and use cases, while API and Infrastructure act as adapters. The Azure Function is a separate asynchronous adapter. The main boundary to preserve during future changes is that business logic must not migrate into controllers, EF repositories, or Function triggers.
