# Local development

This guide starts the Phase 1 infrastructure: PostgreSQL and Redis. The API and web app are added in later issues.

## Prerequisites

- Docker and Docker Compose
- Node.js 22+
- pnpm
- .NET 8 SDK 8.0.424

Confirm the SDK:

```bash
dotnet --version
```

The repository pins that SDK in `global.json`.

## Start PostgreSQL and Redis

1. Copy the example environment file:

```bash
cp .env.example .env
```

2. Replace the local placeholder passwords in `.env` if you want different values.

3. Start the stack:

```bash
docker compose up -d --wait
```

4. Confirm both services are healthy:

```bash
docker compose ps
```

PostgreSQL is published on `localhost:5433` by default so it does not collide with a local PostgreSQL already using `5432`. Redis is published on `localhost:6379`.

## Stop the stack

```bash
docker compose down
```

To delete local database and Redis volumes as well:

```bash
docker compose down -v
```

## Configuration

- `.env.example` lists every local variable name.
- `.env` is git-ignored and holds machine-specific values.
- `config/logging.json` defines structured logging defaults and the fields that must never be logged.
- Connection strings and passwords come from environment configuration. They are not hardcoded in application source.

## CI

GitHub Actions starts the same Compose stack and waits for PostgreSQL and Redis to become healthy, then restores, builds, and tests the backend and frontend once those projects exist.

## Current limitation

Issue #2 provides infrastructure only. API health checks and the web lobby arrive in issues #3 and #4.
