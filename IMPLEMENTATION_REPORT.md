# MechanicShop Production Readiness — Implementation Report

**Repository:** `D:\MechanicShop`  
**Target framework:** `net10.0`  
**Report scope:** Production seeding, MonsterASP deployment, MSSQL/Redis configuration, GitHub Actions CI/CD, secrets handling, and verification.

> **Status statement:** The application code, configuration, and deployment workflow are ready for a controlled production rollout. **No deployment to MonsterASP was performed**, because the MonsterASP website, FTP credentials, production database, Redis instance, and frontend origin were not available. Nothing in this report should be read as proof that a live production deployment succeeded.

> **Revision 2 (current):** Deployment is now part of the unified `security.yml` as a `publish` job plus an FTP `deploy` job, and `.github/workflows/deploy.yml` was removed. The Web Deploy details in sections 2, 4, 6, 7, 9, and 10 describe the earlier revision and are superseded by **section 12**. The security, seeding, configuration, and verification findings below remain accurate.

---

## 1. Executive Summary

### 1.1 Original state

The repository contained a working ASP.NET Core 10 API with:

- EF Core migrations and SQL Server persistence.
- ASP.NET Core Identity, JWT access tokens, and refresh tokens.
- Redis-backed distributed caching and health checks.
- SignalR work-order notifications.
- Docker Compose for the API, SQL Server, Redis, Seq, OpenTelemetry Collector, Prometheus, and Grafana.
- An existing CI workflow (`.github/workflows/security.yml`) for build, tests, dependency scanning, secret scanning, and Docker validation.

Production readiness gaps found during inspection:

- Database migration and seeding were invoked **only in Development** from `Program.cs`; a Production start never applied migrations or seeded data.
- Seeding used coarse `Any()` gates for customers and repair tasks, so partial data sets were not repaired idempotently by stable ID.
- The company manager bootstrapper threw outside Development and could reset an existing account password.
- A company manager credential file with a plaintext password was tracked in Git.
- The working copy of `appsettings.json` contained a production-looking SQL password and a malformed Redis token. The SQL password was **not** found in Git history; it was present only in the uncommitted working copy.
- Production CORS reused development origins, including localhost and plain HTTP.
- Redis configuration only supported a raw StackExchange.Redis connection string, not managed-provider `redis://` / `rediss://` URLs.
- No deployment workflow existed for MonsterASP.
- No explicit production configuration file or deployment runbook existed.

### 1.2 Requested objectives

- Make seeding safe, idempotent, and environment-aware, with the same intended business data in Production.
- Never create test accounts in Production.
- Never overwrite existing user passwords in Production.
- Never reset or drop a Production database.
- Support MonsterASP hosting, MSSQL, and external Redis (for example Upstash).
- Add a gated GitHub Actions deployment pipeline.
- Remove secrets from tracked configuration and stop tracking the bootstrap credential file.
- Preserve existing architecture, business logic, API contracts, entity relationships, migrations, Docker Compose services, tests, and user changes.
- Verify the result with builds, tests, and a production-like smoke test.
- Document all changes and remaining manual steps.

### 1.3 What was implemented

- Environment-aware, per-ID idempotent seeding for Development, Testing, and Production.
- A secure Production company manager bootstrap that reads credentials from configuration/environment variables, never writes them to disk, and never overwrites an existing password.
- Configurable startup migration and seeding (`Database:ApplyMigrationsOnStartup`, `Database:SeedOnStartup`) with a hard guard against destructive resets outside Development/Testing.
- Removal of secrets from `appsettings.json`; safe local defaults and a secret-free `appsettings.Production.json`.
- Production-specific CORS origins, filtered to HTTPS non-loopback URLs.
- Redis support for both StackExchange.Redis strings and `redis://` / `rediss://` URLs.
- A unified GitHub Actions workflow that builds, tests, publishes a self-contained `win-x86` app, and FTP-deploys only from `master` after every security check and test passes.
- Removal of the tracked bootstrap credential file from Git, deletion of its local/build-output copies, and a project exclusion preventing such files from being published.
- Updated Docker Compose support for external Redis and updated documentation, including a full MonsterASP deployment runbook.

### 1.4 Ready for Production

- Application builds in Release with 0 errors.
- All **485 tests pass**, with 0 failed and 0 skipped.
- A production-like smoke test against disposable SQL Server 2022 and Redis containers verified:
  - Migrations apply.
  - The intended business data is seeded.
  - No test accounts are created.
  - The company manager is created from environment variables.
  - A restart is idempotent and does not overwrite the company manager password.
  - `/health` reports SQL Server and Redis as healthy.
- Framework-dependent and self-contained `win-x86` publishes were verified, including `web.config` with `hostingModel="InProcess"` and `appsettings.Production.json`.
- No bootstrap credential file remains in the publish output.

### 1.5 Still requires manual configuration

- MonsterASP website, MSSQL database, FTP account, and the `FTP_USERNAME` / `FTP_PASSWORD` secrets.
- MonsterASP environment variables (connection strings, JWT secret, CORS origin, company manager bootstrap).
- GitHub `production` environment and the four deployment secrets.
- Upstash (or other) Redis instance and TLS URL.
- Production frontend origin and DNS/HTTPS settings.
- Rotation of the compromised SQL password and company manager password.
- Optional Git history purge for the committed company manager credential file.
- A MediatR production license (the runtime emits a license warning in Production).
- Operational decisions on startup migrations vs. a separate migration step, Seq logging, forwarded headers, and MARS/savepoints.

---

## 2. Detailed Changes

### 2.1 Change inventory

| File | Change |
| --- | --- |
| `.github/workflows/deploy.yml` | **Created then deleted** — superseded by the unified `security.yml` (see section 12) |
| `.github/workflows/security.yml` | **Modified** |
| `.gitignore` | **Modified** |
| `README.md` | **Modified** |
| `docker-compose/.env.example` | **Modified** |
| `docker-compose/docker-compose.yml` | **Modified** |
| `docs/DOCKER.md` | **Modified** |
| `docs/docker/README.md` | **Modified** |
| `docs/DEPLOYMENT.md` | **Created** |
| `IMPLEMENTATION_REPORT.md` | **Created** |
| `src/MechanicShop.Api/DependencyInjection.cs` | **Modified** |
| `src/MechanicShop.Api/MechanicShop.Api.csproj` | **Modified** |
| `src/MechanicShop.Api/Program.cs` | **Modified** |
| `src/MechanicShop.Api/appsettings.Example.json` | **Modified** |
| `src/MechanicShop.Api/appsettings.json` | **Modified** |
| `src/MechanicShop.Api/appsettings.Production.json` | **Created** |
| `src/MechanicShop.Infrastructure/Date/ApplicationDbContextInitialiser.cs` | **Modified** |
| `src/MechanicShop.Infrastructure/DependencyInjection.cs` | **Modified** |
| `src/MechanicShop.Infrastructure/Settings/AppSettings.cs` | **Modified** |
| `src/MechanicShop.Infrastructure/identity/CompanyManagerBootstrapper.cs` | **Modified** |
| `src/MechanicShop.Api/MechanicShop/bootstrap/company-manager-6e508984bad126cb.json` | **Deleted from Git tracking; local copy and build-output copies deleted** |

Intentionally left untouched:

- `frontend/` (untracked user work).
- `src/MechanicShop.Api/dotnet-tools.json` (untracked user file).
- Existing EF Core migrations, domain entities, application handlers, API contracts, and business rules.
- Existing Docker Compose services and monitoring stack.

### 2.2 File-by-file details

#### `.github/workflows/deploy.yml` — Created

- **What changed:** Added a four-job workflow:
  - `build-test`: restore, Release build, full test run with TRX output, verification that tests actually executed, artifact upload.
  - `publish`: restore for `win-x86`, self-contained Release publish, publish-output verification, artifact upload.
  - `deploy`: downloads the publish artifact and deploys with `rasmusbuchholdt/simply-web-deploy@2.2.0` using Web Deploy.
