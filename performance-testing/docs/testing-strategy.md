# Testing Strategy

## Scope and endpoints

Tests run from Windows against the existing API at `https://localhost:7169`. The public `GET /health` endpoint checks application readiness, including SQL Server and Redis. The authenticated workload uses `GET /api/v1/workorders?page=1&pageSize=20`; the controller requires JWT authentication and the `ActiveBranchAccess` policy. Use a dedicated local account with an active branch. No write or delete routes are included.

The baseline uses one VU and ten read-only iterations by default. Run and review it before load, stress, spike, or soak. Each scenario is a separate script and is never launched by another script.

## Environment variables

| Variable | Default | Purpose |
|---|---|---|
| `BASE_URL` | `https://localhost:7169` | API origin |
| `TEST_USERNAME` | empty | Email sent as the API `Email` field |
| `TEST_PASSWORD` | empty | Password sent only to the token endpoint |
| `TEST_TOKEN` | empty | Optional bearer token; takes precedence over login |
| `TEST_ENVIRONMENT` | `local` | Grafana environment label |
| `THINK_TIME_SECONDS` | `1` | Pause between WorkOrders reads |
| `BASELINE_ITERATIONS` | `10` | Baseline read count |
| `BASELINE_MAX_DURATION` | `2m` | Baseline safety limit |
| `LOAD_MAX_VUS` | `10` | Load test maximum VUs |
| `LOAD_RAMP_UP` | `2m` | Load ramp duration |
| `LOAD_HOLD` | `2m` | Load stage duration |
| `LOAD_RAMP_DOWN` | `1m` | Load ramp-down duration |
| `STRESS_MAX_VUS` | `30` | Stress test ceiling; increase only after local review |
| `STRESS_STEP_DURATION` | `1m` | Duration for each stress stage |
| `SPIKE_BASE_VUS` | `1` | VUs before and after the spike |
| `SPIKE_MAX_VUS` | `20` | VUs at the spike |
| `SPIKE_RAMP_DURATION` | `10s` | Spike ramp duration |
| `SPIKE_DURATION` | `10s` | Rise and recovery duration |
| `SPIKE_HOLD_DURATION` | `1m` | Time at peak VUs |
| `SPIKE_RECOVERY_DURATION` | `10s` | Return duration |
| `SPIKE_SETTLE_DURATION` | `30s` | Post-spike observation |
| `SOAK_VUS` | `5` | Soak VUs |
| `SOAK_DURATION` | `15m` | Soak duration |
| `THRESHOLD_P95_MS` | `1000` | Provisional P95 limit in milliseconds |
| `THRESHOLD_P99_MS` | `2000` | Provisional P99 limit in milliseconds |
| `THRESHOLD_ERROR_RATE` | `0.01` | Provisional maximum failed-request fraction |

Thresholds are starting values, not service objectives. Revisit them after repeatable baseline runs.

## k6 metrics

k6 reports `http_req_duration`, `http_req_waiting`, `http_req_failed`, `http_reqs`, `iteration_duration`, `iterations`, `vus`, and `checks`. The summaries include average, median, P90, P95, and P99 where applicable. The scripts tag the measured WorkOrders request separately from setup authentication so the latency thresholds apply to the endpoint under test.

Latency is elapsed time for an individual request. Average latency is the arithmetic mean and can hide a slow tail. P95 is the value at or below which 95% of requests completed; P99 describes the slowest one percent boundary. Throughput is completed requests per second. VUs are concurrent k6 workers; they are not the same as requests per second. Iterations are complete script cycles, each containing one WorkOrders request and the configured think time.

## Results and limits

The k6 OpenTelemetry output sends metrics to the existing Collector on `127.0.0.1:4317`; Prometheus scrapes the Collector on port `9464`. Use unique `test_run` tags to separate runs. The installed k6 version reports that its Prometheus Remote Write output is deprecated, so the existing OTLP path is used.

CPU, memory, SQL Server, and Redis telemetry must be distinguished by source. The API exports process CPU time and working-set memory; Redis exporter metrics are available. SQL Server query and server-resource metrics and container-level resource metrics are not currently available. A privileged cAdvisor deployment was blocked by the automatic approval reviewer. Do not treat the API health response time as SQL query latency.
