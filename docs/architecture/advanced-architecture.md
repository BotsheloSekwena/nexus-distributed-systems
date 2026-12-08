# Advanced Distributed Architecture

**Project:** NEXUS Distributed Systems Laboratory  
**Phase:** 10 — Advanced Distributed Architecture  
**Status:** Implementation and runtime verification complete

---

## 1. Overview

Phase 10 moves NEXUS from one instance of each service towards a horizontally scaled, self-protecting architecture.

Phase 9 showed how NEXUS failed: unavailable services were reported as `404`, health checks reported healthy when they were not ready, every protected request waited for a dead dependency, and the worker crashed when the broker was not yet available. Phase 10 addresses those findings with four capabilities:

| Milestone | Capability |
|---|---|
| 10.1 | Multiple API instances |
| 10.2 | Health-aware load balancing |
| 10.3 | Separate liveness and readiness checks |
| 10.4 | Resilience: timeouts, retries, circuit breakers, graceful degradation and backpressure |

## 2. Architecture

```text
                              Client
                                |
                     Traefik (:8080, round robin)
                 health check: GET /ready every 6 s
                                |
          +---------------------+---------------------+
          |                     |                     |
       API-1                 API-2                 API-3         <- stateless replicas
          |                     |                     |
          +----------+----------+----------+----------+
                     |                     |
        Auth validation client         RabbitMQ publisher
        (timeout, retry,               (readiness: broker
         circuit breaker)               must be reachable)
                     |                     |
                Auth Service           RabbitMQ  --(prefetch 10)-->  Telemetry Worker
             (/health, /ready)   (readiness health check)     (heartbeat health check,
                     |                                           connection back-off)
                 PostgreSQL  <-----------------------------------------+
```

## 3. Multiple API Instances (10.1)

The API runs as **three replicas** (`deploy.replicas: 3`). The fixed `container_name` was removed, because a container name must be unique.

Scaling required no application redesign, because the API is **stateless**:

| Concern | Why it is safe |
|---|---|
| Database migrations | Not run at start-up, so replicas do not race to apply them |
| In-memory state | None held between requests |
| Authentication | JWTs are validated per request; no server-side session |
| Messaging | Each replica owns its own RabbitMQ publisher connection |

Each response carries an **`X-Nexus-Instance`** header (the container host name), and `/health` includes an `instance` field. These make load distribution observable.

Resource cost was low: each replica used **32–35 MiB** at idle.

## 4. Health Model (10.3)

### 4.1 Liveness versus readiness

| Question | Probe | Failure means |
|---|---|---|
| **Liveness:** is the process running? | `/health` | Restart the process |
| **Readiness:** can it handle traffic now? | `/ready` | Stop routing traffic to it until it recovers |

A service can be alive but not ready, for example when a required dependency is down. Treating the two as the same either restarts healthy processes needlessly or sends traffic to instances that cannot serve it.

### 4.2 Per-service design

| Service | Liveness | Readiness | Notes |
|---|---|---|---|
| API (×3) | `/health`: no dependency checks | `/ready`: `draining` and `rabbitmq` required; `database` informational | Unhealthy → `503`; degraded → `200` |
| Auth | `/health` | `/ready`: database required | Login and token validation both need the database |
| RabbitMQ | — | `rabbitmq-diagnostics check_running && check_port_connectivity` | Replaces `ping`, which passed before the broker accepted connections |
| Telemetry Worker | — | Heartbeat file refreshed every 10 s while connected; healthy if under 30 s old | The worker has no HTTP server |

`/health/database` on both services now returns **`503`** when the database is unreachable (previously `200` on the API and `500` on Auth).

### 4.3 Design decisions

- **The API's readiness does not depend on PostgreSQL.** The API publishes telemetry to RabbitMQ and never writes to the database. Making the database a readiness requirement would remove every API instance during a database outage, even though they could still accept telemetry for the worker to persist later. The database is reported as *degraded* instead.
- **A shared dependency makes all instances unready together.** When RabbitMQ is down, all three replicas fail readiness, and Traefik returns `503 no available server`. That is correct, because no instance could accept telemetry.
- **Readiness checks have bounded timeouts** (2 s). One database check overran to 3.5 s in testing, because Npgsql did not cancel its connection attempt promptly, so Traefik's timeout is 5 s.
- **Docker health checks detect but do not recover.** Docker marks an unhealthy container but does not restart it; restart policies act only when a process exits. Orchestrators such as Swarm or Kubernetes do restart unhealthy containers.

## 5. Load Balancing (10.2)

Traefik's Docker provider places every container of a service into one load-balancing pool, using round robin.

Without health checks, Traefik knows only whether a container exists. Phase 10 adds active health checks on both the API and Auth services:

```yaml
traefik.http.services.nexus-api.loadbalancer.healthcheck.path=/ready
traefik.http.services.nexus-api.loadbalancer.healthcheck.interval=6s
traefik.http.services.nexus-api.loadbalancer.healthcheck.timeout=5s
```

An instance whose `/ready` check fails is removed from the pool and re-admitted automatically when it passes again. When no instance is ready, Traefik responds **`503 no available server`**, where Phase 9 returned `404`.