- **Triggers:** push to `master` and `workflow_dispatch`.
- **Deployment gate:** the deploy job requires `needs: publish` and `if: github.ref == 'refs/heads/master'`. Feature branches do not deploy.
- **Environment:** `production`, so GitHub environment protection rules and environment-scoped secrets apply.
- **Concurrency:** `production-deployment` with `cancel-in-progress: false` prevents overlapping deployments.
- **Secrets referenced:** `WEBSITE_NAME`, `SERVER_COMPUTER_NAME`, `SERVER_USERNAME`, `SERVER_PASSWORD`. No secret values are in the file.
- **Publish settings:** `--runtime win-x86 --self-contained true`, matching MonsterASP's official GitHub Actions example.
- **Why necessary:** provides a repeatable, gated deployment path and prevents deploying untested code.
- **Effect:** a failed restore, build, test, or publish prevents deployment; only `master` can deploy.
- **Dependencies:** `MechanicShop.Api.csproj` (InProcess hosting), `appsettings.Production.json`, GitHub environment/secrets, MonsterASP Web Deploy.

#### `.github/workflows/security.yml` — Modified

- **What changed:**
  - Replaced `global-json-file: global.json` with `dotnet-version: '10.0.x'` in both .NET setup steps. `global.json` only configures the test runner (`Microsoft.Testing.Platform`) and does not pin an SDK version, so the previous setup could not select an SDK from it.
  - Added a “Verify tests actually executed” step that requires at least one `.trx` file and at least one `<UnitTestResult>` element.
  - Changed test-result upload from `if-no-files-found: ignore` to `error`.
  - Removed a stray whitespace-only line.
- **Why necessary:** prevents a green CI run when tests silently produce no results, and makes SDK setup deterministic.
- **Effect:** CI fails if the test runner produces no executed tests or no TRX artifacts.
- **Dependencies:** `global.json`, xUnit v3 / Microsoft.Testing.Platform runner, TRX output.

#### `.gitignore` — Modified

- **What changed:** added:
  - `**/MechanicShop/bootstrap/`
  - `**/company-manager-*.json`
- **Why necessary:** the repository previously tracked a plaintext company manager credential file. The ignore rules prevent a locally generated credential file from being re-added.
- **Effect:** local bootstrap credentials are ignored by Git.
- **Dependencies:** `CompanyManagerBootstrapper` credential path, `MechanicShop.Api.csproj` content exclusion.

#### `README.md` — Modified

- **What changed:**
  - Updated the startup description to state that migrations and idempotent seed data run in every environment, controlled by `Database:ApplyMigrationsOnStartup` and `Database:SeedOnStartup`.
  - Clarified that Development/Testing also seed test accounts, while Production seeds only business data and a securely bootstrapped company manager.
  - Added a “Production deployment” section linking to `docs/DEPLOYMENT.md` and `deploy.yml`.
- **Why necessary:** the previous text said migrations/seeding only happened in Development, which is no longer true.
- **Effect:** documentation matches runtime behavior and points operators to the runbook.
- **Dependencies:** `docs/DEPLOYMENT.md`, `Program.cs`, `ApplicationDbContextInitialiser`.

#### `docker-compose/.env.example` — Modified

- **What changed:** added an optional `REDIS_CONNECTION_STRING` with guidance for StackExchange.Redis and TLS providers.
- **Why necessary:** the Compose stack needed a documented way to point the API at an external Redis instance without editing the Compose file.
- **Effect:** local Compose continues to use `redis:6379` when the variable is unset; an external Redis can be supplied when set.
- **Dependencies:** `docker-compose.yml`, `NormalizeRedisConnectionString`.

#### `docker-compose/docker-compose.yml` — Modified

- **What changed:** `ConnectionStrings__Redis` changed from the fixed value `redis:6379` to `${REDIS_CONNECTION_STRING:-redis:6379}`.
- **Why necessary:** supports external Redis (for example Upstash) while preserving the local service default.
- **Effect:** no change when `REDIS_CONNECTION_STRING` is unset; external Redis when set.
- **Dependencies:** `.env.example`, `DependencyInjection.NormalizeRedisConnectionString`.

#### `docs/DOCKER.md` — Modified

- **What changed:**
  - Replaced the outdated statement that startup migration/seeding only happens in Development.
  - Documented `Database:ApplyMigrationsOnStartup` and `Database:SeedOnStartup`.
  - Added multi-replica guidance: disable startup migrations and run a controlled migration step.
  - Added table rows for `REDIS_CONNECTION_STRING`, `BOOTSTRAP_COMPANY_MANAGER_EMAIL`, and `BOOTSTRAP_COMPANY_MANAGER_PASSWORD`.
- **Why necessary:** operational documentation had to match the new startup behavior and external Redis support.
- **Effect:** operators have accurate guidance for local and multi-replica deployments.
- **Dependencies:** `Program.cs`, `ApplicationDbContextInitialiser`, `docker-compose.yml`.

#### `docs/docker/README.md` — Modified

- **What changed:** updated the database/migration section to describe environment-aware startup migration and seeding, and added multi-replica/controlled-migration guidance.
- **Why necessary:** the previous text said the application initialized the database only in Development.
- **Effect:** documentation matches the implemented behavior.
- **Dependencies:** `docs/DOCKER.md`, `ApplicationDbContextInitialiser`.

#### `docs/DEPLOYMENT.md` — Created

- **What changed:** added a full production runbook covering:
  - MonsterASP website, MSSQL, .NET 10, InProcess hosting, Web Deploy.
  - The four Web Deploy secrets.
  - MonsterASP environment variables and connection-string formats.
  - Upstash/external Redis formats.
  - First-deployment sequence, verification queries, security checklist, and troubleshooting.
- **Why necessary:** the repository had no end-to-end production deployment guide, and the user requested one.
- **Effect:** an operator can configure and deploy without inventing values or committing secrets.
- **Dependencies:** `deploy.yml`, `appsettings.Production.json`, `Program.cs`, `ApplicationDbContextInitialiser`.

#### `src/MechanicShop.Api/DependencyInjection.cs` — Modified

- **What changed:**
  - `AddPresentation` now accepts `IHostEnvironment` and passes it to `AddConfiguredCors`.
  - `AddConfiguredCors` selects `AppSettings.ProductionAllowedOrigins` in Production and `AppSettings.AllowedOrigins` elsewhere.
  - Origins are trimmed, deduplicated, and filtered in Production to absolute `https://` non-loopback URLs.
  - An empty origin list is handled safely (no `WithOrigins` call) instead of throwing.
- **Why necessary:** Production must never reuse localhost/HTTP development origins, and an unconfigured production deployment should fail closed rather than accidentally allowing a development origin.
- **Effect:** Production browser access requires an explicit HTTPS frontend origin; localhost and HTTP origins are ignored.
- **Dependencies:** `AppSettings.ProductionAllowedOrigins`, `appsettings.Production.json`, `AppSettings__ProductionAllowedOrigins__0` environment variable.

#### `src/MechanicShop.Api/MechanicShop.Api.csproj` — Modified

- **What changed:**
  - Added `<AspNetCoreHostingModel>InProcess</AspNetCoreHostingModel>`.
  - Added a `Content Remove` / `None Remove` item group for `MechanicShop/bootstrap/**`.
- **Why necessary:**
  - MonsterASP recommends InProcess hosting, and the generated `web.config` must contain `hostingModel="InProcess"`.
  - The Web SDK treats JSON files under the project as content; without an exclusion, a local bootstrap credential file would be copied to `bin` and publish output.
- **Effect:** publish output uses IIS in-process hosting and never includes the bootstrap credential folder.
- **Dependencies:** `deploy.yml` publish verification, `CompanyManagerBootstrapper`.

#### `src/MechanicShop.Api/Program.cs` — Modified

- **What changed:**
  - Passed `builder.Environment` to `AddPresentation`.
  - Moved `await app.InitialiseDatabaseAsync()` out of the Development-only branch so it runs in every environment.
- **Why necessary:** Production previously never applied migrations or seeded data; the initialiser already contains the destructive-reset guards.
- **Effect:**
  - Development behavior is preserved.
  - Testing also initializes the database (idempotent; all tests pass).
  - Production applies migrations and seeds idempotent business data, subject to `Database:ApplyMigrationsOnStartup` and `Database:SeedOnStartup`.
- **Dependencies:** `ApplicationDbContextInitialiser`, `Database` configuration section, `appsettings.Production.json`.

#### `src/MechanicShop.Api/appsettings.Example.json` — Modified

- **What changed:** added example sections for `Database`, `AppSettings.ProductionAllowedOrigins`, and empty `Bootstrap` placeholders.
- **Why necessary:** documents the new configuration keys for operators and developers.
- **Effect:** documentation only; this file is not loaded at runtime.
- **Dependencies:** `Program.cs`, `ApplicationDbContextInitialiser`, `CompanyManagerBootstrapper`.

