# Experiment 9.4 — Messaging Failure

**Project:** NEXUS Distributed Systems Laboratory  
**Phase:** 9 — Failure Engineering  
**Milestone:** 9.4 — Messaging Failure  
**Date:** 2026-12-08  
**Result:** Hypotheses confirmed; delivery guarantees demonstrated; five findings recorded

---

## 1. Objective

Verify the guarantees of the asynchronous telemetry pipeline under failure:

```text
API ──publish──► RabbitMQ (durable queues) ──deliver──► Telemetry Worker ──► PostgreSQL
```

| Run | Failure | Guarantee tested |
|---|---|---|
| A | Telemetry Worker stopped | Decoupling: the API keeps accepting work and the queue retains it |
| B | RabbitMQ restarted | Durability of queued messages; automatic reconnection of API and worker |
| C | Telemetry Worker killed (SIGKILL) during processing | At-least-once delivery combined with idempotent persistence |

Relevant design properties (Phase 7):

- Durable exchanges and queues; persistent messages.
- Worker prefetch of 10; manual acknowledgement **after** persistence.
- Duplicate detection by `EventId` before insertion.
- RabbitMQ.Client 7 (automatic connection recovery enabled by default).

Queue state was read with `rabbitmqctl list_queues`. Persistence was verified by counting `TelemetryRecords` rows with a run-specific `Source` value.

---

## 2. Run A — Telemetry Worker Unavailable

### Hypothesis

The API continues to return `202`. Messages accumulate in `nexus.telemetry.infrastructure` with no consumer. After the worker restarts, the backlog drains and every message is persisted exactly once.

### Procedure and observations

| Time | Action / observation |
|---|---|
| 03:57:46 | Steady state: infrastructure and sensor queues at 0 messages, **1 consumer each**; dead-letter queue at 6 (from experiment 9.2) |
| 03:59:22 | `docker compose stop telemetry-worker` |
| | 20 events submitted through the API: **`202 × 20`** |
| | `nexus.telemetry.infrastructure`: **20 messages, 0 consumers** |
| about 03:59:30 | Dashboard: RabbitMQ Consumers **2 → 0**; Queue Messages 6 → 26 |
| 04:04:36 | `docker compose start telemetry-worker` |
| | Backlog drained in **19.1 s** (including container start); consumers restored to 1 each |
| | `TelemetryRecords` with source `phase9-worker-down`: **20** |

### Result

**Confirmed.** A 5-minute worker outage produced **no client-facing errors**; it only delayed processing. No messages were lost or duplicated.

---

## 3. Run B — RabbitMQ Restart

### Hypotheses

| # | Hypothesis |
|---|---|
| H1 | While the broker is down, the API returns `503`. |
| H2 | Messages queued before the restart survive it (durable queues, persistent messages). |
| H3 | After the restart, the API publishes successfully without being restarted. |
| H4 | A running worker reconnects automatically. |
| H5 | Monitoring Targets detects the outage, because RabbitMQ is itself a scrape target. |

### Part 1 — Durability (worker stopped)

| Time | Action / observation |
|---|---|
| 04:10:15 | Worker stopped; 10 events submitted: **`202 × 10`**; infrastructure queue: **10 messages, 0 consumers** |
| 04:10:33 | `docker compose stop rabbitmq` |
| | `POST /api/telemetry`: **`503`** [3.6 s]; API log `Failed to publish telemetry event ac581371-…` (H1 ✓) |
| about 04:10:40 – 04:11:20 | Monitoring Targets and `sum(up)`: **5 → 4 → 5** (H5 ✓) |
| 04:11:04 | `docker compose start rabbitmq`; Docker reported **healthy after 9.1 s** |
| | Immediately after: `rabbitmqctl` failed with *"this command requires the 'rabbit' app to be running"* |
| | `POST /api/telemetry`: **`503`** [0.1 s]. The broker was not yet accepting connections (see F-9.4-3). |
| | Worker started; backlog drained |
| | `TelemetryRecords` with source `phase9-broker-restart`: **10** (H2 ✓) |

The worker was stopped for the whole of Part 1, so these 10 messages could only reach the database by surviving the broker restart inside the queue.

### Part 2 — Reconnection (worker running)

