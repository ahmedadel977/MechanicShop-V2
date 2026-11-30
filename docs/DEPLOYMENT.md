# Production Deployment (MonsterASP.NET)

This guide covers the production deployment of the MechanicShop API to MonsterASP.NET with an MSSQL database and an external Redis instance (for example Upstash). Deployment is handled by the unified [`.github/workflows/security.yml`](../.github/workflows/security.yml) workflow, which runs the security checks, builds and tests the solution, publishes the API, and deploys it over FTP.

No credential values are included here. Replace every `<...>` placeholder with the value from your own MonsterASP, Redis, and frontend accounts. The FTP username and password are stored only in GitHub Secrets.

## 1. What the workflow does

`.github/workflows/security.yml` runs on pushes and pull requests to `main`, `master`, and `develop`, and can also be started manually.

For every run it executes the existing security and CI jobs:

1. `verify` — restores, builds in `Release`, runs the full test suite, verifies that tests actually executed, and uploads TRX results.
2. `dependency-security` — scans NuGet packages for known vulnerabilities.
3. `secret-scanning` — runs Gitleaks over the repository.
4. `docker-validation` — builds the API Docker image.

When the event is a **push to `master`**, two additional jobs run after all of the above succeed:

5. `publish` — restores and publishes only `src/MechanicShop.Api/MechanicShop.Api.csproj` as a self-contained `win-x86` application into `./publish/`, verifies the output, and uploads it as the `api-publish` artifact.
6. `deploy` — downloads the artifact and deploys it to MonsterASP over FTP:
   - validates the FTP secrets;
   - uploads `app_offline.htm` to take the site offline;
   - waits for IIS to release file locks;
   - synchronizes `./publish/` to `./wwwroot/` without deleting unrelated files;
   - removes `app_offline.htm` to bring the site back online, even if the sync failed.

The application starts with `ASPNETCORE_ENVIRONMENT=Production`, applies EF Core migrations, and seeds idempotent business data. Test accounts are never created in Production.

## 2. Prerequisites

- A MonsterASP.NET website with the domain `mechanicshop-api.runasp.net`.
- An MSSQL database on the same plan.
- FTP access to the site: server `site112955.siteasp.net`, port `21`, protocol `ftp`, website root `wwwroot`.
- A Redis instance reachable over TLS (Upstash or another provider).
- The production frontend origin (an `https://` URL).
- A company manager email and a strong initial password.
- GitHub repository or `production` environment secrets for FTP.

## 3. MonsterASP website and database

1. Create or confirm the website and the MSSQL database on the same MonsterASP plan.
2. In the Control Panel, open **Websites → your website → Scripting** and select **.NET 10**.
3. Keep the hosting model **InProcess** (the project sets `AspNetCoreHostingModel=InProcess` and MonsterASP recommends it).
4. Confirm the FTP account details in the Control Panel:
   - FTP server: `site112955.siteasp.net`
   - Port: `21`
   - Protocol: `ftp` (plain FTP, not FTPS)
   - Website root: `wwwroot`
5. Open the database's **Users → Connection string** page and copy the **Local access** string for the API. Local access uses `Encrypt=False` because the traffic stays inside MonsterASP's network. Use the **Remote access** string only from your computer or another host.

   Local (API hosted on MonsterASP):

   ```text
   Server=<local-server>;Database=<database>;User Id=<user>;Password=<strong-password>;Encrypt=False;MultipleActiveResultSets=True;
   ```

   Remote (development or external tools):

   ```text
   Server=<database>.public.databaseasp.net;Database=<database>;User Id=<user>;Password=<strong-password>;Encrypt=True;TrustServerCertificate=True;MultipleActiveResultSets=True;
   ```

   If your security policy requires certificate validation, use `TrustServerCertificate=False` with the host name shown in the Control Panel. Do not connect with an IP address.

6. After the certificate is issued, enable **HTTPS** and **HTTPS Redirect** on the website's HTTPS page. The edge handles HTTP-to-HTTPS redirection; the application does not need to guess the public HTTPS port.

## 4. Redis (Upstash or compatible)

Create the Redis database and copy its TLS connection URL. The application accepts both common forms:

```text
rediss://default:<password>@<host>:<port>
```

or the StackExchange.Redis form:

```text
<host>:<port>,password=<password>,ssl=True,abortConnect=False
```

`redis://` and `rediss://` URLs are normalized at startup; `rediss://` enables TLS. The `/health` endpoint checks Redis connectivity, so a wrong URL or token is visible immediately.

Choose a region close to the MonsterASP server to keep cache latency low.

## 5. MonsterASP environment variables

In **Websites → your website → Scripting → Environment variables**, add the following. ASP.NET Core maps `__` to configuration nesting and environment variables override `appsettings.json`.

