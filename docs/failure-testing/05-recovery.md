# Experiment 9.5 — Recovery

**Project:** NEXUS Distributed Systems Laboratory  
**Phase:** 9 — Failure Engineering  
**Milestone:** 9.5 — Recovery  
**Date:** 2026-12-08  
**Result:** Automatic recovery implemented and verified; four findings recorded

---

## 1. Objective

Experiments 9.1–9.4 showed that every service recovery required manual intervention (`docker compose start`), because no service defined a restart policy.

This milestone examines the full recovery cycle:

```text
Failure → Detection → Recovery → Service restoration
```

It introduces automatic recovery, measures what it does and does not cover, and summarises detection and recovery across the whole phase.

## 2. Change — Restart Policies

`restart: unless-stopped` was added to all 12 services in `docker-compose.yml` (12 insertions; no other changes).

| Policy behaviour | Effect |
|---|---|
| Container's process exits (any exit code) | Docker restarts it, with increasing back-off on repeated failures |
| Container stopped by an operator | Not restarted; stays stopped until started again |
| Docker daemon starts (for example after a host restart) | All containers not deliberately stopped are started |

`unless-stopped` was chosen over `always` so that a deliberate stop, as used throughout experiments 9.1–9.4, is respected.

Verification after `docker compose up -d`: all 12 containers reported `policy=unless-stopped`.

## 3. Hypotheses

| # | Hypothesis |
|---|---|
| H1 | When a service's process exits, Docker restarts it and the service recovers without intervention. |
| H2 | `docker kill` is treated as a deliberate operator action, not a failure. *(Uncertain; tested.)* |
| H3 | After a Docker Desktop restart, the whole stack recovers without intervention. Because `depends_on` is not applied by the daemon, services may crash and restart until their dependencies are available. |

## 4. Run R0 — Worker Crash During Start-up (unplanned)

Immediately after the policies were applied, the worker already showed **`restarts=1`**, before any failure had been injected. Its logs showed:

```text
RabbitMQ.Client.Exceptions.BrokerUnreachableException: None of the specified endpoints were reachable
 ---> System.Net.Sockets.SocketException (111): Connection refused
Unhandled exception. RabbitMQ.Client.Exceptions.BrokerUnreachableException: …
Telemetry consumer listening to infrastructure and sensor queues.
```

Docker had reported RabbitMQ healthy, so the worker started (`depends_on: condition: service_healthy`). The broker was not yet accepting connections (F-9.4-3), so the worker's unhandled exception terminated the process. The restart policy started it again, and the second attempt succeeded.

**Without the restart policy, this race would have left the worker permanently stopped after a cold start.**

## 5. Run R1 — Process Exit Inside the Container

Failure injected from inside each container by signalling its main process:

```powershell
docker exec <container> sh -c 'kill -TERM 1'
```

Each service handles `SIGTERM` by shutting down and exiting: the .NET generic host for the API and worker, and `instrumentation.js` for the Auth Service. From Docker's perspective, the process exited without an operator command.

| Service | Injected | Restarted by Docker after | Serving again after | Restart count |
|---|---|---|---|---|
| Auth | 05:05:53 | 5.3 s | **11.8 s** (`/auth/health` 200) | 0 → 1 |
| API | 05:06:11 | 1.9 s | **4.3 s** (`/api/health` 200) | 0 → 1 |
| Worker | 05:06:19 | 3.5 s | **12.1 s** (consumer registered) | 1 → 2 |

"Restarted after" includes each service's graceful shutdown. The Auth Service flushes pending telemetry before exiting, which accounts for its longer shutdown.

**H1 confirmed.** No manual action was required.

**Limitation:** a `SIGKILL` cannot be delivered to a container's PID 1 from inside its own PID namespace. Abrupt termination from outside was therefore tested separately (R2).

## 6. Run R2 — `docker kill`

| Time | Observation |
|---|---|
| 05:13:32 | `docker kill nexus-api` (restart count 1) |
| +15 s | `state=exited`, `exitCode=137`, `restarts=1` |
| | `GET /api/health` → `404` |

**H2 confirmed.** Docker treats `docker kill` as an operator action: exit code 137 (SIGKILL) was recorded and the restart policy was not applied. The API was restored with `docker compose start api`.

**Implication:** the restart policy protects against processes that **exit by themselves**, such as unhandled exceptions, fatal signals raised inside the container, or kernel out-of-memory kills. It deliberately does not override operator commands.

## 7. Run R3 — Docker Desktop Restart (Whole-Stack Recovery)

The Docker engine was restarted from Docker Desktop. This stops every container at once, which is the closest local equivalent to a host reboot.

| Time | Elapsed | Event |
|---|---|---|
| 05:21:37 | 0 s | Docker Desktop restart initiated |
| 05:23:23–24 | about 106 s | **All 12 containers started by Docker** within about 1 s of each other (`State.StartedAt`) |
| 05:24:14 | 157 s | Docker CLI responding |
| 05:25:24 | ≤ 227 s | `GET /api/health` and `GET /auth/health` → `200` |
| 05:25:28 | ≤ 231 s | API database connected |
| 05:25:29 | ≤ 231 s | Grafana available |
| 05:25:59 | about 262 s | Worker's 7th start succeeds |
| 05:26:10 | ≤ 273 s | **Worker consuming**: full recovery |

