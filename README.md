# NEXUS — Distributed Systems & Network Architecture Laboratory

> A containerized distributed platform exploring application architecture, network segmentation, service communication, security boundaries, asynchronous messaging, and observability.

## Overview

**NEXUS** is a hands-on distributed systems and infrastructure laboratory designed to explore how modern software applications operate across multiple services, networks, and infrastructure components.

The project combines application development with infrastructure, networking, and system design concepts to create a realistic multi-service environment.

Rather than treating application development, networking, infrastructure, and monitoring as separate concerns, NEXUS brings them together into a single engineering project.

The platform progressively introduces:

* Containerized application services
* Service-to-service communication
* Network segmentation
* Reverse proxy and API gateway architecture
* Authentication and authorization
* Database infrastructure
* Asynchronous messaging
* Centralized logging and metrics
* Distributed tracing
* Failure testing and recovery
* Linux-based deployment
* Centralized application management
* Infrastructure and operational documentation

NEXUS is designed to evolve incrementally, with each development phase introducing additional architectural concepts and practical engineering challenges.

---

## Why NEXUS?

NEXUS was created as a bridge between **application development** and **infrastructure, networking, and system design**.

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

NEXUS follows a containerized, multi-service architecture built around independently responsible application and infrastructure components.

The current architecture consists of an API, authentication service, telemetry worker, database, message broker, reverse proxy, and observability infrastructure.

### Current System Architecture

```mermaid
flowchart TD
    Client["Client / External Access"]

    subgraph Gateway["Gateway Layer"]
        Traefik["Traefik API Gateway"]
    end

    subgraph Application["Application Layer"]
        API["ASP.NET Core API"]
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

    Client --> Traefik
    Traefik --> API
    Traefik --> Auth

    API --> RabbitMQ
    RabbitMQ --> Worker
    Worker --> PostgreSQL
    API --> PostgreSQL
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

The architecture is designed around separation of responsibilities, controlled communication, and clearly defined infrastructure boundaries.

Future development will extend this architecture with a dedicated centralised web application for interacting with and managing NEXUS.

---

## Core Architecture Principles

NEXUS is developed around several engineering principles.

### Separation of Concerns

Application logic, authentication, infrastructure, networking, and observability should have clearly defined responsibilities.

### Least Privilege

Services should only have access to the resources and networks they require.

### Network Segmentation

Different system layers should be isolated into appropriate network boundaries rather than placing every service on a single unrestricted network.

### Observability

The system should provide enough telemetry to understand what is happening internally through metrics, logs, and distributed traces.

### Failure Awareness

A distributed system should be tested under failure conditions rather than only under normal operation.

### Reproducibility

Infrastructure should be defined as configuration wherever practical so that the environment can be recreated consistently.

### Documentation as Engineering

Architecture diagrams, design decisions, testing evidence, and lessons learned should be maintained alongside the implementation.

---

## Technology Stack

| Area | Technology |
|---|---|
| Primary API | ASP.NET Core 10 |
| Authentication Service | Node.js 24 + Express 5 |
| Telemetry Processing | .NET 10 Worker |
| Database | PostgreSQL 18 |
| Containerization | Docker |
| Container Orchestration | Docker Compose |
| Reverse Proxy / API Gateway | Traefik v3 |
| Messaging | RabbitMQ 4 |
| Metrics Collection | Prometheus |
| Visualization | Grafana |
| Log Aggregation | Loki |
| Distributed Tracing | Tempo |
| Telemetry Collection | OpenTelemetry Collector |
| Database Monitoring | PostgreSQL Exporter |
| Version Control | Git + GitHub |
| Documentation | Markdown + Mermaid |
| Development Environment | Windows + VS Code |
| Future Deployment Environment | Linux Virtual Machine |

Technologies are introduced incrementally, with an emphasis on understanding their responsibilities and integration within the wider architecture.

---

## Network Architecture

NEXUS introduces network segmentation to separate application services, database infrastructure, and observability components.

The current Docker environment uses dedicated networks:

| Network | Purpose |
|---|---|
| `nexus-app-network` | Application services, gateway and messaging communication |
| `nexus-db-network` | Controlled access to PostgreSQL infrastructure |
| `nexus-observability-network` | Communication between monitored services and observability components |

Services are connected only to the networks required for their responsibilities.

### Simplified Network Topology

```text
                  CLIENT / EXTERNAL ACCESS
                            |
                            v
                  +-------------------+
                  |       Traefik     |
                  |   API Gateway     |
                  +-------------------+
                            |
                    APPLICATION LAYER
                            |
             +--------------+--------------+
             |              |              |
             v              v              v
          ASP.NET        Node.js       RabbitMQ
            API            Auth            |
             |              |              |
             +--------------+              |
                            |               v
                       DATABASE       .NET TELEMETRY
                       NETWORK          WORKER
                            |               |
                            v               v
                       PostgreSQL <---------+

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

