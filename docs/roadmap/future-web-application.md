# NEXUS — Centralised Web Application & Management Dashboard

## 1. Feature Overview

NEXUS is intended to evolve beyond its current distributed backend architecture into a system that can be managed and interacted with through a centralised web application.

The proposed **Centralised NEXUS Web Application** will provide a unified interface through which users can access, monitor, and manage the different components of the NEXUS ecosystem.

The objective is to establish a dedicated application-facing management interface rather than relying on individual service endpoints, command-line operations, or infrastructure monitoring tools.

This is a planned future development feature. It must not be confused with the observability infrastructure introduced during Phase 8.

## 2. Architectural Distinction: Grafana vs. NEXUS Web Application

An important architectural decision is that the centralised web application and Grafana serve different purposes.

### Grafana — Infrastructure Observability

Grafana is responsible for monitoring the technical health and performance of NEXUS infrastructure.

The existing observability stack consists of:

- **Prometheus:** Metrics collection and querying.
- **Grafana:** Metrics visualisation and dashboards.
- **Loki:** Centralised log aggregation.
- **Tempo:** Distributed tracing.
- **OpenTelemetry Collector:** Collection and routing of telemetry data.

Grafana provides visibility into infrastructure performance, service availability, resource consumption, database activity, message queues, and application telemetry.

### Centralised NEXUS Web Application — System Management

The proposed web application will serve as the primary management and interaction interface for NEXUS.

Rather than simply displaying infrastructure metrics, it should provide meaningful application-level functionality and expose appropriate operations through the existing backend services.

The distinction is:

- Grafana answers: **How is NEXUS performing?**
- The NEXUS web application answers: **What is happening within NEXUS, and what can an authorised user do about it?**

The two systems should complement one another rather than duplicate functionality.

## 3. Proposed Functional Scope

The following areas represent the intended direction of the feature. They are proposed capabilities, not confirmed or implemented functionality.

### 3.1 Centralised System Overview

Provide a landing dashboard that presents a consolidated view of the NEXUS ecosystem.

Potential information includes:

- Overall application status.
- Availability of individual services.
- Registered system components.
- Recent system activity.
- Relevant telemetry summaries.
- Important system events and alerts.

The dashboard should give users a useful overview without attempting to recreate Grafana's infrastructure monitoring panels.

### 3.2 Service Management

Provide visibility into the individual services that make up NEXUS.

Potential capabilities:

- View registered services and their status.
- Inspect service information and health-check results.
- Identify unavailable or degraded components.
- View relevant service activity.
- Navigate to service-specific information.

Any operational actions must be implemented through authorised backend operations. The web application must not bypass Docker, service boundaries, or existing security controls.

### 3.3 User Management

Provide a centralised interface for managing users and their access to NEXUS.

Potential capabilities:

- View registered users.
- Inspect user roles and permissions.
- Create and update user accounts where authorised.
- Manage account access.
- Apply role-based restrictions to management functionality.

The application should integrate with the existing Authentication Service rather than introduce a separate authentication mechanism.

### 3.4 Telemetry Management

Provide an application-level view of telemetry flowing through NEXUS.

Potential capabilities:

- View recently received telemetry events.
- Inspect telemetry categories and measurements.
- View event timestamps and sources.
- Identify processing failures or rejected events.
- Navigate to relevant event information.

The existing telemetry ingestion architecture should remain intact:

1. The API receives telemetry.
2. RabbitMQ distributes telemetry messages.
3. The Telemetry Worker processes messages.
4. Processed telemetry is persisted in PostgreSQL.

The web application should consume appropriate backend APIs rather than connect directly to RabbitMQ or bypass the Telemetry Worker.

### 3.5 Activity and System History

Provide a centralised view of relevant application-level activity.

Potential information:

- Recent user activity.
- Administrative changes.
- Important system events.
- Telemetry processing activity.
- Relevant historical records.

Where appropriate, this should integrate with existing audit logging rather than introducing duplicate audit mechanisms.

## 4. Proposed Technical Architecture

The web application should integrate with the existing NEXUS architecture.

Current backend components include:

- .NET 10 API.
- Node.js 24 / Express 5 Authentication Service.
- PostgreSQL 18.
- RabbitMQ 4.
- .NET 10 Telemetry Worker.
- Traefik v3.6.1 reverse proxy/API gateway.

The existing infrastructure also includes the Phase 8 observability stack.

### Architectural principles

