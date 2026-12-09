# NEXUS — Distributed Systems & Network Architecture Laboratory

> A containerised distributed platform exploring application architecture, network segmentation, service communication, security boundaries, asynchronous messaging, observability and reliability engineering.

## Overview

**NEXUS** is a hands-on distributed systems and infrastructure laboratory designed to explore how modern software applications operate across multiple services, networks and infrastructure components.

The project combines application development with infrastructure, networking and system design concepts to create a realistic multi-service environment.

Rather than treating application development, networking, infrastructure and monitoring as separate concerns, NEXUS brings them together into a single engineering project.

The platform progressively introduces:

* Containerised application services
* Service-to-service communication
* Network segmentation
* Reverse proxy and API gateway architecture
* HTTPS and TLS termination
* Authentication and authorisation
* Database infrastructure
* Asynchronous messaging
* Centralised logging and metrics
* Distributed tracing
* Failure testing and recovery
* Horizontal scaling and resilience patterns
* Linux-based deployment
* Centralised application management
* Infrastructure and operational documentation

NEXUS evolves incrementally, with each development phase introducing additional architectural concepts and practical engineering challenges.

---

## Why NEXUS?

NEXUS was created as a bridge between **application development** and **infrastructure, networking and system design**.

The project provides an environment for applying software development knowledge to problems involving:

* Distributed applications
* Network architecture
* Infrastructure design
* Service isolation
* Security boundaries
* Asynchronous communication
* System observability
* Reliability engineering
* Failure recovery
* Deployment and operations

The goal is not simply to build an application, but to understand **how the components of a distributed system communicate, depend on one another, and behave when individual components fail**.

It also aims to demonstrate how independently developed services can operate together as a cohesive application ecosystem.

---

## Architecture

NEXUS follows a containerised, multi-service architecture built around independently responsible application and infrastructure components.

The current architecture consists of a horizontally scaled API, an authentication service, a telemetry worker, a database, a message broker, an HTTPS gateway and an observability stack.

### Current System Architecture

```mermaid
flowchart TD
    Client["Client / Browser"]

    subgraph Gateway["Gateway Layer"]
        Traefik["Traefik API Gateway<br/>HTTPS :8443 · HTTP :8080 → 301"]
    end

    subgraph Application["Application Layer"]
        API["ASP.NET Core API<br/>(3 replicas)"]
        Auth["Node.js Authentication Service"]
        Worker[".NET Telemetry Worker"]
    end

    subgraph Messaging["Messaging Layer"]
        RabbitMQ["RabbitMQ"]
    end

    subgraph Data["Data Layer"]
        PostgreSQL[("PostgreSQL")]
    end

    subgraph Observability["Observability Layer"]
        OTel["OpenTelemetry Collector"]
        Prometheus["Prometheus"]
        Loki["Loki"]
        Tempo["Tempo"]
        Grafana["Grafana"]
    end

    Client -->|HTTPS| Traefik
    Traefik -->|load balanced| API
    Traefik --> Auth
    Traefik --> Grafana

    API -->|token validation<br/>circuit breaker| Auth
    API -->|publish telemetry| RabbitMQ
    RabbitMQ -->|consume, prefetch 10| Worker
    Worker --> PostgreSQL
    Auth --> PostgreSQL

    API -.-> OTel
    Auth -.-> OTel
    Worker -.-> OTel

    OTel --> Prometheus
    OTel --> Loki
    OTel --> Tempo

    Prometheus --> Grafana
    Loki --> Grafana
    Tempo --> Grafana
```

TLS terminates at Traefik. Traffic between the gateway and internal services travels over the private Docker networks.

The architecture is designed around separation of responsibilities, controlled communication and clearly defined infrastructure boundaries.

Future development will extend this architecture with a dedicated centralised web application for interacting with and managing NEXUS (see Phase 12).

---

## Core Architecture Principles

### Separation of Concerns

Application logic, authentication, infrastructure, networking and observability have clearly defined responsibilities.

### Least Privilege

Services only have access to the resources and networks they require.

### Network Segmentation

System layers are isolated into appropriate network boundaries rather than placing every service on a single unrestricted network.