**Trade-off:** Traefik's decision applies to the whole service. When all replicas are unready, `/api/health` (liveness) is also `503` through the gateway, although every process is alive. Liveness must therefore be probed directly against containers, as Docker's own health checks do, not through the load balancer.

## 6. Resilience Mechanisms (10.4)

### 6.1 Timeouts

**Why:** without a time limit, a request waiting on a slow or dead dependency holds resources indefinitely and eventually exhausts the caller.

| Location | Limit |
|---|---|
| Auth validation: each attempt | 1.5 s |
| Auth validation: total, including the retry | 3.5 s |
| Auth Service database connections | 2 s (`connectionTimeoutMillis`) |
| Readiness checks | 2 s per check; 5 s at Traefik |

### 6.2 Retries

**Why:** many failures are brief, such as a dropped connection or a restarting process, and succeed on a second attempt. Retries must be bounded, delayed and jittered, so that clients do not overwhelm a recovering dependency all at once.

| Location | Policy |
|---|---|
| Auth validation | 1 retry, about 200 ms, exponential with jitter. Safe because validation only reads data. |
| Worker → RabbitMQ connection | Unlimited retries while unreachable; 1, 2, 4, 8, 16 s, then a 30 s maximum, each ±20% |
| Worker message processing (Phase 7) | 3 retries through the retry queues, then dead-letter |

### 6.3 Circuit breaker

**Why:** when a dependency is down, every request still pays the full timeout, and retries multiply the load on the failing service. A circuit breaker detects repeated failure and **fails fast** for a period, then sends a single test request to check recovery.

Implemented on the Auth validation client with `Microsoft.Extensions.Http.Resilience` (Polly):

| Setting | Value |
|---|---|
| Opens when | ≥ 50% of at least 5 calls fail within 30 s |
| Stays open | 15 s, then half-open (one test request) |
| Counts as failure | Connection errors, timeouts, `5xx` (not `401`) |

Pipeline order, outermost first: total timeout → retry → circuit breaker → attempt timeout.

**Note:** breaker state is held **per API replica**. With round robin, each replica opens its own circuit after observing its own failures.

### 6.4 Graceful shutdown (draining)

**Why:** a stopping instance closes its listener immediately, while the load balancer is still routing to it. Requests arriving in that gap fail.

On `SIGTERM`, the API:

1. Marks itself **draining**, so `/ready` returns `503` while the instance continues to serve.
2. Waits **10 s**, longer than Traefik's 6-second check interval, during which Traefik removes it from the pool.
3. Continues normal shutdown, with no traffic routed to it.

ASP.NET Core runs `ApplicationStopping` callbacks before Kestrel stops accepting connections, which makes this pattern possible. `stop_grace_period: 20s` gives Docker enough time to wait for the drain.

### 6.5 Graceful degradation

**Why:** when part of a system fails, it should lose as little function as possible, rather than failing completely.

| Behaviour | Example |
|---|---|
| Degraded rather than down | API readiness reports the database as *degraded* but keeps serving |
| Buffering | With the worker down, the API keeps accepting telemetry (`202`); RabbitMQ holds it (Phase 9.4) |
| Deliberate non-degradation | Protected requests **fail closed** when Auth cannot validate a token. Security is not degraded for availability. |
| Considered, not implemented | A short-lived cache of successful token validations would let recently validated tokens survive brief Auth outages, but delays revocation by the cache lifetime |

### 6.6 Backpressure

**Why:** a fast producer can overwhelm a slower consumer. Backpressure limits how much work is pushed onto a consumer at once, so that excess work waits safely elsewhere.

| Mechanism | Effect |
|---|---|
| Worker prefetch = 10 | RabbitMQ delivers at most 10 unacknowledged messages to the worker |
| Durable queue | Absorbs bursts and backlogs; the consumer sets the pace |
| Publisher confirms | The API returns `202` only after RabbitMQ has accepted the message |

## 7. Phase 9 Findings Addressed

| Finding | Resolution |
|---|---|
| F-9.1-1 — `404` for an unavailable service | **Partly resolved:** `503 no available server` when instances are unready. `404` remains if every API container is removed, because the route is still label-defined. |
| F-9.1-3 — requests hang during a stop | **Resolved for replicas:** draining and health checks; 0 failed requests in testing |
| F-9.2-2 — database health `200` when unhealthy | **Resolved:** `503` |
| F-9.3-2 — every request waits the full timeout | **Resolved:** circuit breaker |
| F-9.4-2 — worker failure not detected | **Resolved (detection):** heartbeat health check |
| F-9.4-3 — RabbitMQ healthy before ready | **Resolved:** readiness-based health check |
| F-9.5-1 — worker crashes when broker not ready | **Resolved:** connection back-off |
| F-9.5-2 — start-up order not enforced after daemon restart | **Resolved for the worker:** tolerates an unavailable broker |

## 8. Related Documents

- [Phase 10 Test Results](../infrastructure/phase-10-test-results.md)
- [Failure Testing](../failure-testing/README.md)
- [Observability Design](observability-design.md)
- [Known Limitations](../KNOWN_LIMITATIONS.md)