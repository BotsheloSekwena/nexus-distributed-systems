# Phase 9 — Failure Engineering Test Results

**Project:** NEXUS Distributed Systems Laboratory  
**Phase:** 9 — Failure Engineering  
**Date:** 2026-11-24 to 2026-12-08  
**Status:** Complete

---

## 1. Location of the Full Results

Phase 9's roadmap deliverable is the [`docs/failure-testing/`](../failure-testing/README.md) folder. It contains each experiment in full: hypotheses, steady state, failure injection, observations, detection, recovery, findings and evidence.

This document summarises the results for consistency with the other phase test reports.

| Experiment | Document |
|---|---|
| Method, summary and findings register | [README](../failure-testing/README.md) |
| 9.1 — API failure | [01-api-failure.md](../failure-testing/01-api-failure.md) |
| 9.2 — Database failure | [02-database-failure.md](../failure-testing/02-database-failure.md) |
| 9.3 — Authentication failure | [03-auth-failure.md](../failure-testing/03-auth-failure.md) |
| 9.4 — Messaging failure | [04-messaging-failure.md](../failure-testing/04-messaging-failure.md) |
| 9.5 — Recovery | [05-recovery.md](../failure-testing/05-recovery.md) |

## 2. Results Summary

| Experiment | Failure injected | Key result |
|---|---|---|
| 9.1 API | `docker compose stop api` | Failure isolated to the API; clients received `404` rather than `503`. Manual recovery in 9.9–11.5 s. |
| 9.2 Database | PostgreSQL stopped (60 s, 26 s, 74 s) | **Auth Service crash found and fixed.** The worker absorbed the 26 s outage through retries and dead-lettered the message in the 74 s outage. API database health returned `200` while unhealthy. |
| 9.3 Auth | `docker compose stop auth` | Protected requests failed closed (`503` after 3.2 s); missing and forged tokens still received `401`; pre-outage tokens remained valid. |
| 9.4 Messaging | Worker stopped; broker restarted; worker killed mid-backlog | No client errors while the worker was down; queued messages survived a broker restart; a SIGKILL during a 500-message backlog gave exactly 500 rows, with 1 redelivered message detected as a duplicate. |
| 9.5 Recovery | Process crash; `docker kill`; Docker Desktop restart | Restart policies added. Crashes recovered in 4–12 s; the whole stack recovered after a Docker restart in about 4.5 min; `docker kill` is treated as an operator action. |

## 3. Changes Made

| Change | Verified in |
|---|---|
| Auth Service: `pg.Pool` with error handling and a 2-second connection timeout | 9.2 |
| `restart: unless-stopped` on all services | 9.5 |

## 4. Findings

Twenty-one findings were recorded in the [findings register](../failure-testing/README.md#5-findings-register). Several were addressed in Phase 10; see [Advanced Distributed Architecture §7](../architecture/advanced-architecture.md#7-phase-9-findings-addressed).

## 5. Evidence

Screenshots `P9-01` to `P9-35` are referenced from each experiment document and stored in `docs/evidence/phase-09-failure-engineering/`.
