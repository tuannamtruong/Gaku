# Monitoring

| File | Role |
| --- | --- |
| `infra/k8s/monitoring/kube-prometheus-stack.values.yaml` | Helm values for Prometheus, Grafana, node-exporter and kube-state-metrics in the cluster |
| `infra/k8s/monitoring/docker-compose.yml` | Offline viewer on the laptop over the archived metrics |
| `infra/k8s/k8s.mk` | `monitoring_*` targets |
| `scripts/api-traffic.py` | Read-only traffic against the API, see [§5 Simulation](#5-simulation) |

## 1. Design

Prometheus and Grafana run inside each cluster (minikube, staging, production) from the
`kube-prometheus-stack` chart. Clusters are destroyed between uses, so before each destroy a TSDB
snapshot can be copied into an archive in local system.

| Alternative | Why not now |
| --- | --- |
| Amazon Managed Prometheus + managed scraper + Managed Grafana | Fixed collector fee. |
| In-cluster Prometheus with `remote_write` to Amazon Managed Prometheus | Keeps history in AWS instead of on the laptop. |
| Grafana Cloud free tier | 14-day retention, no bulk export, metrics stored by a third party |

## 2. What to watch

The apps use `prometheus-net.AspNetCore` with `METRICS_PORT` set to `9464` and name `metrics`. 
Every series carries `container`, `gaku-api` or `gaku-web`.

### 2.1 Metrics

| Question | Metric | Why |
| --- | --- | --- |
| How much traffic, on which route | `microsoft_aspnetcore_hosting_http_server_request_duration_count` by `http_route`, `http_response_status_code` | The load the HPA has to follow, and which endpoints are called |
| Which requests fail | `http_response_status_code=~"5.."`, by `http_route` and `error_type` | A 5xx is a Gaku bug, and `error_type` names the exception; see [§2.2 Queries](#22-queries) |
| How long users wait | `microsoft_aspnetcore_hosting_http_server_request_duration_bucket` and `_sum` | p95 from the buckets, mean from `_sum / _count`; the buckets are coarse, see [§2.2 Queries](#22-queries) |
| Is a pod falling behind | `microsoft_aspnetcore_hosting_http_server_active_requests` | Requests in flight pile up before the latency shows it |
| How Gaku uses Nominatim and Overpass | `system_net_http_http_client_request_duration_count` and `_bucket` by `server_address`, `http_response_status_code` | Nominatim allows 1 req/s and Overpass is a shared public instance: the rate per host shows whether Gaku stays below, 429 and 5xx show when they push back, the buckets how long a map request waits for them |
| How long the database takes | `npgsql_db_client_operation_duration_bucket`, `_sum`, `_count` | The part of the latency that grows with the data, such as the `ST_DWithin` query behind `/api/trails/nearby` |
| Is the connection pool full | `npgsql_db_client_connection_count` by `db_client_connection_state`, `npgsql_db_client_connection_max` | Requests wait for a connection once `used` reaches `max`. A gauge only catches the connections in use at the scrape, so with millisecond queries `used` stays near 0 until the pool is busy most of the time |
| How many Blazor sessions are open | `microsoft_aspnetcore_components_server_circuits_aspnetcore_components_circuit_active` on `gaku-web` | With InteractiveServer every open tab keeps a circuit and its component state in the Web pod's memory, so circuits, not requests, decide how far Web scales |
| Which exceptions are thrown | `system_runtime_dotnet_exceptions` by `error_type` | Also counts exceptions the app catches, which never become a 5xx |
| How much CPU | `container_cpu_usage_seconds_total` from cAdvisor | The HPA scales on it; per request it gives the capacity in [§2.3 Normal traffic](#23-normal-traffic). minikube reports it per pod without `container`, so select by `pod=~"gaku-api-.*"` |
| How hard the GC works | `system_runtime_dotnet_gc_heap_total_allocated`, `system_runtime_dotnet_gc_pause_time` | Allocation grows with the request rate, and every GC pause adds to the latency |
| Does a pod crash | `kube_pod_container_status_restarts_total` from kube-state-metrics | Crash loops and OOM kills; a restart also resets the app's counters to 0 |

`http_route` holds the route template, such as `/api/trails/{id:guid}`, so a query cannot select a single trail id. A
request that matches no route, such as `/api/does-not-exist`, carries no `http_route` but
`aspnetcore_request_is_unhandled="True"`.

### 2.2 Queries

```promql
# Traffic per route and status, without the probes
sum by (http_route, http_response_status_code) (rate(microsoft_aspnetcore_hosting_http_server_request_duration_count{container="gaku-api", http_route!="/api/health"}[2m]))

# 4xx share
sum(rate(microsoft_aspnetcore_hosting_http_server_request_duration_count{container="gaku-api", http_response_status_code=~"4.."}[2m])) / sum(rate(microsoft_aspnetcore_hosting_http_server_request_duration_count{container="gaku-api"}[2m]))

# 5xx per route
sum by (http_route) (rate(microsoft_aspnetcore_hosting_http_server_request_duration_count{container="gaku-api", http_response_status_code=~"5.."}[2m]))

# p95 latency in seconds
histogram_quantile(0.95, sum by (le) (rate(microsoft_aspnetcore_hosting_http_server_request_duration_bucket{container="gaku-api"}[2m])))

# Mean latency in milliseconds
1000 * sum(rate(microsoft_aspnetcore_hosting_http_server_request_duration_sum{container="gaku-api"}[2m])) / sum(rate(microsoft_aspnetcore_hosting_http_server_request_duration_count{container="gaku-api"}[2m]))

# Requests per latency bucket on /api/trails/ over 10 minutes
sum by (le) (increase(microsoft_aspnetcore_hosting_http_server_request_duration_bucket{container="gaku-api", http_route="/api/trails/"}[10m]))
```
 
These queries have not run against a cluster yet:

```promql
# Calls to Nominatim and Overpass per host and status
sum by (server_address, http_response_status_code) (rate(system_net_http_http_client_request_duration_count[2m]))

# Connection pool: in use and maximum, per pod
npgsql_db_client_connection_count{db_client_connection_state="used"}
npgsql_db_client_connection_max

# Open Blazor circuits
sum(microsoft_aspnetcore_components_server_circuits_aspnetcore_components_circuit_active{container="gaku-web"})

# Restarts per container in the last hour
increase(kube_pod_container_status_restarts_total{namespace="gaku"}[1h])
```

### 2.3 Normal traffic

Readings from one cycle of the `waves` profile ([§5.4 Profiles](#54-profiles)) on minikube on 2026-11-28. A threshold
in *Act when* that is relative to a reading holds only for the same profile and `--rps`.

| Reading | Idle | 5 req/s sent | 20 req/s sent | Act when |
| --- | --- | --- | --- | --- |
| Request rate (req/s) | 0.3 | 5.5 | 16 at the end of the 1-minute spike | Idle above 0.3: something besides the probes and the scrape calls the API |
| 4xx share | 0% | 16–19% | 16–19% | Outside 16–19% under load: a route of the script answers with another status |
| Mean latency (ms) | 1.6 | 1.6 | 1.6 | 3 or more, about double |
| p95 latency (ms) | 9–10 | 9–10 | 9–10 | Above 10: more than 5% of requests left the first bucket, see [§2.2 Queries](#22-queries) |
| CPU (millicores) | 1–1.5 | 16 | 39 | Above 70 per pod with 6 pods running: the production HPA is at `maxReplicas` (`infra/k8s/gaku/templates/hpa.yaml`) |
| CPU per request (ms) | — | 2.5–3 | 2.5 | 5 or more: a build made requests about twice as expensive |
| Heap allocation (MB/s) | 0.02 | 1.1 | 3.7 | Above 0.4 MB per request, twice today's 0.2: allocation grows faster than traffic |

These signals have no usable reading from the run:

| Signal | Act when |
| --- | --- |
| 5xx share | Above 0. The run's 500s are [`GET /api/trails/nearby` returns 500](../issues/trails-nearby-relation-trails-does-not-exist.md); repeat the run once it is fixed |
| Restarts | Any. `kubectl -n gaku describe pod <pod>` shows `OOMKilled` or the exit code, `kubectl -n gaku logs <pod> --previous` the last output before the restart |
| Pool `used` | Reaches `max`: requests wait for a connection. The gauge only samples, so `used` near `max` at a scrape already means a busy pool |
| Nominatim rate, all pods together | 1 req/s or more: Nominatim's usage policy allows at most 1 req/s per application |
| Nominatim and Overpass status | 429 or 5xx: the service pushes back |

An idle API still receives about 0.3 req/s:

| Series | Rate (req/s) | Source |
| --- | --- | --- |
| `http_route="/api/health"`, 200 | 0.26 | kubelet: readiness probe every 5 seconds, liveness probe every 20 (`infra/k8s/gaku/templates/api.yaml`) |
| no `http_route`, 200 | 0.035 | Prometheus scraping `/metrics` every 30 seconds; the metric server runs in the API process, so the same meter counts it |

## 3. Install

Every target runs against the current kubectl context.

```bash
make monitoring_install
make monitoring_grafana       # prints the admin password, Grafana on http://localhost:3000
make monitoring_uninstall
```

What the values change from the chart defaults:

| Setting | Reason |
| --- | --- |
| Control plane, etcd and kube-proxy scrapes off | Unreachable on EKS, they would show as targets down |
| Alertmanager off | No receiver to send alerts to |
| `enableAdminAPI: true` | Required by the snapshot endpoint. It also exposes series deletion to anything that can reach the Prometheus Service in the cluster |
| Prometheus image tag `v3.15.0` | The chart's default `-distroless` image has no `tar`, which `kubectl cp` needs |
| `retention: 7d`, `retentionSize: 2GB` | Data sits on `emptyDir` (the cluster has no EBS CSI driver); the cap keeps it off the node's disk limit |
| PodMonitor `gaku` | Scrapes port `metrics` of the `gaku-api` and `gaku-web` pods |

Grafana's admin password is generated by the chart and kept in the `monitoring-grafana` Secret.
Grafana and Prometheus are `ClusterIP` only; reach them by port-forward.

## 4. Archive and view

```bash
make monitoring_archive ENV=staging   # before make tf_env_destroy ENV=staging
make monitoring_view ENV=staging       # Prometheus on :9091, Grafana on :3001, Ctrl+C to stop
make monitoring_view_down              # remove the stopped viewer containers
```

`monitoring_archive` asks Prometheus for a snapshot, copies it into
`~/gaku-metrics/<env>` (`local` without `ENV`), and deletes the copy inside the pod.

`monitoring_view` starts Prometheus over that directory with no scrape jobs and a 100-year
retention, so it neither writes new data nor deletes old blocks, and Grafana with that Prometheus
as its data source and anonymous admin access, both bound to `127.0.0.1`. The ports are one above
the cluster port-forwards (`9090`, `3000`), so the viewer runs alongside a live cluster.

## 5. Simulation

Scripts that generate test traffic.
- `scripts/api-traffic.py` generates read-only requests to the Gaku API.

### 5.1 Run

```bash
make startup                                                    # minikube, port-forwards: Prometheus :9090, API :8082
scripts/api-traffic.py http://localhost:8082 --profile waves    # Ctrl+C stops it
make monitoring_grafana                                         # second terminal: admin password, Grafana on :3000
```

### 5.2 Options

| Option | Default | Meaning |
| --- | --- | --- |
| `base` | `http://localhost:8080` | API base URL |
| `--rps` | `5` | Requests per second at factor 1 of the profile |
| `--profile` | `steady` | `steady` or `waves`, see [§5.4 Profiles](#54-profiles) |
| `--workers` | `8` | Most requests in flight at once |
| `--duration` | `0` | Seconds to run; `0` runs until Ctrl+C |

### 5.3 Output

```text
19:06:53 spike  target  20.0 req/s, sent  20.0 req/s  {200: 952, 404: 192, 500: 277, 400: 85}
```

Every 5 seconds the script prints the phase, the target rate, the rate it sent in those 5 seconds and the responses so
far by status code. When `sent` stays below `target`, every worker is waiting for a response: raise `--workers`.
Against the port-forward, 8 workers reach about 300 req/s.

### 5.4 Profiles

`steady` sends `--rps` all the time. `waves` repeats a 10-minute cycle in which a factor multiplies `--rps`:

| Phase | Minute | Factor | Rate at `--rps 5` | Shows |
| --- | --- | --- | --- | --- |
| ramp | 0–2 | 0 → 1 | 0 → 5 | how far `rate()` lags behind a change |
| hold | 2–5 | 1 | 5 | the baseline |
| spike | 5–6 | 4 | 20 | what the range window does to a short peak |
| hold | 6–8 | 1 | 5 | the way back to the baseline |
| quiet | 8–10 | 0 | 0 | what an empty window looks like |

The phases are the `PROFILES` table at the top of the script. Each request is drawn from the weights in `pick()`:

| Request | Share | Status |
| --- | --- | --- |
| `/api/health` | 11% | 200 |
| `/api/trails` | 17% | 200 |
| `/api/trails/{id}`, existing id | 22% | 200 |
| `/api/trails/{id}`, random id | 6% | 404 |
| `/api/trails/nearby?lat=…&lon=…&radiusKm=…` | 17% | 200 |
| `/api/trails/search?q=…` | 17% | 200 |
| `/api/trails/nearby` without parameters | 6% | 400 |
| `/api/does-not-exist` | 6% | 404 |

Probes and scrapes add about 0.3 req/s on top, see [§2.3 Normal traffic](#23-normal-traffic).

### 5.5 Limits

| Limit | Consequence | Upgrade path |
| --- | --- | --- |
| The port-forward goes to one pod | Service, Ingress and load balancing between replicas are bypassed | Run against `http://gaku.local`, once it answers ([Infrastructure - Local §3 Deploy](infra-local.md#3-deploy)) |
| Reads only | `POST /api/trails` is never measured and the database never grows | Add writes to `pick()` against a throwaway database |
| Only the API gets traffic | Every `container="gaku-web"` panel stays flat | Browser-driven visits, for example with Playwright |
| 3 seeded trails | Nearby and search queries finish in microseconds, so latency never changes with load | A seed of a few thousand trails |

## 6. Limits

| Limit | Consequence | Upgrade path |
| --- | --- | --- |
| A destroy without archiving first | That run's metrics are gone | Archiving is step one of [Infrastructure - AWS §10.2 Destroy per env](infra-aws.md#102-destroy-per-env) |
| `emptyDir` storage | A Prometheus pod restart drops everything since the last `monitoring_archive` | EBS CSI driver add-on and `storageSpec` in the values |
| History only on the laptop | Not reachable from elsewhere, not backed up | `remote_write` to Amazon Managed Prometheus with a Pod Identity role |
| No Gaku dashboards | App metrics are queried in Explore; the chart's Kubernetes dashboards exist in the cluster's Grafana only | Dashboard JSON under `infra/k8s/monitoring/`, provisioned in both Grafanas |
| prometheus-net's histogram buckets start at 10ms and double to 167772s | Requests under 10ms share one bucket, so p95 cannot tell 1ms from 9ms, see [§2.2 Queries](#22-queries) | `Metrics.ConfigureMeterAdapter` with `ResolveHistogramBuckets` set to ASP.NET's 5ms–10s buckets |
| Production nodes are `t3.medium` (17 pods each) | Prometheus' 512Mi request and one node-exporter per node may make the autoscaler add a node | Check `kubectl top nodes` after install |
