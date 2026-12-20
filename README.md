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
| [CONTRIBUTING.md](CONTRIBUTING.md) | How to contribute, review, and submit changes |
| [CODE_OF_CONDUCT.md](CODE_OF_CONDUCT.md) | Community standards |
| [SECURITY.md](SECURITY.md) | How to report a vulnerability privately |
| [CHANGELOG.md](CHANGELOG.md) | Notable project changes |

## Intended stack

- Frontend: Next.js App Router, React, TypeScript, Tailwind CSS
- Backend: ASP.NET Core, .NET 8, C#, Entity Framework Core, SignalR
- Data: PostgreSQL for durable state, Redis for ephemeral state
- Local development: Docker Compose

## Local prerequisites

These will be required from Phase 1 onward:

- Docker and Docker Compose
- Node.js 22+
- pnpm
- .NET 8 SDK 8.0.424, the default `dotnet` on this machine

## Contributing

Read [CONTRIBUTING.md](CONTRIBUTING.md) before opening an issue or pull request. Please follow the [Code of Conduct](CODE_OF_CONDUCT.md). Report vulnerabilities privately as described in [SECURITY.md](SECURITY.md).

## How to run

There is nothing to run yet. After Phase 1, local development will use Docker Compose for PostgreSQL and Redis, plus the Next.js app and ASP.NET Core API.
