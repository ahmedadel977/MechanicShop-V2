# Single Points of Failure

The Compose stack is a single-host local development environment. It configures one instance of each service and does not provide high availability or automatic failover.

| Component | Role | Failure impact and current recovery |
|---|---|---|
| API | Serves HTTP requests and SignalR | A single API container means no serving instance remains if it stops. Compose uses `restart: unless-stopped`; it does not provide traffic failover. |
| SQL Server | Primary persistent application store | A single SQL Server container and local named volume have no replica or failover. API health checks SQL readiness; database-dependent requests cannot be relied on while SQL is unavailable. |
| Redis | L2 cache and Redis-backed application services | One Redis instance with AOF and a local volume has no replica. API health checks Redis. Cache behavior during Redis failure must be tested before claiming fallback. |
| OpenTelemetry Collector | Receives API traces/metrics and k6 metrics | One Collector is the only configured telemetry receiver/export path. Its failure interrupts telemetry ingestion; it is not an API request router. |
| Prometheus | Scrapes and stores metrics for 15 days | One Prometheus instance and local volume have no replicated storage. During downtime, samples are unavailable for the missed interval. |
| Grafana | Queries Prometheus and renders dashboards | One Grafana instance has no redundant UI. Its failure affects visualization, not API request handling. |
| Seq | Receives application traces/log events | One Seq instance and local volume have no replica. Logging/trace availability during failure depends on sink behavior and should be verified separately. |

The SQL Server and Redis data volumes support persistence across ordinary container replacement, but they do not provide host-level redundancy. This document records architecture limits only; it does not implement replication, clustering, or failover.
