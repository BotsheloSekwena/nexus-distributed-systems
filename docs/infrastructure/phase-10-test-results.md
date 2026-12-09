# Phase 10 — Advanced Distributed Architecture Test Results

**Project:** NEXUS Distributed Systems Laboratory  
**Phase:** 10 — Advanced Distributed Architecture  
**Date:** 2026-12-08 to 2026-12-09  
**Status:** Runtime verification complete

---

## 1. Testing Approach

Each change was built, deployed and verified at runtime before the next was introduced. Where a change addressed a Phase 9 finding, the same failure was reproduced before and after, so the effect could be compared directly.

Requests were measured with `curl.exe` (status code and `time_total`), because PowerShell's `Invoke-WebRequest` adds overhead that would distort latency figures.

## 2. Milestone 10.1 — Multiple API Instances

| Check | Result |
|---|---|
| Build | Succeeded |
| Deployment | `nexus-api` replaced by `api-1`, `api-2`, `api-3` |
| Memory per replica (idle) | 32–35 MiB |
| 30 requests to `/api/health` | **10 / 10 / 10** across the three instances |

Traefik load-balanced the replicas with no gateway configuration change.

## 3. Milestone 10.3 — Health Checks

### 3.1 API readiness

| Scenario | `/health` | `/ready` | `/health/database` |
|---|---|---|---|
| Normal | `200` | `200` (healthy) | `200` |
| RabbitMQ stopped | **`200`** | **`503` × 3** (all replicas) | — |
| PostgreSQL stopped | — | **`200` × 3, `"degraded"`** | **`503`** (previously `200`) |

Observations:

- The first `/ready` after a restart reported the database as degraded: EF Core's cold start (2079 ms) exceeded the 2 s check timeout.
- One database check took 3524 ms despite the 2 s timeout, because Npgsql did not cancel its connection attempt promptly. Traefik's health-check timeout was therefore set to 5 s.

### 3.2 RabbitMQ readiness check

| | `ping` (Phase 9) | `check_running` + `check_port_connectivity` |
|---|---|---|
| Docker "healthy" compared with actually ready | Healthy at 9.1 s while refusing connections | Ready at **17.8 s**, healthy at **19.8 s** |
| Worker start-up via `docker compose up` | Crashed once (`restarts=1`) | **`restarts=0`** |

### 3.3 Auth readiness

| Scenario | `/auth/health` | `/auth/ready` | `/auth/health/database` |
|---|---|---|---|
| Normal | `200` | `200` | `200` |
| PostgreSQL stopped | `200` (0.02 s) | **`503`** (2.04 s) | **`503`** (previously `500`) |
| After recovery | — | `200`, automatically | — |

**Start-up observation:** immediately after Auth restarted, Traefik returned **`502` for about 4 s** (0.1–3.6 s), because it routed to the container before Auth was listening. Readiness-based routing (10.2) addresses this window.

### 3.4 Worker health check

| Event | Result |
|---|---|
| After deployment | `Up (healthy)`. The worker reports health for the first time. |
| RabbitMQ stopped | **Unhealthy after 49 s**; container `Up (unhealthy)`, `restarts=0` |
| RabbitMQ started | **Healthy again after 42 s**, automatically |

Docker reported the stuck worker but did not restart it (detection, not recovery).

## 4. Milestone 10.2 — Load Balancing

### 4.1 Test A — Distribution and latency (300 requests)

| Measure | Result |
|---|---|
| Distribution | **100 / 100 / 100** |
| Status codes | `200` × 300 |
| Latency | avg 19.5 ms · p50 13 ms · p95 36 ms · max 500 ms |

### 4.2 Test C — Frozen replica (`docker pause`)

| | No Traefik health checks | With `/ready` health checks |
|---|---|---|
| Requests that hung (3 s client timeout) | **10 of 30** | **2 of 30** |
| Total time for 30 requests | 34 s | **8.7 s** |
| Served by healthy replicas | 10 / 10 | **14 / 14** |
| After unpause | — | Re-admitted automatically (10 / 10 / 10) |

Traefik removed the frozen instance within about 9.5 s. Prometheus confirmed Traefik was checking all four backends (three API replicas and Auth) through `traefik_service_server_up`.

### 4.3 Test B — Replica stopped during continuous traffic

