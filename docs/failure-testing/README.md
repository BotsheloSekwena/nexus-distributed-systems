# Failure Testing

**Project:** NEXUS Distributed Systems Laboratory  
**Phase:** 9 — Failure Engineering  
**Status:** Complete

---

## 1. Purpose

Earlier phases verified that NEXUS works. This phase verifies how it **fails**.

Each major dependency was deliberately made unavailable while the system was observed through the Phase 8 observability stack. The aim was not only to confirm expected behaviour but to find where reality differed from the design. Where it did, the defect was either fixed and re-tested, or recorded with a recommendation.

## 2. Method

Every experiment follows the same structure:

1. **Hypothesis:** expected behaviour, derived from the code and configuration *before* testing.
2. **Steady state:** health checks, queue state and dashboard values recorded beforehand.
3. **Failure injection:** a single, controlled failure (stop, kill, restart or crash).
4. **Observation:** client responses, logs (Loki), metrics (Prometheus and Grafana), traces (Tempo) and queue or database state.
5. **Detection:** whether, and how, an operator would notice the failure.
6. **Recovery:** how service was restored, and how long it took.
7. **Result and findings:** whether the hypothesis held; defects and recommendations.

Tests used existing application flows and standard operator tooling (Docker, `rabbitmqctl`, `psql` and the RabbitMQ management API). No test-only code was added to the services.

## 3. Experiments

| # | Experiment | Failure injected | Outcome |
|---|---|---|---|
| 9.1 | [API failure](01-api-failure.md) | `docker compose stop api` | Isolated to the API. Clients receive `404`, not `503`. |
| 9.2 | [Database failure](02-database-failure.md) | `docker compose stop postgres` (60 s, 26 s, 74 s) | **Auth crash found and fixed.** Worker retries absorb short outages and dead-letter long ones. |
| 9.3 | [Authentication failure](03-auth-failure.md) | `docker compose stop auth` | The API fails closed (`503`); no authentication bypass; sessions survive. |
| 9.4 | [Messaging failure](04-messaging-failure.md) | Worker stopped; broker restarted; worker killed with a 500-message backlog | Decoupling, durability, reconnection and effectively-once storage demonstrated. |
| 9.5 | [Recovery](05-recovery.md) | Process crash; `docker kill`; Docker Desktop restart | **Restart policies added.** The whole stack recovers without intervention. |

## 4. Changes Made During Phase 9

| Change | Reason | Verified in |
|---|---|---|
| Auth Service: `pg.Pool` with error handling and a 2-second connection timeout (`src/Auth/db.js`, `src/Auth/server.js`) | Auth crashed permanently when PostgreSQL restarted (F-9.2-1) | 9.2 Runs A and B |
| `restart: unless-stopped` on all services (`docker-compose.yml`) | No service recovered without manual intervention | 9.5 R0–R3 |

## 5. Findings Register

| ID | Finding | Status | Target |
|---|---|---|---|
| F-9.1-1 | API unavailability returned as `404` rather than `503` | **Partly resolved** (`503` when unready) | Phase 10 |
| F-9.1-2 | No active detection of API failure | Open | See F-9.5-4 |
| F-9.1-3 | Requests can hang during the container stop transition | **Resolved** (draining; 0 failures) | Phase 10 |
| F-9.2-1 | Auth Service crashed on database restart | **Resolved** | Phase 9 |
| F-9.2-2 | `/health/database` returns `200` when unhealthy | **Resolved** (`503`) | Phase 10 |
| F-9.2-3 | Retry budget (about 30 s) limits outage tolerance; no dead-letter replay | Open | Future |
| F-9.2-4 | Database availability not reflected in Monitoring Targets | Open | See F-9.5-4 |
| F-9.2-5 | 15-second scrape interval limits detection of brief outages | Open | Documented |
| F-9.2-6 | Delayed API reconnection after a long outage (stale pooled connection) | Observation | — |
| F-9.3-1 | Auth Service is a single point of failure for protected requests | Open (trade-off) | Phase 10 |
| F-9.3-2 | Every protected request waits the full timeout during an Auth outage | **Resolved** (circuit breaker) | Phase 10 |
| F-9.3-3 | Auth unavailability returned as `404` | **Partly resolved** (`503` when unready) | Phase 10 |
| F-9.4-1 | Ready-message panel combines backlog with dead letters | Open | Dashboard |
| F-9.4-2 | Worker failure not detected actively | **Resolved** (heartbeat health check; no alerting) | Phase 10 |
| F-9.4-3 | RabbitMQ reported healthy before it is ready | **Resolved** (readiness health check) | Phase 10 |
| F-9.4-4 | Telemetry rejected, not buffered, while the broker is down | Open (by design) | Phase 10 |
| F-9.4-5 | Broker reconnection not visible in logs | Open | Logging |
| F-9.5-1 | Worker crashes when the broker is not ready (masked by restart policy) | **Resolved** (connection back-off) | Phase 10 |
| F-9.5-2 | Start-up dependencies not enforced after a daemon restart | **Resolved for the worker** | Phase 10 |
| F-9.5-3 | Operator `kill`/`stop` not recovered automatically | By design | — |
| F-9.5-4 | No active failure detection (alert rules) | Open | Future |

Statuses were updated after Phase 10; see [Advanced Distributed Architecture](../architecture/advanced-architecture.md#7-phase-9-findings-addressed).

## 6. Key Results

- **Failures stayed contained.** No single failure took down an unrelated service once the Auth fix was in place.
- **Security held under failure.** With Auth unavailable, protected requests were rejected, never admitted. Missing and forged tokens were still refused.
- **No telemetry was lost or duplicated.** This held for worker outages, a broker restart, and a SIGKILL during a 500-message backlog. In that run, one message was committed but unacknowledged at the moment of the kill; it was redelivered and correctly detected as a duplicate.
- **Recovery became automatic.** After 9.5, process crashes recovered in 4–12 s, and a full Docker restart recovered in about 4.5 minutes without intervention.
- **Detection remains the main gap.** Every failure was observable, but only one was visible in the Monitoring Targets panel, and none raised an alert.

## 7. Evidence

Screenshots are stored in [`evidence/`](evidence/), numbered `P9-01` to `P9-35` in the order they were captured. Each experiment document lists its evidence files.

## 8. Related Documents

- [Observability Design](../architecture/observability-design.md)
- [Phase 8 Test Results](../infrastructure/phase-8-test-results.md)
- [Known Limitations](../KNOWN_LIMITATIONS.md)