#### `src/MechanicShop.Api/appsettings.json` — Modified

- **What changed:**
  - Kept safe local defaults (`Server = .` with integrated security; `localhost:6379`).
  - Removed the production-looking SQL password and malformed Redis token that were present in the working copy.
  - Added:

    ```json
    "Database": {
      "ApplyMigrationsOnStartup": true,
      "SeedOnStartup": true,
      "ResetOnStartup": false
    }
    ```
- **Why necessary:** source-controlled configuration must not contain production secrets, and startup behavior should be explicit.
- **Effect:** local development uses safe defaults; Production overrides the connection strings and secrets with environment variables.
- **Dependencies:** `Program.cs`, `ApplicationDbContextInitialiser`, `appsettings.Production.json`.

#### `src/MechanicShop.Api/appsettings.Production.json` — Created

- **What changed:** added production defaults:
  - `Database` switches (`ApplyMigrationsOnStartup=true`, `SeedOnStartup=true`, `ResetOnStartup=false`).
  - `AppSettings.ProductionAllowedOrigins: []` (must be configured explicitly).
  - `JwtSettings` issuer/audience/expiration.
  - Serilog minimum levels.
- **Why necessary:** gives Production explicit, secret-free defaults and keeps production CORS separate from development origins.
- **Effect:** Production starts with no CORS origins until configured; JWT issuer/audience are stable; environment variables override as needed.
- **Dependencies:** `AddConfiguredCors`, `JwtSettings`, `appsettings.json`.

#### `src/MechanicShop.Infrastructure/Date/ApplicationDbContextInitialiser.cs` — Modified

- **What changed:**
  - Constructor now takes `IConfiguration` and `CompanyManagerBootstrapper`.
  - `InitialiseAsync`:
    - Honors `Database:ResetOnStartup`, but refuses it outside Development/Testing and refuses system databases.
    - Logs the environment and database name before a reset.
    - Honors `Database:ApplyMigrationsOnStartup` (default `true`).
    - Logs migration start/completion and calls `MigrateAsync()`.
  - `TrySeedAsync`:
    - Seeds branches, roles, and the four labor employees.
    - Creates test accounts only in Testing.
    - Calls the company manager bootstrapper in Development and Production.
    - Seeds memberships, customers, repair tasks/parts, and work orders.
  - Refactored customers and repair tasks into per-ID idempotent methods.
  - Work orders now use explicit vehicle IDs that match the original ordering, use `SingleOrDefaultAsync`, and check vehicle existence (Production logs/skips; non-Production throws).
  - `InitialiseDatabaseAsync` honors `Database:SeedOnStartup` (default `true`).
- **Why necessary:** Production needs the same intended business data without test accounts, and repeated starts must not duplicate records or destroy data.
- **Effect:** see section 3 for the complete behavior matrix.
- **Dependencies:** `SeedDataIds`, `CompanyManagerBootstrapper`, entity factories, `AppDbContext`, configuration.

#### `src/MechanicShop.Infrastructure/DependencyInjection.cs` — Modified

- **What changed:**
  - Reads `ConnectionStrings:Redis` once, validates it is present, and normalizes it.
  - Added `NormalizeRedisConnectionString` for `redis://` and `rediss://` URLs:
    - Extracts host/port.
    - Sets `Ssl=true` for `rediss://`.
    - Extracts user/password from the URI.
    - Sets `AbortOnConnectFail=false`.
  - Uses the normalized string for both the distributed cache and the Redis health check.
- **Why necessary:** managed Redis providers such as Upstash commonly provide `rediss://` URLs, which StackExchange.Redis cannot consume directly.
- **Effect:** both StackExchange.Redis strings and managed-provider URLs work; the health check uses the same connection settings.
- **Dependencies:** `StackExchange.Redis`, `AspNetCore.HealthChecks.Redis`, `docker-compose.yml`, `appsettings.json`.

#### `src/MechanicShop.Infrastructure/Settings/AppSettings.cs` — Modified

- **What changed:** added `ProductionAllowedOrigins` with a default of `[]`.
- **Why necessary:** separates production CORS origins from development origins.
- **Effect:** production configuration can supply HTTPS origins without reusing `AllowedOrigins`.
- **Dependencies:** `AddConfiguredCors`, `appsettings.Production.json`.

#### `src/MechanicShop.Infrastructure/identity/CompanyManagerBootstrapper.cs` — Modified

- **What changed:**
  - Removed the Development-only exception; Testing returns early.
  - Reads `Bootstrap:CompanyManagerEmail` and `Bootstrap:CompanyManagerPassword`.
  - Production:
    - Requires a configured password of at least 12 characters when creating a new account.
    - Never writes credentials to disk.
    - Validates that an existing account is a company-scoped manager.
    - **Never resets an existing password**; logs that the account was left unchanged.
  - Development:
    - Preserves the existing credential-file behavior under `%LOCALAPPDATA%\MechanicShop\bootstrap`.
    - May apply a configured password to an existing Development account.
  - New account creation is wrapped in a database transaction: Identity user, Manager role, and Employee record.
- **Why necessary:** Production needs a secure bootstrap path that does not rely on committed files or overwrite passwords.
- **Effect:** the company manager can be created from environment variables on first start; later starts are idempotent and non-destructive.
- **Dependencies:** `AppDbContext`, `UserManager<AppUser>`, `RoleManager<IdentityRole>`, `IConfiguration`, `IHostEnvironment`, `Employee`, `Role`, `AccessScope`.

#### `src/MechanicShop.Api/MechanicShop/bootstrap/company-manager-6e508984bad126cb.json` — Deleted

- **What changed:** removed from Git tracking and deleted from the working tree, along with 12 generated copies under `bin`, `obj`, test output, and `docker-compose/bin`.
- **Why necessary:** the file contained a plaintext company manager password and was committed in `fd8db6a`. The Web SDK also copied it into publish output because JSON files under the project are content by default.
- **Effect:** no credential file remains in the repository working tree or publish output. The new bootstrapper uses `%LOCALAPPDATA%` in Development and environment variables in Production.
- **Dependencies:** `.gitignore`, `MechanicShop.Api.csproj` content exclusion, `CompanyManagerBootstrapper`.
- **Important:** the file still exists in Git history (`fd8db6a`). The password must be treated as compromised and rotated. A history purge is recommended but optional; rotation is mandatory.

### 2.3 Build-output cleanup (not source files)

Twelve generated copies of the bootstrap credential JSON were found under:

- `src/MechanicShop.Api/bin/**`
- `src/MechanicShop.Api/obj/**`
- `tests/**/bin/**`
- `docker-compose/bin/**`

All were deleted. They were untracked build artifacts, but they contained the plaintext password and could have leaked through local publishing or artifact collection.

---

## 3. Database Seeding Changes

### 3.1 Previous seeding behavior

- `Program.cs` called `InitialiseDatabaseAsync()` only inside `if (app.Environment.IsDevelopment())`.
- `InitialiseAsync` guarded `EnsureDeletedAsync` to Development/Testing and rejected system databases, then called `MigrateAsync()`.
- `TrySeedAsync`:
  - Seeded two branches by fixed ID.
  - Ensured `Manager` and `Labor` roles.
  - Ensured four labor employees by fixed ID.
  - Created five test accounts only in Testing (one company manager plus four labor users).
  - Called the company manager bootstrapper only in Development; the bootstrapper threw outside Development and could reset an existing password.
  - Added eight labor branch memberships, plus two for the test manager in Testing (ten total).
  - Seeded customers and vehicles only when `!_context.Customers.Any()`.
  - Seeded repair tasks and parts only when `!_context.RepairTasks.Any()`.
  - Seeded four work orders by fixed ID, with dynamic dates and vehicles selected by `OrderBy(Id).Take(4)`.

### 3.2 New Development behavior

- Migrations and seeding run at startup (subject to configuration).
- The same intended business data is seeded.
- **No test accounts** are created.
- The company manager is bootstrapped from configuration:
  - If a credential file exists under `%LOCALAPPDATA%\MechanicShop\bootstrap`, it is reused.
  - If a configured password is supplied, it may be applied to an existing Development account.
- Seeding is per-ID idempotent; repeated starts do not duplicate branches, employees, memberships, customers, vehicles, repair tasks, parts, or work orders.

