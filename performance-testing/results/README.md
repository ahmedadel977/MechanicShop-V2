# Performance Results

Store local k6 summaries in this directory. Generated results are ignored by Git; keep secrets, raw tokens, and production data out of result files.

## Before and after comparison

| Metric | Baseline | After optimization |
|---|---:|---:|
| Average latency | | |
| Median latency | | |
| P90 latency | | |
| P95 latency | | |
| P99 latency | | |
| Throughput (requests/s) | | |
| Error rate | | |
| API CPU usage | | |
| API memory usage | | |

Keep this comparison empty until an optimization run is completed. This investigation does not include an optimization run. Completed findings are documented in [performance-report.md](performance-report.md), separate from this README.

Generated k6 summary JSON files remain local and are ignored by Git.

## Reproducibility record

Record the following with each result:

- Date, commit, and test environment.
- Windows host CPU, memory, and Docker Desktop resource limits.
- Compose image versions and API build configuration.
- Test script, endpoint, VUs, stages, and duration.
- Thresholds and whether they passed.
- Grafana dashboard time range and `test_run` tag.
- Any unavailable telemetry or test limitations.
