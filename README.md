# Huddle

Huddle is a browser-based social hangout platform. People can show up without an account, find others, join a room, and do something together.

**Show up. Find people. Do something together.**

The product is anonymous-first, mobile-first, activity-driven, and real-time. The initial audience is adults aged 18 and above.

## Current status

Phase 1 is in progress. Durable state uses a local SQLite file. Redis can be started with Docker Compose. The ASP.NET Core API is a layered skeleton in `apps/api` (`API`, `Application`, `Domain`, `Persistence`). The Next.js web app in `apps/web` has the lobby shell, light and dark themes, and a developer status chip that calls the API health endpoint.

## Walking Skelethon
```
API  →  Application  →  Domain
                 ↘  Persistence  →  Domain
```

## Documentation

| Document | Purpose |
| --- | --- |
| [docs/PRODUCT_OVERVIEW.md](docs/PRODUCT_OVERVIEW.md) | Product principles, audience, and MVP scope |
| [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) | System design, modules, realtime, and data model |
| [docs/IMPLEMENTATION_PLAN.md](docs/IMPLEMENTATION_PLAN.md) | Phased delivery plan and definition of done |
| [docs/SECURITY.md](docs/SECURITY.md) | Threat model, controls, and security requirements |
| [docs/DESIGN.md](docs/DESIGN.md) | Design system: colour tokens, type, components, themes |
| [docs/DEVELOPMENT.md](docs/DEVELOPMENT.md) | Local infrastructure setup and verification |
| [CONTRIBUTING.md](CONTRIBUTING.md) | How to contribute, review, and submit changes |
| [CODE_OF_CONDUCT.md](CODE_OF_CONDUCT.md) | Community standards |
| [SECURITY.md](SECURITY.md) | How to report a vulnerability privately |
| [CHANGELOG.md](CHANGELOG.md) | Notable project changes |

## Intended stack

- Frontend: Next.js App Router, React, TypeScript, Tailwind CSS
- Backend: ASP.NET Core, .NET 8, C#, Entity Framework Core, SignalR
- Data: SQLite for durable state, Redis for ephemeral state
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

Start Redis:

```bash
cp .env.example .env
docker compose up -d --wait
docker compose ps
```

Start the API after Compose is healthy:

```bash
dotnet run --project apps/api/API/API.csproj
```

Then open `http://localhost:5095/swagger`. The current skeleton does not yet expose `/health`.

Start the web app in another terminal:

```bash
cd apps/web
cp .env.example .env.local
pnpm install
pnpm dev
```

Then open `http://localhost:3000`. The "Dev" chip in the header calls `GET /health`. That endpoint is not on the current API skeleton yet. See [docs/DEVELOPMENT.md](docs/DEVELOPMENT.md) for ports, configuration, and shutdown.