| | Run 1 | Run 2 |
|---|---|---|
| Requests | 156 | 283 |
| `502` at the moment of the stop | 9 (over 2.3 s) | 3 (over 0.5 s) |
| Hung requests | 2 | 0 |

The `502` burst was repeatable: the instance stopped listening before Traefik removed it. The two hangs in run 1 did not reproduce and are recorded as an unexplained one-off.

### 4.4 Test D — All replicas unready (RabbitMQ stopped)

| Check | Result |
|---|---|
| `/api/health` through Traefik | **`503 no available server`** |
| `/auth/health` | `200` (unaffected) |
| Recovery after broker start | `200`, automatically, after 36.5 s |

## 5. Milestone 10.4 — Resilience

### 5.1 Graceful shutdown (draining)

Test B repeated with draining enabled:

| | Before (runs 1 and 2) | **With draining** |
|---|---|---|
| Requests | 156 / 283 | **305** |
| Failed | 9 / 3 × `502` | **0** |
| `docker stop` duration | Under 1 s | **14.7 s** |

The stopping replica's log recorded Traefik's health check during the drain: `Health check draining with status Unhealthy … 'Instance is shutting down'`.

### 5.2 Circuit breaker on Auth validation

Auth stopped; 30 protected requests:

| Requests | Time each | State |
|---|---|---|
| 1–6 | 3.2–3.8 s | Circuit closed: two attempts per request |
| 7, 8, 11 | about 1.7 s | Retry found the circuit open |
| 9–30 | **0.01–0.03 s** | **Circuit open: immediate `503`** |

`OnCircuitOpened` was logged on all three replicas. After Auth restarted, the first request to each replica took 0.7–2.7 s (half-open test request plus Auth cold start), then requests returned to 0.1–0.2 s with `202`.

**Observation:** each circuit opened after about 2–3 client requests rather than 5, because the breaker counts attempts and the retry doubles them.

### 5.3 Worker connection back-off

RabbitMQ stopped, then the worker restarted without it:

| Check | Result |
|---|---|
| Worker state | `running`, **`restarts=0`** (Phase 9: 6 crashes) |
| Retry waits | 1.2 → 2.0 → 4.1 → 8.0 → 13.3 s (exponential, ±20% jitter) |
| After broker start | `Connected to RabbitMQ for topology initialisation after 12 attempts`; consuming after 56 s; healthy |

### 5.4 Backpressure

500-message backlog, worker started and sampled while draining:

| Measure | Result |
|---|---|
| Maximum unacknowledged | **10** (the prefetch limit) |
| Drain time | 64 s |
| Persisted | **500** |

Samples were sparse (4 in 64 s), because each `rabbitmqctl` call takes several seconds.

## 6. Summary

| Area | Result |
|---|---|
| Three stateless API replicas | Pass |
| Even load distribution | Pass (100/100/100) |
| Liveness and readiness separated for all services | Pass |
| Readiness-based RabbitMQ health check | Pass |
| Traefik removes unready and frozen instances | Pass |
| `503` instead of `404` when unready | Pass |
| Zero-failure instance shutdown (draining) | Pass |
| Fast failure during an Auth outage | Pass (about 10–30 ms instead of 3.2 s) |
| Worker survives broker unavailability at start-up | Pass |
| Consumer backpressure | Pass |

## 7. Evidence

Stored in [`docs/evidence/phase-10-advanced-architecture/`](../evidence/phase-10-advanced-architecture/).

| Evidence | Shows |
|---|---|
| P10-01 – P10-03 | Replica build, three API instances and memory, responses from each instance |
| P10-04 – P10-06 | API readiness: build, broker down, database down |
| P10-07 – P10-08 | RabbitMQ readiness check: healthy versus ready, worker start-up without crashing |
| P10-09 – P10-11 | Auth: start-up `502` window, readiness, database down |
| P10-12 – P10-14 | Worker health check: applied, unhealthy and recovery, heartbeat check |
| P10-15 – P10-20 | Load balancing: distribution, paused replica without and with health checks, health checks active, stopped replica, all replicas unready |
| P10-21 | Graceful shutdown: zero failures |
| P10-22 – P10-24 | Circuit breaker: build, open, recovery |
| P10-25 – P10-27 | Worker connection back-off: build, retries, recovery |
| P10-28 – P10-29 | Backpressure: backlog and drain |

Where one step needed several screenshots, they share a number with a `-01`, `-02` suffix.