| Time | Action / observation |
|---|---|
| 04:20:47 | `docker compose restart rabbitmq`; healthy after 8.5 s; waited a further 15 s |
| | Infrastructure and sensor queues: **1 consumer each** (H4 ✓) |
| | Worker container `Up 2 minutes`. It was **not** restarted. |
| | `POST /api/telemetry`: **`202`** [0.8 s] (H3 ✓) |
| | Worker: `Processed telemetry event aca9ec2c-…` |

### Result

**All hypotheses confirmed.** H3 required the broker to finish starting (Part 2); during the not-ready window in Part 1, publishing failed fast with `503`.

---

## 4. Run C — Telemetry Worker Killed During Processing

### Hypothesis

`docker kill` (SIGKILL) terminates the worker with no graceful shutdown. Messages it has received but not acknowledged are returned to the queue and redelivered. If the kill occurs between a database commit and its acknowledgement, the redelivered message is detected as a duplicate. The final row count therefore equals the number of messages sent: **no loss and no double insertion**.

### Attempt 1 — 50 messages (inconclusive)

50 events were queued through the API (`202 × 50`), then the worker was started and killed when the queue depth first fell below 50.

The worker exited with **`137`** (SIGKILL), but the queue was already empty and all **50** rows were persisted. The worker processed the whole backlog faster than the roughly 1–2-second `rabbitmqctl` polling loop could detect progress and issue the kill. Because the kill did not land during processing, this attempt does not test redelivery.

### Attempt 2 — 500 messages

500 messages with unique `EventId` values (source `phase9-worker-kill-2`) were published directly to the exchange from a temporary container on `nexus-app-network`, using the RabbitMQ management API.

| Stage | Ready | Unacked | Consumers | Persisted |
|---|---|---|---|---|
| Backlog built (worker stopped) | **500** | 0 | 0 | 0 |
| Worker started, then killed at **04:51:09.870** | **385** | **0** | 0 | **116** |
| Worker restarted; drained in **39.8 s** | 0 | 0 | 1 | **500** |

Worker log after the restart: **1** `Telemetry event … was already processed.` entry.

### Analysis

Immediately after the kill, **385 ready + 116 persisted = 501**, one more than the 500 messages sent.

Exactly one message had been **committed to PostgreSQL but not yet acknowledged** when the worker was killed. RabbitMQ returned it to the queue with the other unacknowledged deliveries (unacked = 0 after the kill). After the restart, the worker received it again, found its `EventId` already stored, recorded a duplicate, and acknowledged it without inserting it. The final count was exactly **500**.

### Result

**Confirmed.** The run demonstrates both halves of the delivery design:

- **At-least-once delivery:** RabbitMQ redelivered every unacknowledged message, including one already processed.
- **Idempotent persistence:** duplicate detection prevented the redelivered message from being stored twice.

Together they produced **effectively-once** storage under an abrupt process failure.

---

## 5. Detection

| Mechanism | Worker down (A) | Broker down (B) | Worker killed (C) |
|---|---|---|---|
| Client responses | No errors (`202`) | `503` | No errors |
| RabbitMQ Consumers panel | **Yes** (2 → 0) | Yes | Yes |
| Queue depth panels | Yes (backlog growth) | Not while down | Yes |
| Monitoring Targets (`sum(up)`) | No | **Yes** (5 → 4) | No |
| Worker logs | Absent (no worker) | Reconnection not logged (F-9.4-5) | Absent until restart |
| Docker health status | Not available: no worker health check | Reported healthy before ready (F-9.4-3) | Not available |
| Alerting | No | No | No |

## 6. Recovery

| Scenario | Recovery | Time |
|---|---|---|
| Worker stopped (A) | Manual start; backlog processed automatically | 19.1 s to drain 20 messages |
| Broker restarted, worker running (B2) | **Automatic** reconnection of worker and API | Within 8.5 s + 15 s observation |
| Worker killed (C) | Manual start; unacknowledged messages redelivered automatically | 39.8 s to drain 385 messages |

## 7. Findings

### F-9.4-1 — Ready-message panel combines backlog with dead letters

The "RabbitMQ Ready Messages" panel showed **26**: 20 messages awaiting processing plus 6 dead-lettered messages. It cannot distinguish delayed work from permanently failed work.