### Secure by Default at the Edge

External traffic is encrypted with TLS at the gateway, and plain HTTP is redirected to HTTPS.

### Observability

The system provides enough telemetry to understand what is happening internally through metrics, logs and distributed traces.

### Failure Awareness

A distributed system should be tested under failure conditions rather than only under normal operation.

### Reproducibility

Infrastructure is defined as configuration wherever practical, so that the environment can be recreated consistently.

### Documentation as Engineering

Architecture diagrams, design decisions, testing evidence, known limitations and lessons learned are maintained alongside the implementation.

---

## Technology Stack

| Area | Technology |
|---|---|
| Primary API | ASP.NET Core 10 |
| Authentication Service | Node.js 24 + Express 5 |
| Telemetry Processing | .NET 10 Worker |
| Resilience | Microsoft.Extensions.Http.Resilience (Polly) |
| Database | PostgreSQL 18 |
| Messaging | RabbitMQ 4 |
| Containerisation | Docker |
| Container Orchestration | Docker Compose |
| Reverse Proxy / API Gateway | Traefik v3.6 |
| Local TLS Certificates | mkcert |
| Metrics Collection | Prometheus v3.8 |
| Visualisation | Grafana 12.3 |
| Log Aggregation | Loki 3.6 |
| Distributed Tracing | Tempo 2.9 |
| Telemetry Collection | OpenTelemetry Collector (contrib) |
| Database Monitoring | PostgreSQL Exporter |
| Version Control | Git + GitHub |
| Documentation | Markdown + Mermaid |
| Development Environment | Windows + Docker Desktop + VS Code |
| Planned Deployment Environment | Linux virtual machine |

Technologies are introduced incrementally, with an emphasis on understanding their responsibilities and integration within the wider architecture.

---

## Network Architecture

NEXUS uses network segmentation to separate application services, database infrastructure and observability components.

| Network | Purpose |
|---|---|
| `nexus-app-network` | Application services, gateway and messaging communication |
| `nexus-db-network` | Controlled access to PostgreSQL |
| `nexus-observability-network` | Communication between monitored services and observability components |

Services are connected only to the networks required for their responsibilities.

### Exposed Ports

| Host port | Purpose |
|---|---|
| `8443` | HTTPS entry point (Traefik `websecure`) |
| `8080` | HTTP entry point — redirects to HTTPS with `301` |

All other services are reachable only on the internal Docker networks or through the gateway.

### Simplified Network Topology

```text
                  CLIENT / BROWSER
                         |
                  HTTPS (8443) / HTTP (8080 → 301)
                         v
                 +-------------------+
                 |      Traefik      |
                 | API Gateway + TLS |
                 +-------------------+
                         |
                 APPLICATION NETWORK
                         |
       +-----------------+-----------------+
       |                 |                 |
       v                 v                 v
  ASP.NET API  ----->  Node.js        RabbitMQ
  (3 replicas)          Auth              |
       |                 |                 v
       +------publish----|-----------> .NET TELEMETRY
                         |               WORKER
                  DATABASE NETWORK         |
                         |                 |
                         v                 |
                     PostgreSQL <----------+

                OBSERVABILITY NETWORK
                         |
                         v
               OpenTelemetry Collector
                         |
           +-------------+-------------+
           |             |             |
           v             v             v
       Prometheus      Loki          Tempo
           |             |             |
           +-------------+-------------+
                         |
                         v
                      Grafana
```

The network design is maintained through Docker Compose configuration, connectivity testing and architecture documentation (see `docs/networking/`).

---

## Getting Started

### Prerequisites