The network design is maintained through Docker Compose configuration, connectivity testing, and architecture documentation.

---

## Core Capabilities

### Application Services

* ASP.NET Core API
* Node.js authentication service
* .NET telemetry processing worker
* Health and readiness endpoints
* PostgreSQL-backed application data

### Networking

* Isolated Docker networks
* Application network
* Database network
* Observability network
* Controlled service communication
* Reverse proxy and gateway routing
* Network connectivity testing

### Security

* JWT-based authentication
* Role-based authorization
* Service communication boundaries
* Environment-based secrets configuration
* Controlled infrastructure exposure
* Security testing

### Distributed Communication

* Synchronous HTTP communication
* RabbitMQ messaging
* Asynchronous telemetry processing
* Message acknowledgement
* Retry mechanisms
* Dead-letter handling
* Message failure recovery

### Observability

* Application metrics
* Infrastructure metrics
* Centralized log aggregation
* Distributed tracing
* Grafana dashboards
* Service monitoring
* Database and message broker monitoring

### Reliability Engineering

Planned reliability capabilities include:

* Service failure testing
* Database failure testing
* Message broker failure testing
* Recovery testing
* Timeouts
* Retries
* Circuit breakers
* Graceful degradation
* Backpressure

### Centralised Application Management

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

### Phase 1 — Foundation & Engineering Environment

<badge color="success">Completed</badge>

* Development environment
* Repository structure
* Engineering documentation
* Initial application foundation
* Development tooling

### Phase 2 — Backend Service Architecture

<badge color="success">Completed</badge>

* ASP.NET Core API
* Node.js authentication service
* PostgreSQL integration
* Initial service communication

### Phase 3 — Containerization

<badge color="success">Completed</badge>

* Dockerfiles
* Docker Compose
* Environment configuration
* Persistent storage

### Phase 4 — Network Architecture & Segmentation

<badge color="success">Completed</badge>

* Docker networks
* Application and database network separation
* Security boundaries
* Controlled service connectivity
* Network isolation

### Phase 5 — Reverse Proxy & API Gateway

<badge color="success">Completed</badge>

* Traefik gateway configuration
* API routing
* Authentication service routing
* Gateway integration
* Public and internal service boundaries

### Phase 6 — Authentication & Security

<badge color="success">Completed</badge>

* JWT authentication
* Authorization
* Role-based access control
* Service authentication
* Environment-based secrets configuration

### Phase 7 — Distributed Service Communication

<badge color="success">Completed</badge>

* RabbitMQ integration
* Asynchronous telemetry processing
* Message routing
* Retry mechanisms
* Dead-letter queues
* Telemetry persistence

### Phase 8 — Observability Infrastructure

<badge color="success">Completed</badge>

* Prometheus metrics collection
* Grafana dashboard provisioning
* Loki log aggregation
* Tempo distributed tracing
* OpenTelemetry Collector
* PostgreSQL Exporter
* RabbitMQ metrics
* Application instrumentation
* Custom telemetry processing metrics

The observability infrastructure has been introduced. End-to-end verification of custom application metrics, logs, and distributed traces remains part of this phase.

### Phase 9 — Failure Engineering

<badge color="success">Completed</badge>

* Service failure scenarios
* Database failure scenarios
* Messaging failure scenarios
* Recovery behaviour
* Reliability testing
* Failure documentation

### Phase 10 — Advanced Distributed Architecture

