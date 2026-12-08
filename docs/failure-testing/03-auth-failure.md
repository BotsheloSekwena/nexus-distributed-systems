# Experiment 9.3 — Authentication Failure

**Project:** NEXUS Distributed Systems Laboratory  
**Phase:** 9 — Failure Engineering  
**Milestone:** 9.3 — Authentication Failure  
**Date:** 2026-12-08  
**Result:** All hypotheses confirmed; three findings recorded

---

## 1. Objective

Determine how protected and unprotected requests behave when the Authentication Service is unavailable. In particular, verify that an Auth outage cannot be used to bypass authentication.

## 2. Background

Protected API requests are authorised in two stages (Phase 6):

1. **Local validation:** the API verifies the JWT's signature, issuer, audience and expiry.
2. **Online validation:** the API calls `POST http://auth:3000/internal/tokens/validate` (HttpClient timeout 3 s) to confirm the token has not been revoked, using a token-version check.

Requests that fail stage 1 never reach stage 2.

## 3. Hypotheses

| # | Hypothesis |
|---|---|
| H1 | `/auth/*` returns `404`, because the route disappears with the container (as in F-9.1-1). |
| H2 | Requests with no Auth dependency (`/api/health`) are unaffected. |
| H3 | A protected request with a **valid** token receives `503` after about 3 s. The API **fails closed**. |
| H4 | Requests with a **missing or forged** token receive `401` immediately, because they are rejected in stage 1 without calling Auth. |
| H5 | After recovery, a token issued before the outage is accepted without logging in again, because JWT sessions are not held in Auth's memory. |

## 4. Steady State

Recorded at **03:45:56**. A token was obtained through `POST /auth/login` beforehand and held in a local variable.

| Request | Result |
|---|---|
| `GET /auth/health` | `200 {"status":"healthy","service":"nexus-auth"}` |
| `GET /api/health` | `200 {"status":"healthy","service":"nexus-api"}` |
| `POST /api/telemetry` (valid token) | `202` [2.1 s] |
| `POST /api/telemetry` (no token) | `401` [0.1 s] |

## 5. Failure Injection

```powershell
docker compose stop auth
```

Injected at **03:46:11**. The container reported `Exited (0)`.

## 6. Observations

| Request | Result | Hypothesis |
|---|---|---|
| `GET /auth/health` | `404 page not found` | H1 ✓ |
| `POST /auth/login` | `404 page not found` [0 s] | H1 ✓ |
| `GET /api/health` | `200` | H2 ✓ |
| `POST /api/telemetry` (valid token) | **`503`** [**3.2 s**] | H3 ✓ |
| `POST /api/telemetry` (no token) | **`401`** [0 s] | H4 ✓ |
| `POST /api/telemetry` (forged token `not.a.jwt`) | **`401`** [0.1 s] | H4 ✓ |

API log:

```text
Auth token validation could not be completed.
```

### 6.1 Distributed trace

TraceQL (Grafana Explore, Tempo):

```traceql
{resource.service.name="nexus-api" && name="POST /telemetry" && status=error}
```

Trace `cee00075…` at 03:46:19: `POST /telemetry` on `nexus-api`, **status `error`**, duration **3.24 s**. The duration matches the API's 3-second timeout for its call to the Auth Service.

## 7. Detection

| Mechanism | Detected the failure? |
|---|---|
| Client responses | Yes: `404` on `/auth`, `503` on protected API routes |
| API logs (Loki) | Yes: `Auth token validation could not be completed.` |
| Traces (Tempo) | Yes: `POST /telemetry` spans with error status and about 3.2 s duration |
| Monitoring Targets (`sum(up)`) | No. The Auth Service is not a scrape target. |
| Alerting | No. No alert rules are configured. |

## 8. Recovery

```powershell
docker compose start auth
```

Started at **03:51:27**.

| Measure | Result |
|---|---|
| Recovery type | Manual |
| Time to `GET /auth/health` → `200` | **9.2 s** |
| `POST /api/telemetry` with the **pre-outage token** | **`202`** [0.4 s]. H5 ✓ |
| `POST /auth/login` (new login) | `200` [0.5 s] |

The recovery loop polled `/auth/health` rather than `/auth/login`, because login is rate-limited to 5 attempts per 15 minutes.

## 9. Result

All five hypotheses were **confirmed**. The Auth outage did not weaken authentication: requests the API could not fully validate were rejected, not admitted.

## 10. Findings

### F-9.3-1 — The Auth Service is a single point of failure for all protected requests

Online token validation makes every protected request depend on the Auth Service at request time. When Auth is unavailable, all protected functionality is unavailable, even though the API can validate token signatures locally.

**Trade-off:** this is a deliberate security choice. Online validation enables immediate revocation through the token-version check, at the cost of availability. Failing closed is the correct default for a security boundary.

**Recommendation (Phase 10):** reduce the dependency without weakening revocation. For example, cache successful validation results for a short, bounded period, so that brief Auth outages do not affect recently validated tokens.

### F-9.3-2 — Every protected request waits for the full timeout during an outage

Each protected request waited about 3.2 seconds before receiving `503`. Under load, these waiting requests would hold API resources and increase latency for all clients, potentially spreading the failure beyond the Auth Service.

**Recommendation (Phase 10):** a circuit breaker on the Auth validation client. After repeated failures, it fails immediately for a cool-down period instead of waiting for each timeout.

### F-9.3-3 — Auth unavailability is reported as `404` at the gateway

As with the API (F-9.1-1), the `/auth` route is defined by container labels and disappears with the container, so clients receive `404 Not Found` rather than `503 Service Unavailable`.

**Recommendation (Phase 10):** as for F-9.1-1.

### Observations

- **Authentication is preserved under failure.** Missing and forged tokens were rejected in 0–0.1 s, before any dependency on the Auth Service. The outage did not create a bypass.
- **Sessions survive an Auth restart.** A token issued before the outage remained valid afterwards. No session state was lost, because JWT sessions are stateless.
- **First-request latency.** The first protected request in the steady state took 2.1 s, compared with 0.4 s after recovery, consistent with cold paths after a period of inactivity.

## 11. Evidence

Stored in `evidence/`:

| File | Shows |
|---|---|
| `P9-13_Auth-Steady-State.png` | Steady state: `202` with a valid token, `401` without |
| `P9-14_Auth-Failure.png` | `404` on `/auth`, `503` after 3.2 s with a valid token, `401` for missing and forged tokens |
| `P9-15_Auth-Failure-Trace.png` | Tempo: `POST /telemetry` span with error status, 3.24 s |
| `P9-16_Auth-Recovery.png` | Recovery in 9.2 s; pre-outage token accepted; new login succeeds |