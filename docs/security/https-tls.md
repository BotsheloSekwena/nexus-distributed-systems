# HTTPS and TLS — Milestone 5.4

**Project:** NEXUS Distributed Systems Laboratory  
**Milestone:** 5.4 — HTTPS/TLS (carried over from Phase 5, completed before Phase 11)  
**Date:** 2026-12-09  
**Status:** Implemented and verified at runtime

---

## 1. Purpose

Before this milestone, every request to NEXUS travelled over plain HTTP. Credentials sent to `/auth/login`, the JWTs returned by Auth, and Grafana's session cookie could all be read by anything able to observe the traffic.

This milestone introduces HTTPS at the gateway, so traffic between a client and NEXUS is encrypted and the client can verify it is talking to the real server.

## 2. Design: TLS Termination at Traefik

```
Browser / curl                 Traefik (gateway)                 Internal services
──────────────    HTTPS       ─────────────────    plain HTTP   ─────────────────────
https://localhost:8443  ───▶  websecure :443   ───────────────▶  api-1/2/3, auth, grafana
                              (decrypts here)    (Docker networks)

http://localhost:8080   ───▶  web :80
                              301 → https://localhost:8443/...
```

**TLS termination** means the encrypted connection ends at the gateway. Traefik holds the certificate and private key, decrypts each request, routes it, and forwards it to the service over plain HTTP inside the Docker networks.

This design was chosen because:

- **One place holds the certificate.** The API replicas, Auth and Grafana need no certificate handling, and adding a replica needs no TLS change.
- **Routing still works.** Traefik must read the path (`/api`, `/auth`, `/grafana`) to route, which requires the decrypted request.
- **Internal traffic is already isolated.** Services are only reachable on the private Docker networks (see `docs/networking/network-segmentation.md`), so the untrusted segment is the one between the client and the gateway.

The trade-off is that traffic between Traefik and the services is not encrypted (see §8).

## 3. Entry Points and Ports

| Entry point | Container port | Host port | Behaviour |
|---|---|---|---|
| `web` | 80 | 8080 | Redirects every request to HTTPS (`301`) |
| `websecure` | 443 | 8443 | Terminates TLS and routes to services |

The routers `nexus-api`, `nexus-auth`, `nexus-auth-health` and `nexus-grafana` are attached to `websecure` only, with `tls=true`. No service can be reached over plain HTTP; the `web` entry point only redirects.

Grafana's `GF_SERVER_ROOT_URL` was changed to `https://localhost:8443/grafana/`, so the links and redirects it generates use HTTPS.

## 4. HTTP → HTTPS Redirection

Configured on the `web` entry point in `docker-compose.yml`:

```yaml
- "--entrypoints.web.http.redirections.entrypoint.to=:8443"
- "--entrypoints.web.http.redirections.entrypoint.scheme=https"
- "--entrypoints.web.http.redirections.entrypoint.permanent=true"
```

- `permanent=true` returns **301 Moved Permanently**, which tells clients the HTTPS address is the correct one.
- `to=:8443` is used instead of `to=websecure` because the container listens on 443 but the host publishes 8443. Redirecting to the entry point name would send the browser to `https://localhost/` (port 443), where nothing is listening.

Existing commands and documentation that use `http://localhost:8080` continue to work for `GET` requests through the redirect. However, a client may resend a redirected `POST` as a `GET` without its body, so requests with a body (for example `/auth/login` and `/api/telemetry`) should use `https://localhost:8443` directly.

## 5. Certificates

### 5.1 Why mkcert

A self-signed certificate would encrypt traffic, but no browser or client trusts it, so every request would show a warning or need verification disabled. Disabling verification hides exactly the attacks TLS exists to prevent.

