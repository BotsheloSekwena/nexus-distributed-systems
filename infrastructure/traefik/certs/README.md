# Local TLS Certificates

This folder holds the TLS certificate and private key that Traefik uses to terminate HTTPS. They are generated on each machine and **must never be committed**; `.gitignore` excludes `*.pem` and `*.key`.

## Generate (Windows, development)

```powershell
winget install FiloSottile.mkcert
# Open a new terminal so mkcert is on the PATH, then from the repository root:
mkcert -install
mkcert -cert-file infrastructure/traefik/certs/localhost.pem `
       -key-file  infrastructure/traefik/certs/localhost-key.pem `
       localhost 127.0.0.1 ::1
```

`mkcert -install` adds a local certificate authority to the Windows trust store, so browsers and `curl.exe` trust the certificate without warnings. The certificate is valid only for `localhost`, `127.0.0.1` and `::1`.

## Expected files

| File | Purpose |
|---|---|
| `localhost.pem` | Certificate (public) |
| `localhost-key.pem` | Private key (secret) |

Traefik mounts this folder read-only at `/etc/traefik/certs` and reads the paths from `infrastructure/traefik/dynamic/tls.yml`.