### 3.3 New Testing behavior

- Test accounts are created exactly as before:
  - `pm@localhost` (Manager, Company scope).
  - `john.labor@localhost`, `peter.labor@localhost`, `kevin.labor@localhost`, `suzan.labor@localhost` (Labor, Branch scope).
- The test manager adds two memberships, producing **10** memberships.
- The company manager bootstrapper returns early in Testing.
- Seeding remains idempotent, so the test factories can call `SeedAsync` repeatedly and still get:
  - 2 branches.
  - 10 memberships.
  - 4 work orders (before tests delete them).

### 3.4 New Production behavior

- Migrations and seeding run at startup (subject to configuration).
- **No test accounts** are created.
- The intended business data is seeded:
  - 2 branches.
  - 2 roles (`Manager`, `Labor`).
  - 4 labor employees.
  - 1 company manager employee (from secure configuration).
  - 8 labor branch memberships.
  - 2 customers, 4 vehicles.
  - 10 repair tasks, 12 parts.
  - 4 work orders.
- The company manager is created only from `Bootstrap__CompanyManagerEmail` and `Bootstrap__CompanyManagerPassword`.
- Production never writes credentials to disk.
- Production never resets an existing company manager password.
- If a seeded work order references a missing vehicle, Production logs a warning and skips it rather than failing startup.
- Destructive resets are refused outside Development/Testing.

### 3.5 Seed data included

#### Branches

| Name | Code | ID |
| --- | --- | --- |
| Central Workshop | `MAIN` | `2b01c8f5-04c1-4fb7-a88a-92fd0204eae1` |
| North Workshop | `NORTH` | `f4b97e1c-4922-4d22-9688-f60a28c89d0d` |

#### Roles

- `Manager`
- `Labor`

#### Labor employees

| Name | ID |
| --- | --- |
| John S. | `b6327240-0aea-46fc-863a-777fc4e42560` |
| Peter R. | `8104ab20-26c2-4651-b1de-c0baf04dbbd9` |
| Kevin M. | `e17c83de-1089-4f19-bf79-5f789133d37f` |
| Suzan L. | `54cd01ba-b9ae-4c14-bab6-f3df0219ba4c` |

#### Testing-only test manager

| Name | ID |
| --- | --- |
| Primary Manager (`pm@localhost`) | `19a59129-6c20-417a-834d-11a208d32d96` |

#### Customers and vehicles

| Customer | Customer ID | Vehicle | Vehicle ID |
| --- | --- | --- | --- |
| John Doe | `f522bbe5-e3b1-4e2c-a8a3-c41550dcf39d` | Toyota Camry (2020, `ABC123`) | `61401e63-007b-4b1c-8914-9eb6e9bd95c5` |
| John Doe | `f522bbe5-e3b1-4e2c-a8a3-c41550dcf39d` | Honda Civic (2018, `XYZ456`) | `13c80914-41ad-4d46-b7bb-60f6c89ad01e` |
| Sarah Peter | `73a04dd3-c81a-4a54-9882-ef1017eb192d` | Ford Focus (2021, `DEF789`) | `a04f329d-0f5a-46a0-beae-699c034ae401` |
| Sarah Peter | `73a04dd3-c81a-4a54-9882-ef1017eb192d` | Chevrolet Malibu (2019, `GHI012`) | `cf60e95b-5752-4c26-aa07-31a34164606c` |

The customer/vehicle relationships match the original seed logic: John owns the Toyota and Honda; Sarah owns the Ford and Chevrolet.

#### Repair tasks and parts

| Repair task | Task ID | Parts (ID) |
| --- | --- | --- |
| Engine Oil Change | `616aebb1-d515-4b40-8d47-8d5c0b67a313` | Engine Oil (`ec65225c-9066-4a1c-974f-f183c39fdd16`), Oil Filter (`62ad80e3-2cff-41af-ab40-16fab8db8b38`) |
| Brake Replacement | `4fa0be55-06f6-4616-b086-e1f0c9354cd8` | Brake Pads (`86375a12-715e-4aa4-aad9-c0f9ccf44a14`), Brake Fluid (`526d89c3-a971-4ea7-ba15-de6b50b13c21`) |
| Tire Rotation | `a376b5d1-6b2d-4dd8-883e-d3d1721c1316` | Tire Valve (`a46f974e-a198-4098-8a1f-6be6e68ec743`) |
| Battery Replacement | `a770cc6e-0c8b-4ac5-9ee6-6928682bd47e` | Car Battery (`d4fd3255-29dc-4d45-9d87-f58ab98bc28b`) |
| Wheel Alignment | `e4c2b675-4a60-488f-a7b4-61966e7e80e3` | Alignment Shim Kit (`fa3b9a7e-1c2d-4e3f-9b8a-0c1d2e3f4a5b`) |
| Air Conditioning Recharge | `1cb1608c-3bc7-4325-99c3-8244c0fb412f` | Refrigerant (`526dca0a-d236-47d3-8e8f-c83d555b2de9`) |
| Spark Plug Replacement | `a8e9b4e0-8581-40df-967d-51a0f4fabc0e` | Spark Plug (`019f5eab-a8a5-44d4-92b3-1f998e3f10c2`) |
| Engine Diagnostic | `90f2f3ef-3357-439e-9689-628aa08200c1` | Smoke Leak Detector Fluid Cartridge (`c3d4e5f6-a7b8-9c0d-1e2f-3a4b5c6d7e8f`) |
| Timing Belt Replacement | `d124651e-ca72-467e-ba28-81ea4a2080bc` | Timing Belt (`06b764a0-73a2-4c37-b279-adae3856499c`) |
| Transmission Fluid Change | `cee9b309-8620-4028-8d38-2532771ab3ea` | Transmission Fluid (`0a8b0c19-873a-4da0-811b-45ff85bca0ed`) |

#### Work orders

| Work order | ID | Branch | Vehicle | Labor |
| --- | --- | --- | --- | --- |
| Main — tomorrow 09:00 | `df402def-54e8-44d4-a4ab-08aab2321001` | Main | Honda Civic (`13c80914-41ad-4d46-b7bb-60f6c89ad01e`) | John (`b6327240-0aea-46fc-863a-777fc4e42560`) |
| Main — in progress | `df402def-54e8-44d4-a4ab-08aab2321002` | Main | Toyota Camry (`61401e63-007b-4b1c-8914-9eb6e9bd95c5`) | Kevin (`e17c83de-1089-4f19-bf79-5f789133d37f`) |
| North — tomorrow 11:00 | `df402def-54e8-44d4-a4ab-08aab2321003` | North | Ford Focus (`a04f329d-0f5a-46a0-beae-699c034ae401`) | Peter (`8104ab20-26c2-4651-b1de-c0baf04dbbd9`) |
| North — in progress | `df402def-54e8-44d4-a4ab-08aab2321004` | North | Chevrolet Malibu (`cf60e95b-5752-4c26-aa07-31a34164606c`) | Suzan (`54cd01ba-b9ae-4c14-bab6-f3df0219ba4c`) |

The vehicle mapping matches the original `OrderBy(Id).Take(4)` ordering, so the seeded work orders are unchanged from the previous behavior.

### 3.6 Preserved seed IDs

All fixed seed IDs from `SeedDataIds` and the seeder are preserved:

- Branches: `2b01c8f5-04c1-4fb7-a88a-92fd0204eae1`, `f4b97e1c-4922-4d22-9688-f60a28c89d0d`.
- Work orders: `df402def-54e8-44d4-a4ab-08aab2321001`–`1004`.
- Labor employees, test manager, customers, vehicles, repair tasks, and parts: the IDs listed above.

No new IDs are generated for existing seed records. The company manager is the only dynamically identified record: Production generates a new employee ID for a new account, and Development reads/reuses the local credential file. This matches the original design, where the company manager ID was generated and stored rather than fixed in `SeedDataIds`.

### 3.7 Company Manager creation mechanism

Production:

1. Reads `Bootstrap:CompanyManagerEmail` (environment variable `Bootstrap__CompanyManagerEmail`).
2. Reads `Bootstrap:CompanyManagerPassword` (`Bootstrap__CompanyManagerPassword`).
3. If no email is configured, logs a warning and skips.
4. If no password is configured, logs a warning and skips.
5. If the email already belongs to an account:
   - Verifies the linked employee has `Role.Manager` and `AccessScope.Company`, and the Identity role is `Manager`.
   - **Leaves the password unchanged** and logs that the account was left unchanged.