[mkcert](https://github.com/FiloSottile/mkcert) creates a **local certificate authority (CA)** and installs it in the operating system's trust store. Certificates issued by that CA are then trusted by Windows, Chrome, Edge and .NET on this machine, with full verification left on.

### 5.2 Generation

The steps are in `infrastructure/traefik/certs/README.md`. In summary:

```powershell
winget install FiloSottile.mkcert
mkcert -install
mkcert -cert-file infrastructure/traefik/certs/localhost.pem `
       -key-file  infrastructure/traefik/certs/localhost-key.pem `
       localhost 127.0.0.1 ::1
```

| Property | Value |
|---|---|
| Issuer | `mkcert development CA` |
| Names (Subject Alternative Names) | `localhost`, `127.0.0.1`, `::1` |
| Valid from | 9 December 2026 |
| Expires | 9 March 2029 |

The certificate viewer shows the Common Name as `<Not Part Of Certificate>`. This is expected: modern clients match the hostname against the Subject Alternative Names and ignore the Common Name.

### 5.3 Keeping the key out of Git

`localhost.pem` and `localhost-key.pem` are ignored by the existing `*.pem` rule in `.gitignore`. Each developer generates their own certificate, and the mkcert root CA key (stored in mkcert's own folder, outside the repository) never leaves their machine. Only `README.md` is committed in `infrastructure/traefik/certs/`.

## 6. Traefik TLS Configuration

`infrastructure/traefik/dynamic/tls.yml` is loaded by Traefik's file provider:

```yaml
tls:
  stores:
    default:
      defaultCertificate:
        certFile: /etc/traefik/certs/localhost.pem
        keyFile: /etc/traefik/certs/localhost-key.pem
  options:
    default:
      minVersion: VersionTLS12
```

- **Default certificate:** served for every HTTPS request, so routers only need `tls=true`.
- **`minVersion: VersionTLS12`:** TLS 1.0 and 1.1 are deprecated (RFC 8996) and are refused. TLS 1.2 and 1.3 are accepted.
- Both the `dynamic` and `certs` folders are mounted **read-only** into the Traefik container.
- `--providers.file.watch=true` lets Traefik reload the certificate without a restart when it is renewed.

## 7. Verification

Screenshots are stored in [`docs/evidence/phase-05-api-gateway-https/`](../evidence/phase-05-api-gateway-https/).

| # | Test | Command / action | Result | Evidence |
|---|---|---|---|---|
| 1 | Certificate generated | `mkcert -install`, then `mkcert … localhost 127.0.0.1 ::1` | Local CA installed in the system trust store; certificate created | P5-4-01 |
| 2 | Key not tracked by Git | `git status`, `git check-ignore -v` | Only `README.md` and `tls.yml` shown; key ignored by `.gitignore:64:*.pem` | P5-4-01b |
| 3 | Stack redeployed | `docker compose up -d` | Traefik, Grafana, Auth and the three API replicas recreated | P5-4-01b |
| 4 | HTTPS works with verification on | `curl.exe --ssl-no-revoke https://localhost:8443/api/health` | `{"status":"healthy",...}` **200** | P5-4-02a |
| 5 | Certificate is from the local CA | Certificate issuer check | `mkcert development CA` | P5-4-02a |
| 6 | HTTP redirects to HTTPS | `curl.exe -I http://localhost:8080/api/health` | **301** → `https://localhost:8443/api/health`; following it returns **200** | P5-4-02a |
| 7 | TLS 1.1 refused | `curl.exe` limited to TLS 1.1 (`--tls-max 1.1`) | `tlsv1 alert protocol version` (refused by Traefik) | P5-4-02b |
| 8 | TLS 1.2 accepted | `curl.exe` limited to TLS 1.2 | **200** | P5-4-02b |
| 9 | TLS 1.3 accepted | `curl.exe` requiring TLS 1.3 | **200** | P5-4-02b |
| 10 | Browser trusts the certificate | Chrome → `https://localhost:8443/grafana/login` | No warning; "Connection is secure", "Certificate is valid" | P5-4-03 |
| 11 | Certificate details in browser | Chrome certificate viewer | Issued by `mkcert development CA`; valid 9 Dec 2026 – 9 Mar 2029 | P5-4-03 |

Chrome shows a "tune" (sliders) icon rather than a padlock for secure connections; the connection details are under that icon.

### 7.1 Note on `--ssl-no-revoke`

Windows `curl.exe` uses Schannel, which checks whether a certificate has been revoked. mkcert certificates have no revocation endpoint, so the check fails with `CRYPT_E_NO_REVOCATION_CHECK` and curl reports status `000`. `--ssl-no-revoke` skips only the revocation lookup; the chain, hostname and expiry are still verified. Chrome, Edge and .NET do not have this problem with the same certificate, which confirms the certificate itself is trusted.

The HTTPS checks in tests 4–6 did not use `--insecure` / `-k`, which would disable verification entirely.

## 8. Limitations

| Limitation | Impact | Planned resolution |
|---|---|---|
| Traffic between Traefik and services is plain HTTP | Anything able to read the Docker networks can read requests, including JWTs | Acceptable while all services share one host; mutual TLS or a service mesh would be needed across hosts |
| The certificate is trusted only on this machine | Other devices would show a certificate warning | Phase 11 uses a certificate for the VM (Let's Encrypt or an internal CA) |
| Redirect target `:8443` is specific to local ports | Would be wrong if HTTPS were published on another port | Phase 11 publishes HTTPS on 443 and redirects with `to=websecure` |
| HSTS not enabled | A first visit over HTTP could be intercepted before the redirect | Deliberately skipped: HSTS applies to the whole host, so on `localhost` it would force HTTPS on every other local development server. Enable on the VM's real hostname |
| Windows `curl.exe` needs `--ssl-no-revoke` | Extra flag in test commands | Not needed with a public CA that publishes revocation information |
| Certificate expires 9 March 2029 | HTTPS fails after expiry | Re-run the `mkcert` command; Traefik reloads automatically |
| Internal services (Prometheus, RabbitMQ management, Tempo, Loki) are not behind HTTPS | Not exposed through the gateway, so no change in exposure | Unchanged; only gateway-routed services are in scope |

## 9. Files Changed

| File | Change |
|---|---|
| `docker-compose.yml` | `websecure` entry point, HTTP → HTTPS redirect, file provider, ports `8080`/`8443`, certificate and dynamic-config mounts, `tls=true` on routers, Grafana root URL |
| `infrastructure/traefik/dynamic/tls.yml` | New: default certificate and TLS 1.2 minimum |
| `infrastructure/traefik/certs/README.md` | New: certificate generation steps |
| `docs/security/https-tls.md` | New: this document |
| `docs/KNOWN_LIMITATIONS.md` | §8 updated for local HTTPS |
