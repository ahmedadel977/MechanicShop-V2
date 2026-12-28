# MechanicShop Performance Testing

This folder contains Windows-hosted k6 tests for the existing MechanicShop API. The API, SQL Server, Redis, OpenTelemetry Collector, Prometheus, and Grafana run in Docker Compose.

## Requirements

- Windows with k6 installed (`k6 version` should succeed).
- The local Compose stack running and healthy.
- A test account with active-branch access for the authenticated WorkOrders endpoint, or a short-lived JWT supplied through `TEST_TOKEN`.

Install k6 with winget if it is not installed:

```powershell
winget install --id GrafanaLabs.k6 --exact --source winget
```

## Configure the test environment

Run these commands in the PowerShell session used to launch k6. Do not put credentials or tokens in repository files:

```powershell
$env:BASE_URL = 'https://localhost:7169'
$env:TEST_ENVIRONMENT = 'local'
$env:THINK_TIME_SECONDS = '1'
$env:TEST_USERNAME = Read-Host 'Test account email'
$securePassword = Read-Host 'Test account password' -AsSecureString
$env:TEST_PASSWORD = [Net.NetworkCredential]::new('', $securePassword).Password
Remove-Variable securePassword
. .\performance-testing\k6\configure-otel.ps1
```

Alternatively, set `TEST_TOKEN` to a valid access token and omit the username and password. The token is never printed by the scripts. Tokens must remain valid for the full run; the default soak duration is 15 minutes.

## Test order

Start with the baseline. It authenticates once in k6 setup and performs ten read-only requests to `GET /api/v1/workorders?page=1&pageSize=20` with one VU. The account must have active-branch access.

```powershell
k6 run --out opentelemetry --tag test_run=baseline-example .\performance-testing\k6\baseline.js --summary-export .\performance-testing\results\baseline-example.json
```

Only after the baseline succeeds, run the other scenarios individually:

```powershell
k6 run --out opentelemetry --tag test_run=load-example .\performance-testing\k6\load-test.js --summary-export .\performance-testing\results\load-example.json
k6 run --out opentelemetry --tag test_run=stress-example .\performance-testing\k6\stress-test.js --summary-export .\performance-testing\results\stress-example.json
k6 run --out opentelemetry --tag test_run=spike-example .\performance-testing\k6\spike-test.js --summary-export .\performance-testing\results\spike-example.json
k6 run --out opentelemetry --tag test_run=soak-example .\performance-testing\k6\soak-test.js --summary-export .\performance-testing\results\soak-example.json
```

Stress, spike, and soak tests are manual only. Run them only against the local environment and inspect Grafana and container health before increasing load. Never run them against production.

## Configuration variables

See [testing strategy](docs/testing-strategy.md) for the scenario and threshold variables. The default P95, P99, and error-rate thresholds are provisional until repeatable baseline results are collected.

## Metrics pipeline

k6 on Windows exports OTLP/gRPC to `127.0.0.1:4317`. The existing OpenTelemetry Collector exposes those metrics on `9464` for the existing Prometheus scrape job. Grafana uses the provisioned Prometheus data source. This uses the existing Collector rather than the deprecated k6 Prometheus Remote Write output.

Open Grafana at [http://localhost:3000](http://localhost:3000). Prometheus is at [http://localhost:9090](http://localhost:9090). See [results/README.md](results/README.md) for the comparison template and [results/performance-report.md](results/performance-report.md) for the completed local test report.

## Current limitations

- The API exports HTTP metrics, process CPU time, and process working-set memory through its existing OpenTelemetry pipeline. CPU is reported as process CPU cores, not host-normalized percent.
- The Redis exporter provides Redis server metrics.
- SQL Server query or server-resource metrics are not currently exposed. The existing API health check verifies SQL connectivity but is not a SQL performance metric.
- Container-level CPU and memory metrics require a container monitor. The privileged cAdvisor setup was blocked by automatic approval review because it mounts host and Docker resources; it was not started.
- Completed local test findings are kept in [results/performance-report.md](results/performance-report.md), separate from README files.

See [bottleneck analysis](docs/bottleneck-analysis.md) and [single points of failure](docs/single-points-of-failure.md) for investigation guidance and architecture limits.
