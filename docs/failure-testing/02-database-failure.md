# Experiment 9.2 — Database Failure

**Project:** NEXUS Distributed Systems Laboratory  
**Phase:** 9 — Failure Engineering  
**Milestone:** 9.2 — Database Failure  
**Runs:** 2026-11-24 (before fix) and 2026-12-08 (after fix: Run A and Run B)  
**Result:** Defect found and fixed; hypotheses confirmed; six findings recorded

---

## 1. Objective

Determine how each NEXUS service behaves when PostgreSQL becomes unavailable, how the failure is detected, and whether services recover when the database returns.

PostgreSQL is shared by three services:

| Service | Database access |
|---|---|
| API | EF Core / Npgsql (connection pool) |
| Auth Service | `pg` (Node.js) |
| Telemetry Worker | EF Core / Npgsql (connection pool), with RabbitMQ retry and dead-letter handling |

## 2. Hypotheses

| # | Hypothesis | Basis |
|---|---|---|
| H1 | Short outages (within about 30 s) are absorbed by the worker's retry queue; the message is processed after recovery. | 3 retries × 10-second retry-queue TTL |
| H2 | Outages longer than the retry budget cause the message to be dead-lettered. | Same retry budget |
| H3 | `GET /api/health/database` reports the outage with HTTP `200`. | The endpoint returns `Results.Ok(...)` even when `CanConnectAsync()` is `false` |
| H4 | The Monitoring Targets panel (`sum(up)`) does not detect the outage; `pg_up` does. | PostgreSQL Exporter remains up while the database is down |
| H5 | Before the fix, the Auth Service crashes on database shutdown and does not recover. | Single `pg.Client` with no `error` handler; no restart policy (found in Phase 8) |

## 3. Failure Injection

```powershell
docker compose stop postgres     # inject
docker compose start postgres    # restore
```

A valid telemetry event was published directly to the `nexus.telemetry` exchange through the RabbitMQ management API immediately after each stop. This gives the worker in-flight work during the outage. Publishing through the API was not possible, because token validation depends on the Auth Service, which itself depends on the database.

## 4. Run 0 — Before the Auth Fix (2026-11-24)

**Outage:** 12:01:38 – 12:02:38 (**60 s**)

| Observation | Result |
|---|---|
| `GET /api/health` | `200` (no database dependency) |
| `GET /api/health/database` | `200 {"status":"unhealthy",…,"canConnect":false}` |
| Auth container | **`Exited (1)`**: unhandled `57P01` (`admin_shutdown`) error |
| `GET /auth/health` | `404`. The route disappeared with the container (see F-9.1-1). |
| Worker | Deliveries 12–15 failed (`Name or service not known`); retries 1/3–3/3; **dead-lettered** |
| `pg_up` / `sum(up)` | `pg_up` 0 during the outage; `sum(up)` constant at 5 |
| After recovery | API reconnected 2.9 s after the database started. **Auth remained down** until started manually. |

H2, H3, H4 and H5 were confirmed.

## 5. Fix — Auth Service Connection Pooling

The single long-lived client was replaced with a connection pool (`src/Auth/db.js`):

| Change | Purpose |
|---|---|
| `new Pool(...)` instead of `new Client(...)` | Broken connections are discarded and replaced on demand |
| `db.on("error", …)` | Errors on idle connections are logged instead of terminating Node |
| `connectionTimeoutMillis: 2000` | Fails faster than the API's 3-second token-validation timeout |
| Start-up check `db.query("SELECT 1")` | Replaces `db.connect()`, which would hold a pooled connection |

This change is safe because every database call in the Auth Service is a single `db.query(...)`. No transaction spans multiple statements; the `BEGIN`/`COMMIT` blocks exist only in SQL migration files run through `psql`.

## 6. Run A — Short Outage After the Fix (2026-12-08)

**Outage:** 03:07:37 – 03:08:03 (**26 s**, within the retry budget)

| Observation | Result |
|---|---|
| `GET /api/health/database` (during) | `200 {"status":"unhealthy",…,"canConnect":false}`. H3 reproduced. |
| `GET /auth/health/database` (during) | `500 {"status":"unhealthy","database":"unavailable"}` in **2.2 s** |
| Auth container | **`Up` throughout** (36 → 37 minutes) |
| Auth log | `PostgreSQL idle connection error: 57P01 terminating connection due to administrator command` (handled) |
| Auth log | `Database health check failed: Connection terminated due to connection timeout` |
| Worker | Delivery 16 failed → retry 1/3; delivery 17 failed → retry 2/3; **`Processed telemetry event fa5a6534-…`** |
| After (+25 s) | API and Auth database checks both `200 healthy` |
| `pg_up` / `sum(up)` | `pg_up` dropped to 0 for one scrape at about 03:08; `sum(up)` constant at 5 |

H1 and H4 were confirmed. **The Auth Service survived and recovered without intervention.**

## 7. Run B — Long Outage After the Fix (2026-12-08)

**Outage:** 03:25:54 – 03:27:08 (**74 s**, beyond the retry budget)

