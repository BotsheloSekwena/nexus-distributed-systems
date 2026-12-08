# Experiment 9.1 — API Service Failure

**Project:** NEXUS Distributed Systems Laboratory  
**Phase:** 9 — Failure Engineering  
**Milestone:** 9.1 — Service Failure  
**Runs:** 2026-11-24 (initial) and 2026-12-08 (evidence run)  
**Result:** Hypothesis confirmed; three findings recorded

---

## 1. Objective

Determine how NEXUS behaves when the API service is unavailable, how the failure can be detected, and how long service takes to be restored.

## 2. Hypothesis

The `/api` route is defined by Docker labels on the `nexus-api` container. When the container stops, Traefik's Docker provider removes the route.

Therefore:

- Requests to `/api/*` return **`404 Not Found`** from Traefik, not `502` or `503`.
- The Auth Service, Grafana and the Telemetry Worker are unaffected.
- The failure appears in Traefik's request metrics as `404` responses.
- The "Monitoring Targets" panel does not detect the failure, because the API is not a Prometheus scrape target.

## 3. Steady State (evidence run)

Recorded at **02:35:16**.

| Check | Result |
|---|---|
| `GET /api/health` | `200 {"status":"healthy","service":"nexus-api"}` |
| `GET /auth/health` | `200 {"status":"healthy","service":"nexus-auth"}` |
| `GET /grafana/api/health` | `200` |
| `nexus-api`, `nexus-auth`, `nexus-telemetry-worker` | Running |

## 4. Failure Injection

```powershell
docker compose stop api
```

Injected at **02:35:45**. The container reported `Exited (0)`.

To make the failure visible in metrics, 20 client requests to `/api/health` were then sent at 0.5-second intervals, ending at **02:36:16**.

## 5. Observations

### 5.1 Client behaviour

| Request (about 3 s after the stop) | Evidence run | Initial run |
|---|---|---|
| `GET /api/health` | **No response within the 5-second client timeout** | `404` |
| `GET /api/devices` (next request) | `404` | — |
| `GET /api/telemetry` | — | `404` |
| `GET /auth/health` | `200` | `200` |
| `GET /grafana/api/health` | `200` | `200` |

The failure was isolated to the API. Authentication and the observability stack remained available throughout.

### 5.2 Metrics

Query (Grafana Explore, Prometheus):

```promql
sum by (code) (increase(traefik_entrypoint_requests_total{entrypoint="web"}[5m]))
```

A `code="404"` series rose to about 22 at 02:36. That matches the 20 simulated requests plus the observation probes. The series fell away at about 02:41, when the requests left the 5-minute window.

### 5.3 Monitoring Targets

`sum(up)`, which backs the Monitoring Targets panel, stayed at **5** throughout the outage. The API is not a scrape target, so this panel cannot reflect its failure.

## 6. Detection

| Mechanism | Detected the failure? |
|---|---|
| Client responses | Yes, as a timeout and then `404` |
| Traefik request metrics | Yes, as a rise in `404` responses |
| Monitoring Targets panel | **No** (`sum(up)` remained 5) |
| Alerting | **No**. No alert rules are configured. |

## 7. Recovery

```powershell
docker compose start api
```

| Measure | Evidence run | Initial run |
|---|---|---|
| Recovery type | Manual | Manual |
| Outage duration | 02:35:45 – 02:49:09 (about 13 min, held for observation) | About 1 min |
| Time from `start` to first `200` through Traefik | **9.9 s** | **11.5 s** |

The time to first `200` includes waiting for the PostgreSQL health-check dependency, .NET start-up, and Traefik discovering the restarted container. Normal service resumed immediately with no manual intervention beyond the restart.

## 8. Result

The hypothesis was **confirmed**, with one refinement: requests made immediately after the stop may hang rather than fail (F-9.1-3).

## 9. Findings

### F-9.1-1 — API unavailability is reported as `404 Not Found`

Because the route is defined by container labels, it disappears with the container. Clients receive `404`, which cannot be distinguished from a request to a path that does not exist.

**Impact:** Clients and monitoring cannot tell "service unavailable" apart from "invalid URL". Client retry logic cannot treat the response as transient.

**Recommendation (Phase 10):** Define the API route independently of the container's lifecycle (for example through Traefik's file provider), combined with load-balancer health checks. Traefik then returns `503 Service Unavailable` when no healthy backend exists.

### F-9.1-2 — No active detection of API failure

The failure is visible in Traefik metrics, but no alert exists. The API is also absent from the Monitoring Targets panel.

**Recommendation:** Alert on gateway `404` and `5xx` rates, and on the absence of API telemetry. See [05 — Recovery](05-recovery.md).

### F-9.1-3 — Requests can hang during the stop transition

In the evidence run, the first request about 3 seconds after the stop received no response within the client's 5-second timeout. The next request received `404`. In the initial run, the first request already received `404`.

**Likely cause:** a race between the container stopping and Traefik processing the Docker event. Until the route is removed, Traefik still forwards requests to a backend that no longer exists.

**Impact:** For a short period after an instance stops, clients may experience timeouts rather than fast failures.

**Recommendation (Phase 10):** Active load-balancer health checks, and draining instances before stopping them, reduce this window.

## 10. Evidence

Stored in `evidence/`:

| File | Shows |
|---|---|
| `P9-01_Steady_State.png` | Steady-state health checks and container status |
| `P9-02_Failure_Observation.png` | Injection, client responses during the outage, simulated traffic |
| `P9-03_Traefik-Status-Codes.png` | Traefik responses by status code, with the `404` series during the outage |
| `P9-04_Recovery.png` | Recovery command and the 9.9-second restoration time |
| `P9-05_Monitoring-Targets-During-Failure.png` | `sum(up)` constant at 5 during the outage |