1. **API-first integration:** The web application should communicate with NEXUS through the existing API and explicitly designed endpoints.
2. **Preserve service boundaries:** Do not allow the frontend to communicate directly with internal databases, RabbitMQ, or other infrastructure components.
3. **Centralised authentication:** Reuse the existing Authentication Service and JWT-based authentication architecture.
4. **Role-based authorisation:** Enforce permissions on the backend, not merely by hiding frontend controls.
5. **Containerisation:** The web application should be deployed as an additional Docker Compose service.
6. **Gateway integration:** Traefik should provide the external entry point and route requests to the appropriate services.
7. **Observability integration:** The web application should participate in the existing OpenTelemetry instrumentation and monitoring architecture where appropriate.

## 5. Potential Technology Direction

The frontend technology has not yet been finalised.

A suitable approach should prioritise:

- Maintainability.
- Clear separation between frontend and backend.
- Integration with REST APIs.
- Responsive interface design.
- Authentication and authorisation support.
- Compatibility with the existing Docker environment.

The AI assistant continuing this project should evaluate suitable frontend technologies before making a recommendation. It should not introduce a framework or significantly restructure the backend without first examining the existing repository.

## 6. Security Considerations

Security must remain consistent with the existing NEXUS architecture.

Important requirements:

- Reuse the existing JWT authentication flow.
- Enforce backend authorisation for all privileged operations.
- Never expose database credentials or internal service secrets to the frontend.
- Do not expose PostgreSQL or RabbitMQ management interfaces publicly.
- Validate all user input on the backend.
- Protect administrative operations.
- Avoid hardcoded credentials, API keys, and tokens.
- Ensure sensitive operations are recorded through appropriate audit logging.

The frontend must never be treated as the security boundary.

## 7. Integration with Existing NEXUS Phases

The centralised web application should build upon the existing project rather than replace any completed functionality.

| Existing component | Relationship to the web application |
|---|---|
| Phase 4 — Network Segmentation | Preserve existing network isolation |
| Phase 5 — Traefik API Gateway | Provide routing to the web application |
| Phase 6 — Authentication Security | Reuse JWT authentication and authorisation |
| Phase 7 — Distributed Telemetry | Expose telemetry through appropriate API endpoints |
| Phase 8 — Observability | Integrate with monitoring without duplicating Grafana |

The web application should be treated as a distinct future development phase.

## 8. Suggested Development Approach

Implementation should be incremental.

### Stage 1 — Repository and Architecture Assessment
- Examine the current repository structure.
- Understand existing API endpoints and authentication.
- Identify existing user, telemetry, and audit functionality.
- Identify missing backend endpoints.
- Establish how the frontend will integrate with Traefik.

### Stage 2 — Frontend Foundation
- Select an appropriate frontend framework.
- Establish the project structure.
- Create the centralised application layout.
- Implement authentication integration.
- Establish reusable navigation and interface components.

### Stage 3 — System Overview
- Build the main dashboard.
- Display service availability.
- Display relevant application-level information.
- Integrate existing API endpoints.

### Stage 4 — Management Functionality
- Introduce service information views.
- Implement user management.
- Introduce telemetry exploration.
- Integrate relevant activity and audit information.

### Stage 5 — Infrastructure Integration
- Add the frontend to Docker Compose.
- Configure Traefik routing.
- Configure environment variables.
- Verify communication with the backend.
- Integrate OpenTelemetry instrumentation where appropriate.

### Stage 6 — Testing and Documentation
- Test authentication and authorisation.
- Verify role restrictions.
- Test API communication.
- Validate application functionality.
- Document architectural decisions and known limitations.
- Update the project documentation.

## 9. Important Development Constraints

The AI assistant continuing this work must follow these principles:

- Do not assume the proposed functionality already exists.
- Inspect the current repository before implementing anything.
- Do not unnecessarily rewrite existing backend services.
- Preserve existing authentication and security boundaries.
- Avoid duplicating Grafana functionality.
- Do not introduce unnecessary infrastructure.
- Keep the implementation consistent with the existing distributed architecture.
- Test functionality before declaring it complete.
- Document changes and outstanding limitations.

The established project workflow should remain:

**Build → Test → Understand → Document → Commit**

## 10. Intended Outcome

The long-term goal is to make NEXUS feel like a cohesive distributed application rather than a collection of independently operated services.

A user should be able to access one centralised web interface, authenticate, understand the current state of the application, explore relevant system information, and perform authorised management operations.

Grafana will continue to provide infrastructure observability, while the custom NEXUS web application will provide the application-level management experience.

**The central architectural principle: Grafana monitors NEXUS; the Centralised NEXUS Web Application manages and interacts with NEXUS.**

---

## Handover Status

**Feature:** Centralised NEXUS Web Application & Management Dashboard  
**Status:** Proposed / Future Development  
**Implementation:** Not yet confirmed  
**Existing dependency:** NEXUS backend, authentication, API gateway, telemetry architecture and observability infrastructure  
**Next action:** Review the current repository and produce a concrete frontend architecture and implementation plan before beginning development.