6. If a company-scoped manager already exists under another email, logs a warning and skips.
7. Otherwise, requires a password of at least 12 characters and creates, in a transaction:
   - `AppUser` with `EmailConfirmed = true`.
   - `Manager` Identity role.
   - `Employee` with `Role.Manager` and `AccessScope.Company`.
8. Never writes the password to disk.

Development:

- Uses the same email/password configuration if present.
- Otherwise reads or creates a credential file under `%LOCALAPPDATA%\MechanicShop\bootstrap\company-manager-<hash>.json`.
- May apply a configured password to an existing Development account (preserving the previous Development convenience behavior).

### 3.8 Idempotency and duplicate prevention

- Branches: checked by fixed ID.
- Roles: checked by name via `RoleManager`.
- Employees: checked by fixed ID.
- Memberships: checked by `(EmployeeId, BranchId)`.
- Customers: checked by fixed ID.
- Vehicles: created with their customer only when the customer does not already exist; existing customers are not modified.
- Repair tasks: checked by fixed ID; parts are created with their task only when the task does not already exist.
- Work orders: checked by fixed ID with `IgnoreQueryFilters()` so global branch filters cannot hide an existing record.
- Repeated `SeedAsync` calls produce the same counts and do not duplicate records.
- The production smoke test confirmed a restart produced identical counts and an identical password hash.

### 3.9 Foreign key and relationship ordering

The seed order respects foreign keys:

1. Branches.
2. Roles and employees.
3. Employee branch memberships.
4. Customers with nested vehicles.
5. Repair tasks with nested parts.
6. Work orders (depend on branches, vehicles, labor employees, and repair tasks).

`SaveChangesAsync` is called at the appropriate points so parent rows exist before dependent rows.

### 3.10 Migration strategy

- The existing EF Core migrations are unchanged.
- Startup calls `Database.MigrateAsync()` when `Database:ApplyMigrationsOnStartup` is `true` (default).
- `EnsureCreated()` is not used.
- `EnsureDeletedAsync()` is only reachable when `Database:ResetOnStartup` is `true` **and** the environment is Development/Testing **and** the database is not a system database.
- Production never resets or drops data.
- For multi-replica deployments, startup migration can race; set `Database__ApplyMigrationsOnStartup=false` and run migrations as a controlled release step.
- Back up the database before schema changes; EF migrations are forward-only.

### 3.11 Production database safety measures

- `Database:ResetOnStartup` defaults to `false`.
- A reset request outside Development/Testing throws before any destructive call.
- System databases (`master`, `model`, `msdb`, `tempdb`) are rejected.
- Test accounts are never created in Production.
- Existing company manager passwords are never overwritten in Production.
- Production bootstrap credentials are never written to disk.
- Seeding is per-ID idempotent.
- A missing vehicle for a seeded work order causes a warning/skip in Production instead of a startup failure.

### 3.12 Implemented vs. proposed

**Implemented:** all seeding, bootstrap, startup-switch, idempotency, and safety behavior described above.

**Proposed/manual:** choose whether to keep startup migrations or run them as a separate step; back up the production database; obtain a MediatR production license; rotate compromised credentials; purge Git history if required.

---

## 4. MonsterASP Deployment Changes

### 4.1 Hosting compatibility findings

Verified from MonsterASP's official documentation:

- .NET 10 is supported.
- Windows/IIS hosting with MSSQL 2025.
- Web Deploy is supported.
- FTP/SFTP and ZIP deployment are supported.
- GitHub repository deployment and GitHub Actions deployment are supported.
- InProcess hosting is the recommended default for ASP.NET Core on IIS and supports both DLL and EXE startup.
- Environment variables override `appsettings.json` and use `__` for nested keys.
- The official GitHub Actions guide uses `rasmusbuchholdt/simply-web-deploy` with Web Deploy.

### 4.2 Supported deployment method

The implemented method is **Web Deploy from GitHub Actions**:

- The workflow publishes a self-contained `win-x86` application.
- The deployment action stops the application pool, syncs the publish output with `msdeploy.exe`, and starts the pool.
- Web Deploy credentials are stored only in GitHub secrets.

FTP/FTPS/SFTP remains a supported alternative on MonsterASP, but it is **not** used by this workflow. If Web Deploy is unavailable on the selected plan, replace the deploy step with an FTP/SFTP action and provide the corresponding host, username, password, and remote path. Do not invent those values.

### 4.3 Publish configuration

```text
dotnet restore src/MechanicShop.Api/MechanicShop.Api.csproj --runtime win-x86
dotnet publish src/MechanicShop.Api/MechanicShop.Api.csproj \
  --configuration Release \
  --no-restore \
  --runtime win-x86 \
  --self-contained true \
  --output publish
```

- `AspNetCoreHostingModel=InProcess` is set in the project.
- The generated `web.config` contains `hostingModel="InProcess"` and starts `MechanicShop.Api.exe`.
- `appsettings.json` and `appsettings.Production.json` are included.
- The bootstrap credential folder is excluded and is not published.

### 4.4 Deployment directory

- The Web Deploy action uses its default source path `\publish\` relative to the GitHub workspace.
- The destination is the IIS site root (`target-path` default).
- `target-delete: true` removes destination files that are not in the publish output.
- No runtime file uploads or on-disk generated files were found in the application, so this does not delete application data. Database data is unaffected.
- If future features store files in the site directory, add `skip-directory-paths` or change `target-delete` before relying on this workflow.

### 4.5 Required hosting settings

- .NET 10 selected for the website.
- Web Deploy enabled on the Deploy page.
- InProcess hosting (matches the project and MonsterASP's recommendation).
- HTTPS enabled and, after the certificate is issued, HTTPS Redirect enabled at the MonsterASP edge.
- Environment variables configured as described in section 7.
- Application pool started after deployment.

### 4.6 Deployment workflow

- Trigger: push to `master` or manual dispatch.
- Jobs:
  1. `build-test` on `ubuntu-latest` (Testcontainers requires Docker, which is available).
  2. `publish` on `windows-latest` (self-contained `win-x86`).
  3. `deploy` on `windows-latest`, gated by `needs: publish` and `refs/heads/master`.
- Environment: `production`.
- Secrets: `WEBSITE_NAME`, `SERVER_COMPUTER_NAME`, `SERVER_USERNAME`, `SERVER_PASSWORD`.
- Concurrency: one production deployment at a time.

### 4.7 Unverified hosting assumptions

The following were **not** verified against a live MonsterASP account:

- The exact website name, server computer name, Web Deploy login, and password.
- Whether Web Deploy is enabled on the selected plan.
- The app pool bitness. The official MonsterASP example uses `win-x86`; if the selected plan requires `win-x64` or framework-dependent hosting, adjust the publish command.
- The actual deployment result. No deployment was run.
- The production frontend origin and DNS/HTTPS configuration.
- Upstash connectivity from the MonsterASP network.

---

## 5. SQL Server and Redis Configuration

### 5.1 SQL Server

- The application reads `ConnectionStrings:DefaultConnection`.
- Production must override it with the MonsterASP **Local access** connection string because the API runs inside MonsterASP's network:

  ```text
  Server=<local-server>;Database=<database>;User Id=<user>;Password=<strong-password>;Encrypt=False;MultipleActiveResultSets=True;
  ```

- Remote access (development or external tools) uses:

  ```text
  Server=<database>.public.databaseasp.net;Database=<database>;User Id=<user>;Password=<strong-password>;Encrypt=True;TrustServerCertificate=True;MultipleActiveResultSets=True;
  ```

- MonsterASP recommends the local string (`Encrypt=False`) for applications hosted on its platform. The remote string must keep `Encrypt=True`.
- The committed `appsettings.json` contains only a local development default and no production password.
- The old working-copy SQL password was removed. It was not found in Git history, but it should still be rotated because it was present in the working configuration.
- Startup migrations are enabled by default. Back up the database before schema changes.
- The MonsterASP connection string includes `MultipleActiveResultSets=True`; EF Core logs a warning that savepoints are disabled with MARS. This is a pre-existing behavior. If savepoint rollback semantics are required, remove MARS and review the connection string.

### 5.2 Redis

- Base configuration: `ConnectionStrings:Redis = localhost:6379`.
- Docker Compose: `${REDIS_CONNECTION_STRING:-redis:6379}`.
- Production: set `ConnectionStrings__Redis` to the managed Redis URL.
- Supported forms:

  ```text
  rediss://default:<password>@<host>:<port>
  ```

  ```text
  <host>:<port>,password=<password>,ssl=True,abortConnect=False
  ```

- `NormalizeRedisConnectionString` converts `redis://`/`rediss://` URLs into a StackExchange.Redis configuration:
  - Host/port extracted.
  - TLS enabled for `rediss://`.
  - User/password extracted and URL-decoded.
  - `AbortOnConnectFail=false`.
