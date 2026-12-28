# Send k6 metrics to the OTLP/gRPC receiver published by the local Collector.
$env:K6_OTEL_SERVICE_NAME = 'mechanicshop-k6'
$env:K6_OTEL_METRIC_PREFIX = 'k6_'
$env:K6_OTEL_EXPORTER_PROTOCOL = 'grpc'
$env:K6_OTEL_GRPC_EXPORTER_ENDPOINT = '127.0.0.1:4317'
$env:K6_OTEL_GRPC_EXPORTER_INSECURE = 'true'
$env:K6_OTEL_EXPORT_INTERVAL = '1s'
$env:K6_OTEL_FLUSH_INTERVAL = '1s'