* Docker Desktop (or Docker Engine with the Compose plugin)
* Git
* [mkcert](https://github.com/FiloSottile/mkcert) for the local HTTPS certificate

### Run NEXUS locally

```powershell
# 1. Clone the repository
git clone https://github.com/BotsheloSekwena/nexus-distributed-systems.git
cd nexus-distributed-systems

# 2. Create your environment file and fill in your own values
copy .env.example .env

# 3. Generate a locally trusted certificate (see infrastructure/traefik/certs/README.md)
mkcert -install
mkcert -cert-file infrastructure/traefik/certs/localhost.pem `
       -key-file  infrastructure/traefik/certs/localhost-key.pem `
       localhost 127.0.0.1 ::1

# 4. Start the stack
docker compose up -d
```

`.env` and the generated certificate files are git-ignored and must never be committed.

### Access points

| Service | URL |
|---|---|
| API health | `https://localhost:8443/api/health` |
| API readiness | `https://localhost:8443/api/ready` |
| Authentication | `https://localhost:8443/auth/...` |
| Grafana | `https://localhost:8443/grafana/` |

On Windows, `curl.exe` needs `--ssl-no-revoke` with mkcert certificates. Browsers and .NET trust the certificate without any extra flags.

---

## Core Capabilities

### Application Services

* ASP.NET Core API, running as three load-balanced replicas
* Node.js authentication service
* .NET telemetry processing worker
* Liveness (`/health`) and readiness (`/ready`) endpoints
* PostgreSQL-backed application data

### Networking

* Isolated application, database and observability networks
* Controlled service communication
* Reverse proxy and gateway routing
* Network connectivity testing

### Security

* HTTPS with TLS termination at Traefik
* HTTP → HTTPS redirection
* TLS 1.2 minimum (TLS 1.0 and 1.1 refused)
* JWT-based authentication
* Role-based authorisation
* Service communication boundaries
* Environment-based secrets configuration
* Controlled infrastructure exposure

### Distributed Communication

* Synchronous HTTP communication
* RabbitMQ messaging
* Asynchronous telemetry processing
* Message acknowledgement
* Retry mechanisms
* Dead-letter handling
* Message failure recovery

### Observability

* Application and infrastructure metrics
* Custom telemetry processing metrics
* Centralised log aggregation
* Distributed tracing
* Provisioned Grafana dashboards
* Database and message broker monitoring

### Reliability Engineering

* Documented failure experiments for the API, database, authentication and messaging
* Recovery testing
* Gateway health checks that route traffic only to ready replicas
* Graceful shutdown with connection draining
* Timeouts, jittered retries and a circuit breaker on authentication calls
* Reconnection back-off for the telemetry worker
* Backpressure through RabbitMQ prefetch limits
* Container health checks and automatic restart policies

### Centralised Application Management (Planned)

A future custom NEXUS web application will provide a unified interface for interacting with the wider platform.

Potential capabilities include:

* Centralised system overview
* Service information and status
* User and access management
* Telemetry exploration
* Application activity and system history
* Role-based management functionality

This application will complement the existing observability stack rather than replace it.

**Grafana monitors NEXUS; the centralised web application will manage and interact with NEXUS.**

---

## Project Roadmap

NEXUS is developed through incremental engineering phases. Each phase introduces additional functionality and architectural capabilities while building upon the existing system.

| Phase | Title | Status |
|---|---|---|
| 1 | Foundation & Engineering Environment | ✅ Completed |
| 2 | Backend Service Architecture | ✅ Completed |
| 3 | Containerisation | ✅ Completed |
| 4 | Network Architecture & Segmentation | ✅ Completed |
| 5 | Reverse Proxy, API Gateway & HTTPS | ✅ Completed |
| 6 | Authentication & Security | ✅ Completed |
| 7 | Distributed Service Communication | ✅ Completed |
| 8 | Observability Infrastructure | ✅ Completed |
| 9 | Failure Engineering | ✅ Completed |
| 10 | Advanced Distributed Architecture | ✅ Completed |
| 11 | Linux / Virtual Machine Deployment | ⏸️ Deferred |
| 12 | Centralised Web Application & Management Dashboard | 🗓️ Planned |
| 13 | Portfolio Engineering & Documentation | 🗓️ Planned |

### Phase 1 — Foundation & Engineering Environment ✅

* Development environment
* Repository structure
* Engineering documentation
* Initial application foundation
* Development tooling

### Phase 2 — Backend Service Architecture ✅

* ASP.NET Core API
* Node.js authentication service
* PostgreSQL integration
* Initial service communication

### Phase 3 — Containerisation ✅

* Dockerfiles
* Docker Compose
* Environment configuration
* Persistent storage

### Phase 4 — Network Architecture & Segmentation ✅

* Docker networks
* Application and database network separation
* Security boundaries
* Controlled service connectivity
* Network isolation

### Phase 5 — Reverse Proxy, API Gateway & HTTPS ✅

* Traefik gateway configuration
* API and authentication service routing
* Public and internal service boundaries
* HTTPS with TLS termination at the gateway (milestone 5.4)
* Locally trusted certificates with mkcert
* HTTP → HTTPS redirection and a TLS 1.2 minimum

See `docs/security/https-tls.md`.

### Phase 6 — Authentication & Security ✅

* JWT authentication
* Authorisation
* Role-based access control
* Service authentication
* Environment-based secrets configuration

### Phase 7 — Distributed Service Communication ✅

* RabbitMQ integration
* Asynchronous telemetry processing
* Message routing
* Retry mechanisms
* Dead-letter queues
* Telemetry persistence

### Phase 8 — Observability Infrastructure ✅

* Prometheus metrics collection
* Grafana dashboard provisioning
* Loki log aggregation
* Tempo distributed tracing
* OpenTelemetry Collector
* PostgreSQL Exporter
* RabbitMQ metrics
* Application instrumentation
* Custom telemetry processing metrics
* End-to-end verification of metrics, logs and traces

See `docs/infrastructure/phase-8-test-results.md`.

### Phase 9 — Failure Engineering ✅

* API failure scenarios
* Database failure scenarios
* Authentication failure scenarios
* Messaging failure scenarios
* Recovery behaviour
* Failure documentation and findings

See `docs/failure-testing/` and `docs/infrastructure/phase-9-test-results.md`.

### Phase 10 — Advanced Distributed Architecture ✅

* Multiple API instances with load balancing
* Liveness and readiness checks
* Gateway health checks
* Graceful shutdown and connection draining
* Timeouts, retries and circuit breakers
* Graceful degradation
* Worker reconnection back-off
* Backpressure

See `docs/architecture/advanced-architecture.md` and `docs/infrastructure/phase-10-test-results.md`.

### Phase 11 — Linux / Virtual Machine Deployment ⏸️

This phase introduces a dedicated Linux virtual machine for deploying and administering NEXUS outside the primary development environment.

Planned objectives:

* Ubuntu Server virtual machine setup
* Docker, Docker Compose, Git and SSH installation
* Repository deployment on the VM
* Remote administration over SSH
* VM networking documentation (Host → VM → Docker → NEXUS networks → containers)
* SSH key authentication, firewall configuration and exposed-port review
* Least privilege, secure credentials and service isolation

**Current decision:** VM deployment is temporarily postponed because the development workstation does not have enough internal storage for an additional virtual machine. An external drive has been identified to host the VM when work resumes.

This phase is deferred rather than cancelled, and it does not block continued development in the existing Docker Desktop environment.

### Phase 12 — Centralised Web Application & Management Dashboard 🗓️

Develop a custom web application that provides a unified management and interaction interface for the NEXUS ecosystem.

Potential objectives:

* Centralised system overview
* Service status and information
* User management
* Role-based access controls
* Telemetry exploration
* Application activity and system history
* Integration with existing API endpoints
* Authentication through the existing Authentication Service
* Docker Compose integration
* Traefik gateway routing over HTTPS

The application will provide application-level management capabilities rather than duplicate Grafana's infrastructure monitoring. It can be developed independently of the deferred VM deployment phase.

### Phase 13 — Portfolio Engineering & Documentation 🗓️

* Final architecture diagrams
* Network topology documentation
* Request-flow documentation
* Failure scenarios
* Architecture Decision Records
* Testing evidence
* Deployment documentation
* Engineering lessons learned
* Final project presentation

---

## Repository Structure

The repository separates application code, infrastructure, testing, documentation and operational scripts.

```text
nexus-distributed-systems/
│
├── src/
│   ├── Api/
│   ├── Auth/
│   ├── Contracts/
│   └── TelemetryWorker/
│
├── infrastructure/
│   ├── traefik/
│   │   ├── certs/          # locally generated certificates (git-ignored)
│   │   └── dynamic/        # TLS configuration
│   └── observability/
│       ├── grafana/
│       ├── loki/
│       ├── prometheus/
│       ├── tempo/
│       ├── otel/
│       └── rabbitmq/
│
├── docs/
│   ├── architecture/
│   ├── networking/
│   ├── security/
│   ├── infrastructure/
│   ├── failure-testing/
│   ├── decisions/
│   ├── evidence/           # screenshots, one folder per phase
│   └── KNOWN_LIMITATIONS.md
│
├── tests/
├── scripts/
│
├── docker-compose.yml
├── .dockerignore
├── .env.example
├── .gitignore
└── README.md
```

The structure will evolve as additional services and capabilities are introduced.

---

## Engineering Workflow

Development follows an iterative engineering workflow:

```text
Build
  ↓
Test
  ↓
Understand
  ↓
Document
  ↓
Commit
```

Each milestone leaves behind both a working implementation and evidence of how the system was designed, tested and verified.

Examples of project evidence include:

* Architecture and network diagrams
* Terminal output
* Docker network inspection
* Connectivity tests
* API responses
* Monitoring dashboards
* Failure and recovery tests
* Git commits
* Architecture Decision Records

---

## Documentation

Architecture and engineering documentation is maintained under `docs/`:

| Folder / file | Contents |
|---|---|
| `docs/architecture/` | System design, observability design and advanced architecture |
| `docs/networking/` | Network segmentation |
| `docs/security/` | HTTPS/TLS and security design |
| `docs/infrastructure/` | Phase test results and verification evidence |
| `docs/failure-testing/` | Failure experiments and recovery findings |
| `docs/decisions/` | Architecture Decision Records (ADRs) |
| `docs/evidence/` | Verification screenshots, one folder per phase (`P<phase>-<nn>_<Title>.png`) |
| `docs/KNOWN_LIMITATIONS.md` | Known limitations and production hardening still required |

Documentation reflects the actual implementation, including design decisions, verification results and known limitations.

---

## Project Status

**Completed:** Phases 1–10, including milestone 5.4 (HTTPS/TLS)

**Deferred:** Phase 11 — Linux / Virtual Machine Deployment (storage constraints)

**Next planned:** Phase 12 — Centralised Web Application & Management Dashboard

### Completed

* Development workstation preparation
* Repository and project structure
* ASP.NET Core API and Node.js authentication service
* PostgreSQL integration
* Docker containerisation and Docker Compose infrastructure
* Network segmentation
* Traefik API gateway with HTTPS and HTTP → HTTPS redirection
* JWT authentication and authorisation
* RabbitMQ integration and asynchronous telemetry processing
* Retry and dead-letter handling
* Observability infrastructure, verified end to end
* Failure engineering experiments and documentation
* Horizontal scaling, health checks, graceful shutdown and resilience patterns

### Upcoming

* Phase 12 — Centralised Web Application & Management Dashboard
* Phase 13 — Portfolio Engineering & Documentation

### Deferred

* Phase 11 — Linux / Virtual Machine Deployment

---

## Learning Objectives

NEXUS is intended to develop practical understanding of:

* Application architecture
* Distributed systems
* Computer networking
* Containerisation
* Network segmentation
* API gateways and TLS
* Authentication and authorisation
* Message-based communication
* Infrastructure automation
* Observability
* Reliability engineering
* Linux administration
* Deployment
* System troubleshooting
* Centralised application management

---

## Long-Term Goal

The long-term goal of NEXUS is to demonstrate how a modern distributed application can be **designed, implemented, secured, deployed, observed, managed, tested and recovered as a complete system**.

The project is intentionally designed to grow from a small collection of services into a progressively more realistic distributed environment.

Ultimately, NEXUS should demonstrate not only how distributed services operate independently, but also how they can be integrated into a cohesive platform with centralised management, clear security boundaries, reliable communication and comprehensive observability.

---

## Licence

Licence information will be added once the project's distribution requirements have been finalised.