- The same normalized string is used by the distributed cache and the Redis health check.
- `/health` reports SQL Server and Redis separately, so a bad Redis URL or token is visible immediately.
- Upstash tokens and URLs are secrets; store them only in MonsterASP environment variables.

### 5.3 Docker Compose

- The local Compose stack is unchanged: API, SQL Server, Redis, Seq, OpenTelemetry Collector, Prometheus, Grafana.
- The development override still sets `ASPNETCORE_ENVIRONMENT=Development`.
- External Redis can be supplied through `REDIS_CONNECTION_STRING` without editing the Compose file.
- The local Compose Redis has no authentication or TLS; do not expose it to untrusted networks.

---

## 6. GitHub Actions CI/CD

### 6.1 Existing CI (`security.yml`)

- Runs on push/PR to `master` and `develop`, plus manual dispatch.
- Restores and builds the solution.
- Runs the full test suite and uploads TRX results.
- Added verification that tests actually executed.
- Scans NuGet dependencies for vulnerabilities.
- Scans the repository for secrets with Gitleaks.
- Builds the API Docker image.

### 6.2 Deployment workflow (`deploy.yml`)

- Runs on push to `master` and manual dispatch.
- `build-test` must pass before `publish`.
- `publish` must pass before `deploy`.
- Deploy job is restricted to `refs/heads/master`.
- Uses the `production` GitHub environment.
- Uses Web Deploy secrets; no secrets are stored in the workflow.
- Uploads test and publish artifacts for traceability.

### 6.3 Branch policy

- Feature branches do not deploy.
- Manual dispatch on a non-`master` ref skips the deploy job because of the `github.ref` condition.
- To deploy a release, merge to `master` or run the workflow on `master`.

### 6.4 Testcontainers requirement

- API integration and subcutaneous tests use Testcontainers for SQL Server and Redis.
- `ubuntu-latest` provides Docker, so the test job can run the containers.
- The full suite passed locally with Docker available.

---

## 7. Environment Variables and Secrets

### 7.1 MonsterASP environment variables

Set these in **Websites → your website → Scripting → Environment variables**. Values are not included here.

| Name | Required | Purpose |
| --- | --- | --- |
| `ASPNETCORE_ENVIRONMENT` | Yes | Must be `Production`. |
| `ConnectionStrings__DefaultConnection` | Yes | MonsterASP Local access MSSQL string. |
| `ConnectionStrings__Redis` | Yes | Upstash/external Redis URL or StackExchange.Redis string. |
| `JwtSettings__Secret` | Yes | Random secret of at least 32 UTF-8 bytes. |
| `JwtSettings__Issuer` | Recommended | Stable issuer; defaults to `MechanicShop` in `appsettings.Production.json`. |
| `JwtSettings__Audience` | Recommended | Stable audience; defaults to `MechanicShop.Client`. |
| `JwtSettings__TokenExpirationInMinutes` | Optional | 1–1440; defaults to 60. |
| `AppSettings__ProductionAllowedOrigins__0` | Yes for browser clients | Exact `https://` frontend origin. Add `__1`, `__2`, ... for more. |
| `Bootstrap__CompanyManagerEmail` | First deployment | Company manager email. |
| `Bootstrap__CompanyManagerPassword` | First deployment | Strong password, at least 12 characters. |
| `Database__ApplyMigrationsOnStartup` | Optional | Defaults to `true`; set `false` for controlled migrations. |
| `Database__SeedOnStartup` | Optional | Defaults to `true`; set `false` to skip seeding. |
| `Database__ResetOnStartup` | Never in Production | Must remain `false`; the app refuses destructive resets outside Development/Testing. |
| `Serilog__WriteTo__1__Args__serverUrl` | Optional | Reachable Seq URL, if Seq is used. |

### 7.2 GitHub secrets

Add these to the `production` environment (or repository secrets):

- `FTP_USERNAME`
- `FTP_PASSWORD`

The earlier Web Deploy secrets (`WEBSITE_NAME`, `SERVER_COMPUTER_NAME`, `SERVER_USERNAME`, `SERVER_PASSWORD`) are no longer used; the deployment now runs over FTP as described in section 12.

### 7.3 Local Compose variables

Existing required values remain in `docker-compose/.env` (ignored by Git):

- `MSSQL_ACCEPT_EULA`, `MSSQL_SA_PASSWORD`, `JWT_SECRET`, `SEQ_ACCEPT_EULA`, `SEQ_ADMIN_PASSWORD`, `GRAFANA_ADMIN_PASSWORD`, `HTTPS_CERT_PATH`, `HTTPS_CERT_PASSWORD`.

New optional values:

- `REDIS_CONNECTION_STRING` (external Redis).
- `BOOTSTRAP_COMPANY_MANAGER_EMAIL`, `BOOTSTRAP_COMPANY_MANAGER_PASSWORD` (one-time Development bootstrap).

### 7.4 Secret handling rules

- Never commit production connection strings, JWT secrets, Redis tokens, Web Deploy passwords, SMTP credentials, or company manager passwords.
- Use MonsterASP environment variables (masked in the Control Panel) or GitHub environment secrets.
- Do not put secrets in `appsettings.json`, `appsettings.Production.json`, Dockerfiles, workflow files, tickets, or logs.
- Rotate any credential that was ever committed or shared.

---

## 8. Verification Performed

### 8.1 Build and tests

| Check | Result |
| --- | --- |
| `dotnet restore` | Succeeded (NuGet vulnerability-data warnings `NU1900` due to the local feed being unreachable; not code errors). |
| `dotnet build ... --configuration Release` | **Build succeeded, 0 errors.** |
| `dotnet test ... --configuration Release` | **485 passed, 0 failed, 0 skipped.** |
| TRX artifacts | 4 files; 485 `<UnitTestResult>` elements, matching the CI verification logic. |

### 8.2 Production-like smoke test

Environment:

- Disposable SQL Server 2022 container.
- Disposable Redis container.
- `ASPNETCORE_ENVIRONMENT=Production`.
- Production connection strings and a test JWT secret supplied through environment variables.
- Company manager bootstrap supplied through environment variables.

Results:

| Check | Result |
| --- | --- |
| Startup migrations | Applied; “EF Core migrations are up to date.” |
| Branches | 2 |
| Identity roles | 2 (`Manager`, `Labor`) |
| Identity users | 1 (only the company manager; no test accounts) |
| Employees | 5 (4 labor + 1 company manager) |
| Employee branch memberships | 8 |
| Customers | 2 |
| Vehicles | 4 |
| Repair tasks | 10 |
| Parts | 12 |
| Work orders | 4 |
| `/health` | `Healthy` for `sqlserver` and `redis` |

### 8.3 Idempotency and password safety

The API was restarted against the same database with a **different** `Bootstrap__CompanyManagerPassword` value.

| Check | Result |
| --- | --- |
| Seed counts after restart | Identical (no duplicates). |
| Company manager password hash | **Unchanged.** |
| Log message | “The configured Company Manager account already exists and was left unchanged.” |

This proves that Production seeding is idempotent and that a restart does not overwrite the administrator password.

### 8.4 Publish verification

- Framework-dependent publish:
  - `MechanicShop.Api.dll`, `web.config`, `appsettings.json`, `appsettings.Production.json` present.
  - `web.config` contains `hostingModel="InProcess"`.
- Self-contained `win-x86` publish:
  - `MechanicShop.Api.exe`, `MechanicShop.Api.dll`, `web.config`, `appsettings.Production.json` present.
  - `web.config` starts `MechanicShop.Api.exe` with `hostingModel="InProcess"`.
- After deleting the credential file and adding the project exclusion, a fresh publish contained **no** `company-manager-*.json` file.

### 8.5 Configuration validation

- `appsettings.json`, `appsettings.Production.json`, and `appsettings.Example.json` parse as valid JSON.
- The committed `appsettings.json` contains no production SQL password and no Redis token.
- The new `appsettings.Production.json` contains no secrets.