<badge color="success">Completed</badge>

* Multiple API instances
* Load balancing
* Health and readiness
* Timeouts
* Retries
* Circuit breakers
* Graceful degradation
* Backpressure

### Phase 11 — Linux / Virtual Machine Deployment

<badge color="warning">Deferred — Storage Constraints</badge>

This phase will introduce a dedicated Linux virtual machine for deploying and administering NEXUS outside the primary development environment.

Planned objectives:

* Linux virtual machine setup
* Docker deployment
* SSH administration
* VM networking
* Firewall configuration
* Remote deployment
* Environment isolation

**Current decision:** VM development is temporarily postponed because the available workstation storage is insufficient to comfortably accommodate the additional virtual machine environment.

This phase is deferred rather than cancelled. Its objectives remain part of the long-term NEXUS roadmap.

Importantly, Phase 11 is not a blocker for continued application development. Work on other features can proceed using the existing Windows and Docker Desktop environment.

### Phase 12 — Centralised Web Application & Management Dashboard

<badge color="info">Planned</badge>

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
* Traefik gateway routing

The application will provide application-level management capabilities rather than duplicate Grafana's infrastructure monitoring functionality.

This phase can be developed independently of the deferred VM deployment phase.

### Phase 13 — Portfolio Engineering & Documentation

<badge color="secondary">Planned</badge>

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

The repository separates application code, infrastructure, testing, documentation, and operational scripts.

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
│   └── decisions/
│
├── tests/
│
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

Each major milestone should leave behind both a working implementation and evidence of how the system was designed, tested, and verified.

Examples of project evidence include:

* Architecture diagrams
* Network diagrams
* Terminal output
* Docker network inspection
* Connectivity tests
* API responses
* Monitoring dashboards
* Failure tests
* Recovery tests
* Git commits
* Architecture Decision Records

---

## Documentation

Architecture and engineering documentation is maintained under `docs/`.

Documentation areas include:

```text
docs/
├── architecture/
├── networking/
├── security/
├── infrastructure/
└── decisions/
```

Architecture decisions are recorded as **Architecture Decision Records (ADRs)** where appropriate.

Documentation should reflect the actual implementation, including design decisions, verification results, and known limitations.

---

## Project Status

**Current Development Focus:** Phase 8 — Observability Verification

**Next Planned Feature:** Phase 12 — Centralised Web Application & Management Dashboard

**Deferred Milestone:** Phase 11 — Linux / Virtual Machine Deployment

### Completed

* Development workstation preparation
* Repository and project structure
* ASP.NET Core API
* Node.js authentication service
* PostgreSQL integration
* Docker containerization
* Docker Compose infrastructure
* Network segmentation
* Traefik API gateway
* JWT authentication and authorization
* RabbitMQ integration
* Asynchronous telemetry processing
* Retry and dead-letter handling
* Initial observability infrastructure
* Grafana dashboard provisioning

### In Progress

* End-to-end observability verification
* Custom telemetry metrics verification
* Log collection verification
* Distributed tracing verification

### Upcoming

* Phase 9 — Failure Engineering
* Phase 10 — Advanced Distributed Architecture
* Phase 12 — Centralised Web Application & Management Dashboard
* Phase 13 — Portfolio Engineering & Documentation

### Deferred

* Phase 11 — Linux / Virtual Machine Deployment

The VM milestone has been postponed due to storage constraints. This does not prevent development from continuing in the existing environment.

---

## Learning Objectives

NEXUS is intended to develop practical understanding of:

* Application architecture
* Distributed systems
* Computer networking
* Containerization
* Network segmentation
* API gateways
* Authentication and authorization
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

The long-term goal of NEXUS is to demonstrate how a modern distributed application can be **designed, implemented, secured, deployed, observed, managed, tested, and recovered as a complete system**.

The project is intentionally designed to grow from a small collection of services into a progressively more realistic distributed environment.

Ultimately, NEXUS should demonstrate not only how distributed services operate independently, but also how they can be integrated into a cohesive platform with centralised management, clear security boundaries, reliable communication, and comprehensive observability.

---

## License

License information will be added once the project's distribution requirements have been finalized.
