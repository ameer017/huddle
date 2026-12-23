# Local development

This guide starts the Phase 1 stack: PostgreSQL, Redis, the ASP.NET Core API, and the Next.js web app.

## Prerequisites

- Docker and Docker Compose
- Node.js 22+
- pnpm
- .NET 8 SDK 8.0.424

Install commit hooks from the repository root:

```bash
pnpm install
```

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

## Start the API

From the repository root, with Compose already healthy:

```bash
dotnet run --project apps/api/API/API.csproj
```

The current API skeleton listens on `http://localhost:5095` by default and opens Swagger in Development. It does not yet load the repository `.env` file, expose `/health`, or emit `X-Correlation-ID`. Those Phase 1 host behaviours will return as the layered projects are filled in. The API must not invent lobby counts, rooms, or other product data.

Build and test:

```bash
dotnet restore apps/api/api.sln
dotnet build apps/api/api.sln --configuration Release
dotnet test apps/api/api.sln --configuration Release
```

The solution does not include test projects yet. When integration tests return, they must use the Compose PostgreSQL and Redis values from `.env`.

Local mock seed data lives in `apps/api/mock-data.json`. It is for development play only. Do not load it in production, and do not treat it as live lobby presence.

## Start the web app

The Next.js app lives in `apps/web` and has its own `pnpm-lock.yaml`. With the API running:

```bash
cd apps/web
cp .env.example .env.local
pnpm install
pnpm dev
```

Open `http://localhost:3000`. It redirects to `/lobby` (Discover).

Web configuration, read from `apps/web/.env.local`:

- `NEXT_PUBLIC_API_BASE_URL`: the API origin, default `http://localhost:5080`. Point this at the running API. The current skeleton listens on `http://localhost:5095` until the host is wired to the `.env` URLs. CORS, when restored, should allow the web origin from `WEB_BASE_URL` in the root `.env` (default `http://localhost:3000`).
- `NEXT_PUBLIC_DEV_STATUS`: the developer status chip is shown in development and hidden in production builds. Set `true` or `false` to override.

The developer status chip (mobile header, or the bottom of the desktop sidebar) calls `GET /health` from the browser and shows what the API reports. A 503 still shows each service's status; a timeout after 10 seconds or a refused connection shows "Can't reach the API".

Web checks:

```bash
pnpm lint
pnpm typecheck
pnpm test
pnpm build
```

Web file names follow `<domain>.<name>`: lowercase, with hyphens inside a part, for example `health.fetch.ts`, `health.dev-status-chip.tsx` and `nav.items.ts`. Tests add `.test` (`health.fetch.test.ts`). Next.js route files such as `page.tsx` and `layout.tsx` keep their required names. `pnpm test` fails if a file breaks this rule.

### Tests

All web tests live in `apps/web/tests/`, never next to the code. The folders mirror `src/`, so the tests for `src/features/health/health.fetch.ts` are in `tests/features/health/health.fetch.test.ts`. `pnpm test` fails if a test file is added inside `src/`.

```
tests/
  vitest.setup.ts          # runs before every test
  factories/               # build test data
    health.factory.ts      # buildHealthReport, buildHealthResult, buildHealthViewOptions…
    http.factory.ts        # buildJsonResponse, buildHtmlResponse, buildNetworkFailure
  support/                 # render helpers
    render.providers.tsx   # renderWithProviders, renderHookWithProviders
    query.client.tsx       # createTestQueryClient, queryWrapper
  features/ components/ internationalization/ lib/ app/   # suites, mirroring src/
```

- Import code under test with `@/…` and test helpers with `@tests/…`.
- Build data with a factory instead of writing objects out by hand. Start from the defaults and override only what the test is about: `buildHealthReport({ checks: { redis: "Unhealthy" } })`.
- Factory functions are named `build<Thing>`. Add a new `<domain>.factory.ts` when a feature needs test data, for example `rooms.factory.ts`.
- Render anything that reads data or text through `renderWithProviders(<Thing />, { locale: "fr" })`. Pass a `queryClient` when the test needs to seed or read the cache.

### Adding or changing text

Every word people read in the web app comes from the translation files in `apps/web/src/internationalization/messages/`. English (`messages.en.ts`) is the source; French, Portuguese, Spanish and Arabic sit next to it.

1. Add the English text to `messages.en.ts` under a sensible key, for example `lobby.rooms.start`.
2. Add the same key to `messages.fr.ts`, `messages.pt.ts`, `messages.es.ts` and `messages.ar.ts`. If you can't translate it yet, copy the English and say so in the PR so someone can fill it in.
3. Use it with `const { t } = useInternationalization()` in client components, or `const { t } = await getInternationalization()` in server components and metadata: `t("lobby.rooms.start")`. Values go in braces: `t("health.checkedAt", { time })`.

Three checks stop text from slipping through:

- `pnpm typecheck` fails if a language is missing a key, has an extra one, or a key is misspelt.
- `pnpm lint` fails if text is written straight into a component (`<p>Hello</p>`), into `aria-label`, `alt`, `title` or `placeholder`, or into a component's text props such as `title`, `description` or `label` (`<EmptyState title="Nobody here" />`). Those props take a translation key (`title="lobby.title"`) or `t(...)`. Any other prop holding words with spaces fails too; plain values like `variant="primary"` are fine.
- `pnpm test` fails if a translation drops or renames a `{placeholder}`, or is left empty.

Use `start`/`end` classes (`ps-4`, `me-2`, `text-start`, `border-e`) instead of `left`/`right`, so layouts flip correctly for Arabic.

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

GitHub Actions lints commit messages, starts the same Compose stack and waits for PostgreSQL and Redis to become healthy, then restores, builds, and tests the backend. The frontend job installs `apps/web` with the frozen lockfile, then runs `pnpm lint`, `pnpm build` and `pnpm test`.
