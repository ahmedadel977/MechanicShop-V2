# MechanicShop Local Performance Test Report

**Run date:** 2026-12-28

**Target:** Local API instance on port `7170`, backed by the separate `MechanicShopPerformanceDb` database

**Workload:** Read-only `GET /api/v1/workorders?page=1&pageSize=20`

**Tool:** k6 `v2.4.0` on Windows

## Environment

- Host processor: 13th Gen Intel Core i7-13650HX, 20 logical processors.
- Host memory: 23.7 GiB.
- Docker engine resources: 20 CPUs and 11.5 GiB memory.
- The performance API and database were isolated from the existing development database.
- Each run used one authenticated test account. Credentials are not included in this report.

## Results

| Scenario | Run | Maximum VUs | Think time | Requests | Request rate | P95 | Failed requests | Successful checks | Thresholds |
|---|---|---:|---:|---:|---:|---:|---:|---:|---|
| Baseline | `baseline-01` | 1 | 1 s | 11 | 1.02 req/s | 198.26 ms | 0.00% | 100.00% | Pass |
| Load | `load-01` | 10 | 1 s | 1,647 | 3.92 req/s | 7.22 ms | 62.42% | 37.55% | Fail |
| Load | `load-02` | 10 | 8 s | 211 | 0.50 req/s | 7.50 ms | 0.00% | 100.00% | Pass |
| Stress | `stress-01` | 30 | 1 s | 3,373 | 12.48 req/s | 6.14 ms | 86.87% | 13.11% | Fail |
| Spike | `spike-01` | 20 | 1 s | 1,453 | 12.03 req/s | 6.89 ms | 87.06% | 12.88% | Fail |

The baseline total includes one authentication request and ten WorkOrders requests. P95 values are for the tagged WorkOrders endpoint.

## Interpretation

The API has a configured global rate limit of 100 requests per minute. Load-01, Stress, and Spike exceeded this limit. Their high failure rates and low P95 values primarily reflect fast request rejection; these runs do not establish SQL Server capacity or an application failure point. Load-02 stayed under the configured limit and passed its request, check, and latency thresholds.

The API health endpoint remained healthy after the completed scenarios. This confirms the process remained available, but it does not quantify per-request recovery after the spike.

Soak was not run. The user asked to skip it, so no long-duration memory or resource trend is available.

## Observability limits

- API HTTP metrics, process CPU time, process working-set memory, and Redis server metrics are available through the existing telemetry pipeline.
- SQL Server query and server-resource metrics were not exposed during these runs.
- Container-level CPU and memory samples were unavailable.
- No optimization run was performed, so there is no before-and-after comparison.

## Reproducibility

The k6 test scripts, scenario settings, thresholds, and Grafana dashboard are in this repository. Raw k6 summary JSON files are generated locally and ignored by Git. In Grafana, select the run with the `test_run` variable and use a time range containing the run.