### 8.6 Not verified

- Actual deployment to MonsterASP.
- MonsterASP Web Deploy credentials and plan capabilities.
- Upstash connectivity from MonsterASP.
- Production frontend CORS behavior.
- DNS, certificate issuance, and edge HTTPS redirect.
- Real production company manager login and password change.

These require the manual configuration in section 9.

---

## 9. Remaining Manual Steps

0. **Commit the new files**

   The changes in this report are present in the working tree but were **not committed**. The deployment pipeline only sees committed files, so before the first deployment:

   ```text
   git add docs/DEPLOYMENT.md \
           IMPLEMENTATION_REPORT.md \
           src/MechanicShop.Api/appsettings.Production.json \
           src/MechanicShop.Api/MechanicShop.Api.csproj \
           src/MechanicShop.Api/appsettings.json \
           src/MechanicShop.Api/appsettings.Example.json \
           src/MechanicShop.Api/Program.cs \
           src/MechanicShop.Api/DependencyInjection.cs \
           src/MechanicShop.Infrastructure/Date/ApplicationDbContextInitialiser.cs \
           src/MechanicShop.Infrastructure/DependencyInjection.cs \
           src/MechanicShop.Infrastructure/Settings/AppSettings.cs \
           src/MechanicShop.Infrastructure/identity/CompanyManagerBootstrapper.cs \
           .github/workflows/security.yml \
           .gitignore \
           README.md \
           docs/DOCKER.md \
           docs/docker/README.md \
           docker-compose/docker-compose.yml \
           docker-compose/.env.example
   ```

   `appsettings.Production.json` **must** be tracked. The publish step includes it, and without it the deployed app has no production defaults. Do not stage `frontend/` or `src/MechanicShop.Api/dotnet-tools.json` unless you intend to commit them.

   The staged deletion of `src/MechanicShop.Api/MechanicShop/bootstrap/company-manager-6e508984bad126cb.json` is already in the index and will be committed with the rest.

1. **Rotate compromised credentials**
   - Rotate the SQL password that was present in the uncommitted working configuration.
   - Rotate the company manager password from the file committed in `fd8db6a`.
   - Consider changing the company manager email if the old one should no longer be used.
   - Optionally purge the credential file from Git history with `git filter-repo` and a coordinated force-push. Rotation is mandatory even if history is purged.

2. **Prepare MonsterASP**
   - Create/confirm the website and MSSQL database on the same plan.
   - Select .NET 10.
   - Confirm the FTP account: `site112955.siteasp.net`, port `21`, protocol `ftp`, root `wwwroot`.
   - Keep InProcess hosting.

3. **Prepare Redis**
   - Create Upstash (or compatible) Redis.
   - Copy the TLS URL/token.
   - Choose a region close to the MonsterASP server.

4. **Configure MonsterASP environment variables**
   - Use the names in section 7.1.
   - Use the Local access MSSQL string.
   - Set the production frontend origin to an exact `https://` URL.
   - Set the company manager email/password for the first deployment.

5. **Configure GitHub**
   - Create the `production` environment.
   - Add the `FTP_USERNAME` and `FTP_PASSWORD` secrets.
   - Optionally require reviewers for the environment.

6. **Deploy**
   - Push to `master`. A manual workflow run only executes the security checks; deployment requires a push event.
   - Confirm the security checks, tests, and publish job pass before the deploy job runs.
   - If a run is cancelled during deployment, delete `wwwroot/app_offline.htm` over FTP before retrying.

7. **Verify**
   - Open `https://mechanicshop-api.runasp.net/health`; expect `Healthy` for SQL Server and Redis.
   - Check the seed counts from section 8.2.
   - Confirm there are no `@localhost` users.
   - Sign in as the company manager, change the password, and remove the bootstrap password from MonsterASP if desired.
   - Test the frontend origin and CORS.
   - Enable HTTPS and HTTPS Redirect on the MonsterASP HTTPS page.

8. **Operational follow-ups**
   - Obtain a MediatR production license (see section 10.1).
   - Decide whether to keep startup migrations or run a controlled migration step.
   - Configure a reachable Seq URL or remove the Seq sink.
   - Review forwarded headers/proxy configuration if the app needs the original client scheme/IP.
   - Back up the database before schema changes.

---

## 10. Risks, Notes, and Recommendations

### 10.1 MediatR production license

The Production smoke test emitted:

> “You do not have a valid license key for the Lucky Penny software MediatR. This is allowed for development and testing scenarios. If you are running in production you are required to have a licensed version.”

This is a commercial/licensing requirement, not a code defect. Obtain a MediatR production license before relying on the application in Production, or confirm that the deployed usage is covered by the project's licensing terms.

### 10.2 Web Deploy app-pool behavior

The `simply-web-deploy` action stops the application pool, deploys, and starts it. If the run fails between the stop and start steps, the site can remain offline. MonsterASP's documentation recommends starting the site from the Overview page if this happens. A future improvement could add a guaranteed start step or use a deployment method that recycles instead of stopping.

### 10.3 `target-delete: true`

The workflow deletes destination files not present in the publish output. No runtime file storage was found in the application, so this is safe today. If file uploads or on-disk generated files are added later, exclude their directories or disable `target-delete`.

### 10.4 Self-contained `win-x86`

The publish follows MonsterASP's official GitHub Actions example. If the selected plan's app pool is 64-bit or the plan requires framework-dependent hosting, change the runtime to `win-x64` or remove `--runtime`/`--self-contained` and verify the `web.config` startup process. This is an unverified hosting assumption.

### 10.5 HTTPS redirection and forwarded headers

`UseHttpsRedirection` is present, but without a configured HTTPS port it logs “Failed to determine the https port for redirect” and does not redirect. MonsterASP's edge handles HTTPS redirect, which is the recommended setup. `ForwardedHeaders:KnownProxies` is empty, so forwarded scheme/IP headers from MonsterASP's proxy are not trusted by default. If the app needs the original scheme or client IP, add MonsterASP's proxy address(es) to `ForwardedHeaders__KnownProxies__0`, `__1`, etc. Do not guess the proxy IP; obtain it from MonsterASP or your network configuration.

### 10.6 Seq logging

The base `appsettings.json` includes a Seq sink at `http://ops.seq:5341`, a Docker Compose service name. On MonsterASP this host is unreachable; the sink fails in the background and does not stop the API. Configure `Serilog__WriteTo__1__Args__serverUrl` with a reachable Seq URL, or remove the Seq sink if it is not used.

### 10.7 MARS and savepoints

The MonsterASP connection string includes `MultipleActiveResultSets=True`. EF Core warns that savepoints are disabled with MARS. This is a pre-existing behavior and does not block startup. If the application relies on savepoint rollback semantics, remove MARS and review the connection string and transaction handling.

### 10.8 CORS fail-closed behavior

Production starts with an empty `ProductionAllowedOrigins` list. Browser cross-origin requests will fail until `AppSettings__ProductionAllowedOrigins__0` is set to the exact `https://` frontend origin. This is intentional: it prevents accidental reuse of localhost or HTTP development origins.

### 10.9 Git history

The company manager credential file remains in Git history at commit `fd8db6a`. Deleting the file from the current tree does not remove the historical blob. Rotate the password immediately. If policy requires removing the blob, use `git filter-repo` and coordinate a force-push with all collaborators.

### 10.10 Untracked user files

`frontend/` and `src/MechanicShop.Api/dotnet-tools.json` were left untouched. They are not part of this change set.

---

## 11. Conclusion

The repository now has:

- Environment-aware, idempotent, per-ID seeding with Production-safe behavior.
- A secure Production company manager bootstrap that never overwrites passwords and never writes credentials to disk.
- Configurable startup migrations/seeding with destructive-reset guards.
- Secret-free configuration with explicit production defaults.
- Production CORS isolation.
- External Redis support for managed providers.
- A unified GitHub Actions workflow that runs the security checks, publishes the API, and FTP-deploys it to MonsterASP only from `master`.
- A full deployment runbook and updated operational documentation.
- No tracked bootstrap credential file and no credential file in publish output.

**Verification completed:** Release build with 0 errors, 485/485 tests passing, a production-like smoke test covering seeding/idempotency/password safety/health checks, and successful framework-dependent and self-contained `win-x86` publishes.