| Observation | Result |
|---|---|
| Dead-letter queue | **5 → 6** messages |
| Worker | Deliveries 19–21 failed with retries 1/3–3/3; delivery 22 failed → `routed to the dead-letter queue. Reason: Retry limit exhausted` |
| `GET /auth/health/database` (during) | `500 unhealthy` |
| Auth container | **`Up` throughout** (55 → 56 minutes) |
| `GET /auth/health/database` (+15 s) | `200 healthy` |
| `GET /api/health/database` (+15 s) | `200 {"status":"unhealthy",…,"canConnect":false}`: **not yet reconnected** |
| `GET /api/health/database` (03:35) | `200 healthy`. Recovered without restart. |
| Dashboard (Telemetry Failure Handling) | At 03:27: Failed +4, Retried +3, Dead-lettered +1 |

H2 was confirmed, and the Auth Service survived a sustained outage.

## 8. Detection

| Mechanism | Detected the outage? |
|---|---|
| `pg_up` (PostgreSQL Exporter) | **Yes**. Dropped to 0. |
| Monitoring Targets (`sum(up)`) | **No**. Constant at 5 in every run. |
| `GET /auth/health/database` | **Yes**. `500`. |
| `GET /api/health/database` | **Only in the response body**. HTTP status remained `200`. |
| Worker logs and failure-handling metrics | **Yes**, but only when work was in flight |
| Alerting | **No**. No alert rules are configured. |

## 9. Recovery

| Component | Short outage (Run A) | Long outage (Run B) | Before fix (Run 0) |
|---|---|---|---|
| Auth Service | Automatic | Automatic | **Crashed; manual restart** |
| Telemetry Worker | Automatic; message processed on retry 2 | Message **dead-lettered**; manual replay required | Message dead-lettered |
| API | Automatic (healthy at +25 s) | Automatic, but **not reconnected at +15 s** | Automatic (+2.9 s) |

## 10. Findings

### F-9.2-1 — Auth Service crashed on database restart (**resolved**)

A single `pg.Client` without an `error` handler terminated the process when PostgreSQL closed its connection, and no restart policy brought it back. All protected API requests then failed until manual intervention.

**Resolution:** connection pool with error handling (Section 5). Verified in Runs A and B.

### F-9.2-2 — API database health check returns `200` when unhealthy (open)

`/health/database` returns `200 OK` with `"status":"unhealthy"`. Load balancers, uptime monitors and orchestrators that inspect only the status code will treat the API as healthy.

**Recommendation (Phase 10, readiness checks):** return `503 Service Unavailable` when the database cannot be reached.

### F-9.2-3 — Retry budget limits outage tolerance (open)

The worker tolerates about 30 seconds of database unavailability (3 retries × 10 s). Longer outages dead-letter messages, which then require manual replay. Known Limitations §10 and §15 already note that no replay tooling exists.

**Recommendation:** make the retry budget suit expected outage durations (for example exponential back-off), and provide dead-letter replay tooling.

### F-9.2-4 — Database availability is not reflected in Monitoring Targets (open)

`sum(up)` measures whether exporters can be scraped, not whether the systems behind them are available. The exporter remained up throughout every outage.

**Recommendation:** add `pg_up` to the dashboard and alert on `pg_up == 0`.

### F-9.2-5 — Scrape interval limits detection resolution (open)

With a 15-second scrape interval, the 26-second outage in Run A was captured by a single `pg_up` sample. A sufficiently brief outage could fall entirely between scrapes.

**Recommendation:** accept and document this resolution, or complement metrics with log-based and health-check-based detection.

### F-9.2-6 — Delayed API reconnection after a long outage (observation)

After Run B, the API had not reconnected 15 seconds after the database returned, although it had in Run A and Run 0. A single `Failed executing DbCommand (32ms)` entry suggests the first attempt reused a pooled connection invalidated by the restart. The pool then discarded it, and a fresh connection succeeded. The API recovered without a restart.

**Likely cause:** a stale pooled connection, created by the warm-up request before the outage.

### Additional observations

- **Fast failure versus bounded failure.** When the PostgreSQL container stopped, Docker removed its DNS name, so .NET connection attempts failed immediately (`Name or service not known`). The Auth Service's connection attempts instead hung until its 2-second `connectionTimeoutMillis`. This shows why an explicit connection timeout matters.
- **Cold start.** The API's first database request after a restart (in the Run A steady-state check) exceeded the 5-second client timeout, consistent with the EF Core cold start measured in Phase 8.

## 11. Evidence

Stored in `evidence/`:

| File | Shows |
|---|---|
| `P9-06_DB-Steady-State.png` | Run A steady state |
| `P9-07_DB-Short-Outage.png` | Run A: Auth survives, worker recovers on retry |
| `P9-08_DB-pg_up.png` | `pg_up` dropping to 0 during Run A |
| `P9-09_DB-Monitoring-Targets.png` | `sum(up)` constant at 5 during Run A |
| `P9-10_DB-Long-Outage.png` | Run B: retries exhausted, dead-letter queue 5 → 6, Auth survives |
| `P9-11_DB-Long-Outage-Dead-Lettered.png` | Failure-handling panel stepping at Runs A and B |
| `P9-12_DB-API-Delayed-Reconnection.png` | API database check healthy at 03:35, and the single failed command behind F-9.2-6 |

Run 0 evidence is the terminal output and `pg_up` / `sum(up)` screenshots recorded on 2026-11-24.