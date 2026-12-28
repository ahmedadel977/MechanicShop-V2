# Bottleneck Analysis Guide

Do not label a component as a bottleneck until measurements correlate with the test workload. Save the baseline first, then compare the same endpoint, data, VUs, duration, and host limits.

## CPU

- Observe API process CPU time from the `mechanicshop.process.cpu.time` metric, converted to a rate in CPU cores. Container CPU percentage is unavailable until container-level telemetry is approved and configured.
- A sustained rise in CPU per request while request rate is stable can indicate CPU work. Check traces and profiles before changing code.
- Check ThreadPool queue length, worker count, and scheduling delay if available. Current dashboards do not export .NET ThreadPool metrics.
- Use `dotnet-counters` or a profiler against a local API process to confirm CPU-heavy methods. Record the tool, interval, and workload.

## Database

- Current Prometheus configuration does not expose SQL Server query, wait, lock, connection-pool, CPU, or memory metrics.
- API HTTP duration and health-check status do not identify SQL query duration. Use SQL Server DMVs or an approved SQL exporter with a least-privilege monitoring login.
- Inspect query plans and logical reads for scans or missing indexes. Compare query duration and row counts; inspect EF logs or traces for repeated queries that could indicate N+1 behavior.
- Investigate connection-pool pressure using pool counters, active connections, timeouts, and SQL waits. Do not infer a pool issue from latency alone.

## Memory

- API process working set is exported as a byte gauge. Track it over a sustained test and compare after traffic returns to baseline.
- A steadily growing working set is evidence to investigate, not proof of a leak. Correlate with allocation rate, GC heap size, Gen 2 collections, and retained-object profiles.
- Container memory limits and SQL Server process memory are not currently scraped. Record Docker Desktop resource limits with every run.

## Network and application

- Compare `http_req_duration` with `http_req_waiting`, connection, TLS, and receiving times. A difference between total duration and waiting time can point toward client-side or network work.
- Use distributed traces to identify dependency spans and serialization or external-service delays. The existing Collector sends traces to Seq.
- Check HTTP error rate, timeout counts, and active requests alongside latency. High latency without CPU saturation can indicate I/O waits, dependency delay, or lock contention.

## Evidence standard

State the time range, run tag, endpoint, VUs, request rate, percentiles, error rate, and correlated resource or trace evidence. Keep hypotheses separate from measured findings. Do not optimize application behavior as part of this investigation.