**Not completed:** the live MonsterASP deployment, because the required credentials, host values, database, Redis instance, and frontend origin were not available. The manual steps in section 9 are required before the first production deployment can be considered complete.

---

## 12. Unified Security + CI/CD Workflow (FTP Deployment)

> This section supersedes the Web Deploy details in sections 2, 4, 6, 7, 9, and 10. The earlier revision described a separate `deploy.yml` using Web Deploy. The current repository has a single workflow, `.github/workflows/security.yml`, and no `deploy.yml`.

### 12.1 Final workflow layout

| File | Status |
| --- | --- |
| `.github/workflows/security.yml` | **Modified** — existing security/CI jobs plus `publish` and `deploy` jobs |
| `.github/workflows/deploy.yml` | **Deleted** — its publish/deploy role was migrated into `security.yml` |

Preserved from the original security workflow:

- Triggers (`push`, `pull_request`, `workflow_dispatch`) and the existing branch filters, extended with `main`.
- `permissions: contents: read`.
- Workflow-level `concurrency` (`${{ github.workflow }}-${{ github.ref }}`, `cancel-in-progress: true`).
- `verify`, `dependency-security`, `secret-scanning`, and `docker-validation` jobs and all their steps.
- Test execution verification, TRX artifact upload, vulnerable-package scan, Gitleaks scan, and Docker build.

### 12.2 Publish job

- **Project:** `src/MechanicShop.Api/MechanicShop.Api.csproj` (the API only; no test projects).
- **SDK:** `dotnet-version: '10.0.x'`, matching the repository's `net10.0` target.
- **Configuration:** `Release`.
- **Runtime:** `win-x86`, self-contained, matching MonsterASP's IIS app pools and the earlier verified publish.
- **Output directory:** `./publish/`.
- **Commands:**

  ```text
  dotnet restore src/MechanicShop.Api/MechanicShop.Api.csproj --runtime win-x86
  dotnet publish src/MechanicShop.Api/MechanicShop.Api.csproj \
    --configuration Release --no-restore \
    --runtime win-x86 --self-contained true --output publish
  ```

- **Output verification:** the job fails unless `publish/` exists and contains `MechanicShop.Api.exe`, `MechanicShop.Api.dll`, `web.config` with `hostingModel="InProcess"`, `appsettings.json`, and `appsettings.Production.json`.
- **Artifact:** `api-publish`, uploaded with `if-no-files-found: error` and a 7-day retention.
- **Dependencies:** `needs: [verify, dependency-security, secret-scanning, docker-validation]`.
- **Condition:** `github.event_name == 'push' && github.ref == 'refs/heads/master'`.

### 12.3 FTP deployment job

- **Hosting details:**
  - Website domain: `mechanicshop-api.runasp.net`
  - FTP server: `site112955.siteasp.net`
  - Port: `21`
  - Protocol: `ftp`
  - Remote directory: `./wwwroot/`
- **Action:** `SamKirkland/FTP-Deploy-Action`, pinned to commit `8e83cea8672e3fbcbb9fdafff34debf6ae4c5f65` (tag `v4.3.5`).
- **Secrets:** `FTP_USERNAME`, `FTP_PASSWORD`, read from the `production` environment (or repository secrets).
- **Sequence:**
  1. Validate that both secrets are non-empty; fail with a clear `::error::` message otherwise. Values are never printed.
  2. Download the `api-publish` artifact into `./publish/` and verify it.
  3. Create `offline/app_offline.htm` with a maintenance message.
  4. Upload it to `wwwroot/app_offline.htm`.
  5. Wait 20 seconds for IIS to unload the application and release file locks.
  6. Synchronize `./publish/` to `./wwwroot/` with `dangerous-clean-slate: false`, excluding `app_offline.htm` and the action state files.
  7. Remove `wwwroot/app_offline.htm` to bring the site back online.
- **Non-destructive synchronization:** `dangerous-clean-slate: false` is used deliberately. The action never wipes `wwwroot`, so hosting files, persistent uploads, and unrelated files are preserved. The API does not write uploads to disk, but the setting protects them if that changes.
- **Cleanup guarantee:** the removal step uses `if: always() && steps.ftp-credentials.outcome == 'success'`, so it runs even when the FTP sync fails. The Python `ftplib` cleanup changes into `wwwroot`, lists the directory, and deletes `app_offline.htm` only when present. A failure to connect, change directory, or delete exits non-zero, so the job cannot report success while the site is left offline.
- **Runner:** `ubuntu-latest` (the publish artifact is platform-independent).
- **Environment:** `production`, so environment protection rules and secrets apply.
- **Dependencies:** `needs: [verify, dependency-security, secret-scanning, docker-validation, publish]`.
- **Condition:** `github.event_name == 'push' && github.ref == 'refs/heads/master'`.

### 12.4 Deployment conditions

Deployment runs only when all of the following are true:

- The event is `push`.
- The branch is `master` (`refs/heads/master`).
- `verify` (build and tests) succeeded.
- `dependency-security` succeeded.
- `secret-scanning` succeeded.
- `docker-validation` succeeded.
- `publish` succeeded.

It never runs on pull requests, pushes to `develop` or any other branch, or a manual `workflow_dispatch` (even on `master`, because the event is not `push`). Because the deploy job lists every prerequisite in `needs`, a failed or skipped prerequisite prevents deployment; no `always()` condition is used at job level.

### 12.5 Required GitHub secrets

| Secret | Purpose |
| --- | --- |
| `FTP_USERNAME` | MonsterASP FTP login. |
| `FTP_PASSWORD` | MonsterASP FTP password. |

The earlier Web Deploy secrets (`WEBSITE_NAME`, `SERVER_COMPUTER_NAME`, `SERVER_USERNAME`, `SERVER_PASSWORD`) are no longer referenced by any workflow.

### 12.6 Verification performed (local only)

- The workflow YAML parses successfully with PyYAML.
- The parsed structure confirms triggers (`push`, `pull_request`, `workflow_dispatch`), branch filters (`main`, `master`, `develop`), `permissions`, `concurrency`, and six jobs (`verify`, `dependency-security`, `secret-scanning`, `docker-validation`, `publish`, `deploy`).
- The existing job steps were compared before and after the change; all original steps are present.
- `git diff` was reviewed to confirm the existing jobs are unchanged apart from the added `main` branch.
- Only `.github/workflows/security.yml` remains in `.github/workflows/`; `deploy.yml` was removed.

**Not verified:** no GitHub Actions run and no live MonsterASP FTP deployment were performed. The workflow has not been executed on GitHub, and the FTP host, credentials, and remote path were not exercised.

### 12.7 Troubleshooting FTP failures

| Symptom | Check |
| --- | --- |
| `FTP_USERNAME secret is not configured` | Add `FTP_USERNAME` as a `production` environment or repository secret. |
| `FTP_PASSWORD secret is not configured` | Add `FTP_PASSWORD` the same way. |
| FTP login fails | Confirm `site112955.siteasp.net`, port `21`, protocol `ftp`, and that the FTP account is enabled. |
| Files land in the wrong directory | The remote directory is `./wwwroot/`; confirm the FTP account root contains `wwwroot`. |
| Site stays on the maintenance page | The run was cancelled or cleanup failed. Delete `wwwroot/app_offline.htm` over FTP, then re-run. |
| Publish verification fails on `appsettings.Production.json` | Commit `src/MechanicShop.Api/appsettings.Production.json`; the publish job requires it. |
| Stale DLLs remain on the server | `dangerous-clean-slate` is intentionally `false`. Remove obsolete files manually if a publish output changes file names. |

### 12.8 Limitations and open items

- **Branch naming:** the repository's default branch is `master` (`origin/HEAD`), so the deployment condition targets `refs/heads/master`. A push to any other branch runs only the security checks. If production later moves to a different branch, update the condition in both the `publish` and `deploy` jobs.
- **Cancellation:** the workflow-level `concurrency` uses `cancel-in-progress: true`. A newer run on the same ref can cancel an in-progress deployment, which may leave `app_offline.htm` on the server. Remove it over FTP before retrying.
- **FTP path:** the `./wwwroot/` remote path follows the task specification. Confirm the FTP account root layout in the MonsterASP Control Panel.
- **Committed configuration:** `src/MechanicShop.Api/appsettings.Production.json` must be committed for the publish verification to pass.
- **No live test:** the unified workflow and FTP deployment have not been executed against MonsterASP.