**Recommendation:** separate panels (or label filters) for processing queues and the dead-letter queue; alert on dead-letter growth.

### F-9.4-2 — Worker failure is not detected actively

The worker has no Docker health check and no alert. A stopped or crashed worker was visible only through the consumer count and queue growth on the dashboard.

**Recommendation:** alert on `consumers == 0` for the processing queues and on sustained queue growth; add a worker health check (Known Limitations §19); add restart policies (experiment 9.5).

### F-9.4-3 — RabbitMQ is reported healthy before it is ready

Docker reported RabbitMQ **healthy** 9.1 s after start, but the broker application was not yet running: `rabbitmqctl` failed and publishing returned `503`. The compose health check (`rabbitmq-diagnostics ping`) verifies only that the Erlang node responds.

**Impact:** services that use `depends_on: condition: service_healthy` (the worker) can start before the broker can accept connections. This is a concrete instance of the liveness/readiness distinction.

**Recommendation:** use a readiness-oriented check, for example `rabbitmq-diagnostics -q check_running` (optionally with `check_port_connectivity`).

### F-9.4-4 — Telemetry submitted while the broker is down is rejected, not buffered

While RabbitMQ was unavailable, the API returned `503` and did not retain the event. This is a deliberate fail-visible behaviour, but the client becomes responsible for retrying.

**Recommendation (Phase 10):** document client retry expectations (for example a `Retry-After` header), or introduce a transactional outbox if events must never be rejected.

### F-9.4-5 — Broker reconnection is not visible in logs

The worker reconnected after the broker restart, but no recovery or connection events were logged at the current log level. The consumer count was the only evidence of reconnection.

**Recommendation:** subscribe to RabbitMQ.Client connection and recovery events and log them.

### Observations

- **The API publisher reconnects lazily.** After the broker became ready, the next publish succeeded without restarting the API.
- **Fast failure when not ready.** During the not-ready window, publishing failed in 0.1 s, compared with 3.6 s while the broker was fully stopped.
- **Test design lesson.** Attempt 1 showed that a failure-injection test must be slower than the system it observes. The detection loop must be able to act while the behaviour under test is still in progress.

## 8. Evidence

Stored in `evidence/`:

| File | Shows |
|---|---|
| `P9-17_Worker-Steady-State.png` | Run A steady state: queues empty, 1 consumer each |
| `P9-18_Worker-Down-Queue-Growth.png` | Worker stopped; `202 × 20`; queue at 20 with 0 consumers |
| `P9-19_Worker-Down-Dashboard-01.png` | Ready Messages panel at 26 (backlog plus dead letters) |
| `P9-19_Worker-Down-Dashboard-02.png` | Queue Messages and Consumers panels during the outage |
| `P9-20_Worker-Recovery-Drain.png` | Drain in 19.1 s; 20 rows persisted |
| `P9-21_Broker-Queued-Before-Restart.png` | Run B: 10 messages queued, worker stopped |
| `P9-22_Broker-Down__Broker_Durability.png` | `503` while down; healthy-but-not-ready window |
| `P9-22_Broker-Down_Targets_01.png` | Monitoring Targets dipping during the broker outage |
| `P9-22_Broker-Down_Targets_02.png` | `sum(up)` 5 → 4 → 5 |
| `P9-23_Drain_And_Verify.png` | 10 queued messages persisted after the restart |
| `P9-24_Broker-Worker-Reconnect.png` | Worker reconnected without restart; `202` and processed |
| `P9-25_Kill-Backlog.png` | Run C attempt 1: 50-message backlog |
| `P9-26_Kill-Mid-Processing.png` | Attempt 1: kill landed after completion (inconclusive) |
| `P9-27_Kill-Recovery-Verify.png` | Attempt 1: 50 persisted, 0 duplicates |
| `P9-28_Kill2-Backlog.png` | Attempt 2: 500 messages published |
| `P9-29_Kill2-Mid-Processing.png` | Kill at 04:51:09.870: 385 ready, 116 persisted (sum 501) |
| `P9-30_Kill2-Recovery-Verify.png` | Drained in 39.8 s; 500 persisted; 1 duplicate detected |