Restart counts after recovery: **0 for 11 services; 6 for the Telemetry Worker.** Its logs show six consecutive `Unhandled exception … BrokerUnreachableException` crashes before `Telemetry consumer listening`.

Timings marked ≤ are upper bounds. While services were unavailable, each pass of the monitoring loop could take up to about 25 s, because unanswered checks waited for their 5-second timeouts.

**H3 confirmed.** The entire stack recovered with **no manual intervention**, about 4.5 minutes after the restart began. The worker reached a working state only through repeated crash-and-restart cycles.

## 8. Phase 9 Detection Summary

How each failure in Phase 9 could be detected:

| Failure | Client-visible | Dashboard signal | Monitoring Targets | Logs / traces | Alert |
|---|---|---|---|---|---|
| API down (9.1) | `404` (brief hang) | Traefik `404` rate | No | — | No |
| Database down (9.2) | API health `200` + "unhealthy"; Auth `500` | `pg_up = 0` | No | Worker retries, dead-letters | No |
| Auth down (9.3) | `404` login; `503` protected (3.2 s) | — | No | API error log; error traces | No |
| Worker down (9.4 A) | None | Consumers → 0; queue growth | No | — | No |
| Broker down (9.4 B) | `503` | Consumers; queue panels | **Yes** (5 → 4) | API publish errors | No |
| Worker killed (9.4 C) | None | Consumers → 0 | No | — | No |
| Process crash (9.5 R1) | Brief unavailability | Gaps in service metrics | No | Restart visible in Docker only | No |

**Monitoring Targets detected only one of the seven failure types**, the one in which a scrape target itself failed. Every failure was detectable by an operator using the right query, but **none was reported actively**, because no alert rules exist.

## 9. Phase 9 Recovery Summary

| Failure | Before 9.5 | After 9.5 |
|---|---|---|
| Service process crashes | Manual restart (stays down) | **Automatic** (4–12 s) |
| Worker start-up race | Worker could remain down | **Automatic** (crash-and-restart) |
| Host / Docker restart | Manual `docker compose up` | **Automatic** (about 4.5 min) |
| Database outage within the retry budget | Automatic (worker); Auth crashed (fixed in 9.2) | Automatic |
| Database outage beyond the retry budget | Messages dead-lettered; manual replay | Unchanged (F-9.2-3) |
| Broker restart | Automatic reconnection (9.4 B) | Unchanged |
| Operator `stop` / `kill` | Manual start | Manual start (by design) |

## 10. Findings

### F-9.5-1 — Worker crashes when the broker is not ready (masked, not fixed)

The worker's connection to RabbitMQ at start-up is not retried. An unavailable broker produces an unhandled exception that terminates the process. The restart policy turns this into eventual success: 1 crash on `docker compose up -d`, 6 crashes after the Docker restart. The underlying defect remains.

**Impact:** noisy crash loops, restart back-off delays recovery, and genuine crashes become harder to tell apart from start-up races.

**Recommendation (Phase 10):** retry the initial broker connection with back-off inside the worker, and replace the RabbitMQ health check with a readiness check (F-9.4-3) so that `depends_on` is meaningful.

### F-9.5-2 — Start-up dependencies are not enforced after a daemon restart

`depends_on` is applied only by `docker compose up`. When the Docker daemon restarts containers, it starts them all together. Correct start-up therefore depends on each service tolerating unavailable dependencies.

**Recommendation:** treat dependency tolerance (retry with back-off) as a requirement for every service, rather than relying on start-up order.

### F-9.5-3 — Operator-initiated termination is not recovered automatically (by design)

`docker kill` and `docker compose stop` are deliberate actions, and the restart policy does not override them. This is the intended behaviour of `unless-stopped`, but it means failure tests that use `docker kill` do not exercise automatic recovery.

### F-9.5-4 — No active failure detection

Across Phase 9, every failure required an operator to look at the right signal. The recurring recommendations are consolidated here:

| Alert | Detects |
|---|---|
| `pg_up == 0` | Database unavailable (9.2) |
| Consumers on processing queues `== 0` | Worker down or killed (9.4) |
| Dead-letter queue growth | Retry budget exhausted (9.2, 9.4) |
| Gateway `404` / `5xx` rate | API or Auth unavailable (9.1, 9.3) |
| `up == 0` | Scrape target failure (9.4 B) |
| Container restarts increasing | Crash loops (9.5) |

**Recommendation:** implement these as Prometheus or Grafana alert rules.

## 11. Evidence

Stored in `evidence/`:

| File | Shows |
|---|---|
| `P9-31_Restart-Policies-Applied.png` | All 12 containers on `unless-stopped`; worker already at `restarts=1` |
| `P9-31b_Worker-Startup-Crash.png` | Worker `BrokerUnreachableException` crash and successful restart |
| `P9-32_Self-Recovery-Crash.png` | R1: Auth, API and worker recovering automatically |
| `P9-33_Docker-Kill-Policy.png` | R2: `exited`, exit code 137, no restart |
| `P9-34_Full-Stack-Recovery.png` | R3: recovery timeline after the Docker Desktop restart |
| `P9-35_Full-Stack-Restart-Counts.png` | R3: restart counts (worker 6) and crash-loop logs |