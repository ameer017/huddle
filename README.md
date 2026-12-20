# Huddle

Huddle is a browser-based social hangout platform. People can show up without an account, find others, join a room, and do something together.

**Show up. Find people. Do something together.**

The product is anonymous-first, mobile-first, activity-driven, and real-time. The initial audience is adults aged 18 and above.

## Current status

Phase 0 is complete: repository inspection, architecture, data model, security posture, and implementation plan.

The application has not been implemented yet. Phase 1 starts only after this architecture is approved.

## Documentation

| Document | Purpose |
| --- | --- |
| [docs/PRODUCT_OVERVIEW.md](docs/PRODUCT_OVERVIEW.md) | Product principles, audience, and MVP scope |
| [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) | System design, modules, realtime, and data model |
| [docs/IMPLEMENTATION_PLAN.md](docs/IMPLEMENTATION_PLAN.md) | Phased delivery plan and definition of done |
| [docs/SECURITY.md](docs/SECURITY.md) | Threat model, controls, and security requirements |

## Intended stack

- Frontend: Next.js App Router, React, TypeScript, Tailwind CSS
- Backend: ASP.NET Core, .NET 10 LTS, C#, Entity Framework Core, SignalR
- Data: PostgreSQL for durable state, Redis for ephemeral state
- Local development: Docker Compose

## Local prerequisites

These will be required from Phase 1 onward:

- Docker and Docker Compose
- Node.js 22+
- pnpm
- .NET 10 SDK (current machine has SDK 10.0.200; pin and upgrade to the latest 10.0 patch before implementation)

The repository is not yet a git repository. Initialise git in Phase 1 if you want version control from the first code commit.

## How to run

There is nothing to run yet. After Phase 1, local development will use Docker Compose for PostgreSQL and Redis, plus the Next.js app and ASP.NET Core API.