| Name | Value |
| --- | --- |
| `ASPNETCORE_ENVIRONMENT` | `Production` |
| `ConnectionStrings__DefaultConnection` | The **Local access** MSSQL string from section 3. |
| `ConnectionStrings__Redis` | The Upstash `rediss://` URL or StackExchange.Redis string. |
| `JwtSettings__Secret` | A random secret of at least 32 UTF-8 bytes. Generate a unique value for production. |
| `JwtSettings__Issuer` | `MechanicShop` (or your stable issuer value). |
| `JwtSettings__Audience` | `MechanicShop.Client` (or your stable audience value). |
| `JwtSettings__TokenExpirationInMinutes` | `60` (1–1440). |
| `AppSettings__ProductionAllowedOrigins__0` | The production frontend origin, for example `https://<frontend-domain>`. Must be HTTPS and not localhost. Add `__1`, `__2`, ... for more origins. |
| `Bootstrap__CompanyManagerEmail` | The initial company manager email. |
| `Bootstrap__CompanyManagerPassword` | A strong password of at least 12 characters for the first deployment. |

Optional:

| Name | Value |
| --- | --- |
| `Database__ApplyMigrationsOnStartup` | `true` (default). Set `false` only if migrations are applied by a separate release step. |
| `Database__SeedOnStartup` | `true` (default). Set `false` to skip seeding. |
| `Database__ResetOnStartup` | Never set this to `true` in Production. The application refuses destructive resets outside Development/Testing. |
| `Serilog__WriteTo__1__Args__serverUrl` | A reachable Seq URL if you use Seq. The default `http://ops.seq:5341` is a local Compose address and is unreachable on MonsterASP; the sink fails in the background without stopping the API. |

Notes:

- `JwtSettings__Secret` must be at least 32 UTF-8 bytes; the application validates this at startup.
- Production CORS origins are filtered to `https://` non-loopback URLs. An empty list blocks browser cross-origin calls until you configure the frontend origin.
- `Bootstrap__CompanyManagerPassword` is used only when the account does not exist. On later starts the existing account is left unchanged; the password is never overwritten in Production.
- Keep the bootstrap secret in place or remove it after the first successful deployment. Removing it later only logs a warning and skips the bootstrap.

## 6. GitHub environment and secrets

1. In GitHub, open **Settings → Environments** and create `production`. Add protection rules if required (for example, required reviewers).
2. Add these secrets to the `production` environment (or to the repository, if you do not use environment-scoped secrets):

   - `FTP_USERNAME`
   - `FTP_PASSWORD`

3. The deploy job uses `environment: production`, so environment secrets and approvals apply to it.
4. Never print or commit the FTP credentials. The workflow only checks that they are non-empty and passes them to the FTP action through `env` and `with` values, which GitHub masks in logs.

The `security.yml` workflow runs restore, build, tests, dependency scanning, secret scanning, and a Docker build on pushes and pull requests to `main`, `master`, and `develop`. Publishing and deployment run only on a push to `master`.

## 7. First deployment

1. Rotate any credentials that were ever committed or shared. In particular, rotate the MSSQL password and the company manager password. If the committed email is no longer appropriate, use a different company manager email.
2. Set the MonsterASP environment variables from section 5.
3. Add the GitHub secrets from section 6.
4. Push to `master`. A manual workflow run only executes the security checks; deployment requires a push event.
5. Wait for `verify`, `dependency-security`, `secret-scanning`, and `docker-validation` to pass. The `publish` job only runs after all four succeed, and the `deploy` job only runs after `publish` succeeds.
6. Open `https://mechanicshop-api.runasp.net/health`. A healthy response looks like:

   ```json
   {"status":"Healthy","checks":[{"name":"sqlserver","status":"Healthy"},{"name":"redis","status":"Healthy"}]}
   ```

7. Verify the seeded data. The first Production start creates:

   | Data | Expected count |
   | --- | --- |
   | Branches | 2 |
   | Identity roles | 2 (`Manager`, `Labor`) |
   | Labor employees | 4 |
   | Company manager employees | 1 |
   | Employee branch memberships | 8 |
   | Customers | 2 |
   | Vehicles | 4 |
   | Repair tasks | 10 |
   | Parts | 12 |
   | Work orders | 4 |
   | Test accounts (`@localhost`) | 0 |

8. Sign in with the company manager email and password. Change the password through the application's password-change flow, then remove `Bootstrap__CompanyManagerPassword` from MonsterASP if you do not want the initial value retained.
9. Configure the frontend origin in `AppSettings__ProductionAllowedOrigins__0` and test a browser request from the frontend. CORS failures are visible in the browser console and in the API logs.
10. Confirm HTTPS and HTTPS Redirect are enabled on the MonsterASP HTTPS page.

## 8. Ongoing deployments

