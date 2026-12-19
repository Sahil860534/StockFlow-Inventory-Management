# StockFlow — Inventory Management System (.NET 8 Full Stack)

**Author:** Sahil Rane

Full-stack **ASP.NET Core 8 MVC + REST API** inventory management system built with **C#**, **Entity Framework Core**, and **ADO.NET** (`Microsoft.Data.Sqlite`), featuring a **Warehouse Control Tower** UI, role-based access control, an atomic stock transaction ledger, a hardened middleware pipeline, and EF Core schema migrations.

## Key Features

- **Role-Based Access Control (RBAC)** — Secure Cookie authentication with PBKDF2 password hashing (`PasswordHasher<User>`) and policy-based authorization:
  - **Admin**: Full access (Catalog CRUD, Delete/Archive, Categories, Suppliers, Adjustments, Reports, User/Role Provisioning, Audit Logs, Migrations & Middleware Inspector).
  - **Manager**: Products (Create/Edit/View), Categories, Suppliers, Stock Movements & Adjustments, Reports, CSV Exports.
  - **Staff**: Dashboard, Products catalog lookup, Stock In / Out movements, Transaction ledger.
- **Hybrid Data Access (EF Core + ADO.NET)**:
  - **Entity Framework Core** (`ProductRepository`, `AppDbContext`): Reliable async CRUD, eager loading, LINQ filtering/pagination, navigation properties, soft-delete preservation, and schema migrations with check constraints & unique indexes.
  - **ADO.NET** (`AdoInventoryRepository`): Explicit `SqliteTransaction` atomic stock balance updates preventing negative inventory/race conditions, parameterized SQL aggregations for KPI dashboard & category valuation reports, and streaming CSV export with formula-injection neutralization.
- **Hardened Middleware Pipeline** (in order):
  1. `GlobalExceptionMiddleware` — RFC 7807 `ProblemDetails` JSON for `/api/*`, safe error page redirect for MVC
  2. `CorrelationAndTimingMiddleware` — `X-Correlation-ID` propagation & `X-Response-Time-Ms` timing header
  3. `SecurityHeadersMiddleware` — strict CSP, `X-Frame-Options: DENY`, `X-Content-Type-Options: nosniff`, `Referrer-Policy`, `Permissions-Policy`, Kestrel `Server` header stripped
  4. `UseStaticFiles` / `UseRouting`
  5. `UseRateLimiter` — fixed-window limiter (global 180 req/min, auth 15 req/min)
  6. `UseAuthentication` / `UseAuthorization` — HttpOnly SameSite cookie auth & RBAC policies
  7. `AuditLoggingMiddleware` — persists mutating HTTP requests (`POST`/`PUT`/`PATCH`/`DELETE`) into `AuditLogs`
- **Database Schema & Migrations**:
  - Real EF Core Migrations located in `src/InventoryManagement.Web/Data/Migrations/`
  - Check constraints (`Quantity >= 0`, `UnitPrice >= 0`, `ReorderLevel >= 0`), unique indexes (`SKU`, `Category.Name`, `Supplier.Name`, `User.Email`, `ReferenceNumber`), and `DeleteBehavior.Restrict` protecting historical ledger integrity.
  - Auto-applies pending migrations and seeds realistic sample data on startup.
- **OpenAPI / Swagger** — Available in Development at `/swagger` for `/api/products`, `/api/transactions`, and `/api/reports`.

## Quick Start

```powershell
# Run the web application (auto-applies migrations and seeds database)
# Opens on http://localhost:5136 (or https://localhost:7002 with the https profile)
dotnet run --project src/InventoryManagement.Web

# Or specify a custom port:
dotnet run --project src/InventoryManagement.Web --urls http://localhost:5180

# Run automated unit & integration tests
dotnet test
```

> **Windows Smart App Control note:** If running fails with `0x800711C7 (An Application Control policy has blocked this file)`, Windows 11 Smart App Control is enabled in enforcing mode (`VerifiedAndReputablePolicyState = 1`) and blocks locally compiled unsigned `.NET` DLLs. Turn it off in **Windows Security → App & browser control → Smart App Control settings**, or run the app in WSL2 Ubuntu / Docker (`mcr.microsoft.com/dotnet/sdk:8.0`).

## Demo Accounts

| Role | Name | Email | Password |
| --- | --- | --- | --- |
| Admin | Sahil Rane | `admin@stockflow.local` | `Admin@123` |
| Manager | Priya Nair | `manager@stockflow.local` | `Manager@123` |
| Staff | Rohan Kulkarni | `staff@stockflow.local` | `Staff@123` |

## Managing EF Core Migrations

```powershell
# Add a new migration
dotnet dotnet-ef migrations add <MigrationName> --project src/InventoryManagement.Web --output-dir Data/Migrations

# Apply migrations manually
dotnet dotnet-ef database update --project src/InventoryManagement.Web
```

## Architecture Overview

```text
src/InventoryManagement.Web/
├── Controllers/
│   ├── AccountController.cs        # Cookie login/logout + rate limiting
│   ├── HomeController.cs           # ADO.NET KPI dashboard
│   ├── ProductsController.cs       # EF Core CRUD + quick stock adjust
│   ├── CategoriesController.cs     # Category management
│   ├── SuppliersController.cs      # Supplier management
│   ├── TransactionsController.cs   # Atomic ADO.NET ledger + CSV export
│   ├── ReportsController.cs        # ADO.NET analytics
│   ├── AdminController.cs          # Users, Audit Logs, Migrations & Pipeline
│   └── Api/                        # REST API endpoints (/api/*)
├── Data/
│   ├── AppDbContext.cs             # Constraints, indexes, relationships
│   ├── DbSeeder.cs                 # Idempotent demo seed data
│   └── Migrations/                 # EF Core schema migrations
├── Middleware/                     # Custom security, tracing, audit & error pipeline
├── Repositories/
│   └── Implementations/
│       ├── ProductRepository.cs    # Entity Framework Core
│       └── AdoInventoryRepository.cs # Pure ADO.NET (Microsoft.Data.Sqlite)
└── Services/                       # AuthService & InventoryService
```