- Push to `master`. Pushes to `main`, `develop`, and feature branches run the security checks but never publish or deploy, and a manual run never deploys.
- The workflow runs the full test suite before publishing. A failed security job or test prevents publishing and deployment.
- The deploy job uploads `wwwroot/app_offline.htm` first, waits 20 seconds for IIS to unload the application, then synchronizes the published files, and finally removes `app_offline.htm`.
- The FTP action runs with `dangerous-clean-slate: false`, so it never wipes `wwwroot`. Files that are not part of the publish output are left untouched. Persistent uploads and hosting files are preserved.
- `app_offline.htm` is excluded from the normal synchronization, so the maintenance page is not overwritten by the publish output.
- The cleanup step uses `if: always()` (guarded by successful credential validation), so the maintenance page is removed even when the FTP sync fails. If cleanup fails, the job fails rather than reporting success.
- EF Core migrations are applied at startup by default. Back up the database before deploying schema changes. For multi-instance deployments, set `Database__ApplyMigrationsOnStartup=false` and apply migrations as a separate controlled step to avoid concurrent migration attempts.
- The workflow-level concurrency group cancels an in-progress run when a newer run starts for the same ref. Avoid pushing again while a deployment is running; a cancelled run may leave `app_offline.htm` on the server. If that happens, delete `wwwroot/app_offline.htm` over FTP.

## 9. Verification queries

Use MonsterASP's WebMSSQL, SQL Server Management Studio with the remote connection string, or another approved client. Read-only checks:

```sql
SELECT 'Branches' AS Entity, COUNT(*) AS [Count] FROM Branches
UNION ALL SELECT 'Roles', COUNT(*) FROM AspNetRoles
UNION ALL SELECT 'Users', COUNT(*) FROM AspNetUsers
UNION ALL SELECT 'Employees', COUNT(*) FROM Employees
UNION ALL SELECT 'Memberships', COUNT(*) FROM EmployeeBranchMemberships
UNION ALL SELECT 'Customers', COUNT(*) FROM Customers
UNION ALL SELECT 'Vehicles', COUNT(*) FROM Vehicles
UNION ALL SELECT 'RepairTasks', COUNT(*) FROM RepairTasks
UNION ALL SELECT 'Parts', COUNT(*) FROM Parts
UNION ALL SELECT 'WorkOrders', COUNT(*) FROM WorkOrders;

SELECT Email FROM AspNetUsers;
```

Expected: one Production user (the company manager) and no `@localhost` test accounts.

## 10. Security checklist

- The previous MSSQL password was present in the uncommitted working configuration. The company manager credential file was committed to Git in `fd8db6a`. Treat both as compromised and rotate them. Consider purging the company manager file from history with `git filter-repo` and a coordinated force-push; rotation is required even if history is purged.
- Never commit `appsettings.Production.json` values, `.env` files, FTP passwords, JWT secrets, Redis tokens, or SMTP credentials.
- Store `FTP_USERNAME` and `FTP_PASSWORD` only as GitHub Secrets. Do not place them in workflow files, documentation, or logs.
- Use a unique JWT signing secret for production. Do not reuse the Development secret.
- Keep the MonsterASP environment variables masked; do not paste them into tickets or logs.
- Do not enable `Database__ResetOnStartup` in Production. The application refuses it, but the setting should never be present.
- Keep the database backup and restore procedure current before schema changes.
- Review the `security.yml` dependency and secret-scanning results before merging to `master`.

## 11. Troubleshooting

| Symptom | Check |
| --- | --- |
| Deploy job fails with `FTP_USERNAME secret is not configured` | Add `FTP_USERNAME` as a `production` environment secret (or repository secret) and confirm the job uses `environment: production`. |
| Deploy job fails with `FTP_PASSWORD secret is not configured` | Add `FTP_PASSWORD` the same way. Never print the value. |
| FTP login fails | Confirm the server is `site112955.siteasp.net`, port `21`, protocol `ftp`, and that the FTP account is enabled in the MonsterASP Control Panel. |
| Files upload to the wrong directory | The remote directory is `./wwwroot/`. Confirm the FTP account root contains `wwwroot`. |
| Site returns HTTP 500 after deployment | Open MonsterASP's website logs. Confirm the .NET 10 runtime, the `web.config` `hostingModel="InProcess"`, and the environment variables. |
| Site stays on the maintenance page | The cleanup step may have been cancelled. Delete `wwwroot/app_offline.htm` over FTP and re-run the deployment. |
| Database connection fails | Use the **Local access** string for the API on MonsterASP (`Encrypt=False`). Do not use the remote public host from inside the website. |
| Redis health is unhealthy | Verify the Upstash URL/token, TLS (`rediss://`), and that the Redis instance allows connections from MonsterASP. |
| Browser CORS error | Set `AppSettings__ProductionAllowedOrigins__0` to the exact `https://` frontend origin and restart the application. |
| Publish job fails on `appsettings.Production.json` | Ensure `src/MechanicShop.Api/appsettings.Production.json` is committed; the publish verification requires it. |
| Startup fails with a JWT validation error | Set `JwtSettings__Secret` to at least 32 UTF-8 bytes and provide non-empty issuer/audience values. |
