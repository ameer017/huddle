# Local development

This guide starts the Phase 1 stack: SQLite, Redis, the ASP.NET Core API, and the Next.js web app.

## Prerequisites

- Docker and Docker Compose
- Node.js 22+
- pnpm
- .NET 10 SDK 10.0.405

Install commit hooks from the repository root:

```bash
pnpm install
```

Confirm the SDK:

```bash
dotnet --version
```

The repository pins that SDK in `global.json`.

## Start Redis

1. Copy the example environment file:

```bash
cp .env.example .env
```

2. Replace the local placeholder passwords in `.env` if you want different values.

3. Start the stack:

```bash
docker compose up -d --wait
```

4. Confirm Redis is healthy:

```bash
docker compose ps
```

SQLite does not need Docker. The database file is `apps/api/Huddle.db`. Redis is published on `localhost:6379`.

## Start the API

From the repository root, with Compose already healthy:

```bash
dotnet run --project apps/api/API/API.csproj
```

The API loads the repository `.env` file when it is present, listens on the HTTPS launch profile at `https://localhost:5001` by default, and opens Swagger in Development. On startup it migrates SQLite. Development also loads the local mock seed; Production migrates and does not seed. Outside Development the API honours `X-Forwarded-For` and `X-Forwarded-Proto` from the reverse proxy, so HTTPS cookies and `/health` work when TLS terminates in front of Kestrel. Responses send `X-Content-Type-Options`, `Referrer-Policy`, `X-Frame-Options`, and a Content Security Policy. Production uses `default-src 'none'` and does not use `unsafe-eval`. `GET /health` reports `api`, `sqlite`, and `redis` separately. A dependency that is down makes the overall status `Unhealthy` and the response 503. The payload never includes connection strings, passwords, or exception details. Correlation IDs are not emitted yet. The API must not invent lobby counts, rooms, or other product data.

Build and test:

```bash
dotnet restore apps/api/api.sln
dotnet build apps/api/api.sln --configuration Release
dotnet test apps/api/api.sln --configuration Release
```

`apps/api/Domain.Tests` holds Domain unit tests. `apps/api/Application.Tests` holds guest session, room, chat, and activity use-case tests. Neither needs SQLite or Redis. `apps/api/Persistence.Tests` and `apps/api/API.Tests` use a temporary SQLite file. Redis tests must use the Compose values from `.env`. API tests cover cookie flags, expired session rejection, absolute session expiry, age attestation, nickname and avatar validation, rate limits, `/health`, room authorization, invitation joins, expired invitations, invite reissue, my rooms, concurrent capacity, SignalR membership, message length, reconnect snapshots, leave with stale presence, matchmaking enqueue and cleanup, activity hidden-state payloads, hidden-state regression checks, server scoring and timers, submit-as-another-player rejection, activity reconnect snapshots, report/block/mute, report chat snapshots that survive retention, host kick authorization, host mute after rejoin, kicked-guest live delivery, membership-only participant lists, blocked-guest chat and activity filtering, Redis-shared rate limits, chat flood blocks, session-scoped room bans after a new guest session, lobby/chat/matchmaking performance baselines, Content Security Policy headers, MVP scope checks that communities and accounts stay unimplemented, and public responses that must not leak token material or internal IDs.

Room APIs require an onboarded guest cookie. `GET /api/rooms` lists active public rooms. `GET /api/rooms/mine` lists active rooms the guest already belongs to, including private rooms. `POST /api/rooms` creates a public or private room; a private create returns the invitation token once. The private-room host can `POST /api/rooms/{publicId}/invitations` to mint a new invite and revoke the previous token. `GET /api/rooms/{publicId}` is open to any onboarded guest for public rooms and only to members for private rooms. `GET /api/rooms/{publicId}/participants` requires active membership. `POST /api/rooms/{publicId}/join` joins a public room. Private rooms are joined with `POST /api/invitations/join` and a JSON body `{ "token": "..." }`. `POST /api/rooms/{publicId}/leave` leaves a room. The private-room host can `POST /api/rooms/{publicId}/close`. The host of a public or private room can `POST /api/rooms/{publicId}/kick` and `POST /api/rooms/{publicId}/mute` with `{ "guestPublicId": "gst_..." }`. A kick removes the guest, drops their live presence, and bans that guest session from rejoining. A host mute stops that participant from sending chat or typing, including after they leave and rejoin on the same guest session. Knowing a private room public ID is not enough to read or join it. Guest and room limits share one Redis IP rate limiter. Invitation tokens are stored hashed, travel in the request body, and must not be logged.

Safety APIs require an onboarded guest cookie. `POST /api/reports` files a report with `{ "guestPublicId", "roomPublicId", "reason", "details" }`. Reasons are `harassment`, `hate`, `sexual-content`, `spam`, `impersonation`, and `other` (details required for `other`, max 1,000 characters). `POST /api/blocks` blocks another participant in a shared room. `POST /api/mutes` hides that participant's messages and typing for the muter in that room. A block hides each guest from the other in the same room experience: messages, typing, presence, the participant list, and activity snapshots. A second report of the same guest in the same room from the same session is ignored. Filing a report stores up to 20 nearby room messages on the report. That snapshot stays after ordinary chat retention hides those messages, and public APIs do not return it. Reports are limited to 10 per minute per IP. Bans, blocks, mutes, and host mutes are bound to the current guest session. After a chat or report flood, that IP is blocked from those writes for 60 seconds. There is no stranger direct-message API.

Lobby presence requires an onboarded guest cookie. `POST /api/presence/heartbeat` marks the guest online in Redis for 45 seconds. `GET /api/presence` lists online guests by public ID, nickname, and avatar. Discover heartbeats while the app is open and shows that list. Presence responses never include internal session IDs.

Matchmaking requires an onboarded guest cookie. `POST /api/matchmaking/quick` queues by activity. `POST /api/matchmaking/custom` queues by activity, group size, and language. Interests are stored and unused by the matcher. A duplicate enqueue returns the existing open ticket. `GET /api/matchmaking/tickets/current` returns the queued or matched ticket for reconnect, including the public guests waiting in the same queue. `DELETE /api/matchmaking/tickets/current` leaves the queue. `POST /api/matchmaking/tickets/current/decline` leaves a matched room. Redis holds the live queues, per-queue locks, disconnect grace, and seen markers. SQLite holds tickets and matched rooms. A background worker matches waiting guests, expires tickets, and rehydrates Redis from SQLite. A queued guest who never joins the lobby must keep calling `GET /api/matchmaking/tickets/current`; otherwise the ticket leaves after the disconnect grace. Reading the matched room, joining the room hub, or receiving `MatchFound` on the lobby counts as accepting the match. Leaving a matched room declines the ticket and frees the guest to queue again. Matched rooms are private, have no host, and use the formed group size as capacity. Knowing a matched room public ID is not enough to read or join it. Matchmaking writes share the IP rate limiter.

The lobby SignalR hub is `/hubs/lobby`. It authenticates with the `huddle-guest` cookie, requires CSRF on negotiate, and checks the web origin. The server pushes `MatchFound` and `TicketChanged`. A disconnect starts a short grace period; if the guest does not return, a queued ticket leaves the queue.

Activities are server-authoritative. A matched room gets a pending activity session when the match is formed. The host of a public or private room can start Trivia Battle, Would You Rather, or Find the Impostor with `POST /api/rooms/{publicId}/activity/start`. Any matched-room member can start once enough players are present. `GET /api/rooms/{publicId}/activity` returns the filtered snapshot for the current guest, including after reconnect. A reconnect snapshot catches up every expired phase before it is returned. `POST /api/rooms/{publicId}/activity/actions` submits a vote, trivia answer, clue, or impostor vote for the cookie guest only. Clients cannot set another player's identity, score, or role. Tests fail if a secret appears in an unauthorised payload or if a client can set score or role. Trivia correct answers stay off the payload until reveal. Would You Rather individual votes stay hidden until the group reveal. Would You Rather prompts are fetched on the server from `https://dumbapis.com/would-you-rather` when the game starts, split into two options, and stored on the session. If that API is unavailable, the local Would You Rather catalog is used. Trivia Battle questions and categories come from Open Trivia DB on the server. `GET /api/trivia/categories` lists the live categories for an onboarded guest. Starting trivia fetches multiple-choice questions, optionally for one category, stores the deck on the session, and keeps the correct option off the payload until reveal. If Open Trivia DB cannot supply a full deck, the local trivia catalog is used. The impostor does not receive the secret word, and impostor identity stays hidden until reveal. Each impostor category has more than one possible word, so the public category does not give the secret away. After a game starts, only active activity participants can read the snapshot. After a Trivia or Would You Rather reveal, the round enters a timed discussion phase. Players ask each other questions through the existing room chat hub. Timers, scoring, and round progression run on the server. The activity SignalR hub is `/hubs/activity`. Hub methods are `JoinActivity`, `GetSnapshot`, `Start`, and `Submit`. The server pushes `ActivityState` to each guest with that guest's filtered view. Activity writes share the IP rate limiter.

Live room chat uses the SignalR hub at `/hubs/room`. The connection authenticates with the `huddle-guest` cookie. Negotiate and other hub POSTs must send `X-CSRF-Token`. Hub requests must send the configured web origin. Hub methods are `JoinRoom`, `GetSnapshot`, `LeaveRoom`, `SendMessage`, `StartTyping`, and `StopTyping`. Clients send a room public ID and message body only. The server loads membership, stamps the sender and time, and rejects bodies outside 1 to 500 characters. `GetSnapshot` returns membership, recent messages, presence, typing, room state, and whether this guest is host-muted (`isMuted`) after reconnect. Non-members cannot join the hub group or read the snapshot. Presence and typing live in Redis. SignalR is configured for a Redis backplane. Guest, room, chat, report, and hub-connect limits share one Redis IP rate limiter, so the counters apply across API instances. Hub method calls use that same limiter through a SignalR filter, because a WebSocket connection is one HTTP request. The hub sends `MessageReceived`, `TypingChanged`, and `PresenceChanged` only to guests who have not blocked or muted the sender. Host moderation pushes `ModerationNotice`.

`GET /api/guest/csrf` issues the `huddle-csrf` cookie and token. The CSRF cookie is `Secure` and `HttpOnly`. HTTPS responses set `SameSite=None`, and HTTP responses set `SameSite=Lax`. The web app keeps the JSON token in memory and sends it as `X-CSRF-Token`. State-changing `/api` requests must send that value in the `X-CSRF-Token` header. Guest session middleware resolves the `huddle-guest` cookie on every REST request. `POST /api/guest/create-session` creates or recovers the guest session and sets the `huddle-guest` cookie as `Secure` and `HttpOnly`, with `SameSite=None` on HTTPS and `SameSite=Lax` on HTTP. Guest writes are rate-limited per client IP: 10 session create-or-recover requests, 30 other writes, and 30 CSRF issues per minute. `GET /api/guest/session` returns the current guest from that cookie. `POST /api/guest/attest-age` records age attestation. `PATCH /api/guest/update-profile` stores nickname and avatar only after age attestation, and only for a catalog avatar ID such as `fox` or `mask-01`. Guest responses are the public profile only: public ID, nickname, avatar, age attestation, and onboarding state. `POST /api/guest/logout` revokes the session and clears the cookie. Development CORS allows the web origin from `Web:Origin` or `WEB_BASE_URL`. The HTTPS launch profile is enough for the API: HTTPS cookie responses use `SameSite=None`, so the HTTP page at `http://localhost:3000` can send them.

Local mock seed data lives in `apps/api/snippet`, one `.txt` file per collection, such as `guest-session.txt`. It is for development play only. Do not load it in production, and do not treat it as live lobby presence.

## Start the web app

The Next.js app lives in `apps/web` and has its own `pnpm-lock.yaml`. With the API running:

```bash
cd apps/web
cp .env.example .env.local
pnpm install
pnpm dev
```

Open `http://localhost:3000`: the guest entry screen. "I'm 18+, let's go" starts a guest session, then "Make your guest" saves a nickname and avatar and opens the lobby. The guest stays signed in across reloads until the session ends.

The web app needs the API running for anything past the entry screen. Start it on the port the web app expects:

```bash
DOTNET_ROLL_FORWARD=Major ASPNETCORE_ENVIRONMENT=Development ASPNETCORE_URLS=http://localhost:5001 WEB_BASE_URL=http://localhost:3000 dotnet run --project apps/api/API --no-launch-profile
```

`DOTNET_ROLL_FORWARD=Major` is only needed when the .NET 10 SDK isn't installed; run it from a folder outside the repo in that case, because `global.json` pins 10.0.405. The guest cookies are `Secure`: Chromium-based browsers keep them on `http://localhost`. If another browser doesn't keep you signed in, run both apps over HTTPS.

Web configuration, read from `apps/web/.env.local`:

- `NEXT_PUBLIC_API_BASE_URL`: the API origin, default `http://localhost:5001`. Point this at the running API. The API's CORS must allow the web origin (`WEB_BASE_URL`, default `http://localhost:3000`), with credentials, or the guest cookie won't be sent.
- `WEB_BASE_URL`: the public origin of this web app, default `http://localhost:3000`, with no trailing slash. `robots.txt`, the sitemap, and absolute metadata (canonical, Open Graph, Twitter) use it. It is server-only; do not prefix it with `NEXT_PUBLIC_`. The API uses the same name for CORS and SignalR origin checks, so keep the two values identical.
- `NEXT_PUBLIC_DEV_STATUS`: the developer status chip is shown in development and hidden in production builds. Set `true` or `false` to override.

Web responses send a Content Security Policy. Production uses a per-request nonce and does not use `unsafe-eval`. The policy allows the configured `NEXT_PUBLIC_API_BASE_URL` origin and its SignalR websocket. Development still allows `unsafe-eval` because React uses it for debugging.

Crawlers: `GET /robots.txt` allows `/` and disallows the guest app, rooms, invites, session screens, `/api/`, and `/hubs/`. `GET /sitemap.xml` lists only the public entry page. Lobby, activities, hangouts, settings, welcome, session-ended, rooms, and `/join/…` send `noindex, nofollow`. Invitation tokens never appear in robots, the sitemap, or metadata.

Guest session in the web app:

- `/` is the entry screen, `/welcome` is "Make your guest", `/session-ended` explains an expired session. Every other page sits in `src/app/(app)/` behind `GuestGate`, which only lets an onboarded guest in and shows "Getting your spot ready" while it checks. Guest sessions are the MVP identity. There is no communities page, registration, or account recovery. Communities appear only as a disabled nav item and a lobby teaser.
- The session is the API's `huddle-guest` cookie (`HttpOnly`), which the web app never reads. The guest comes from `GET /api/guest/session` through TanStack Query (`features/guest/guest.queries.ts`), and is checked again when the tab regains focus, which is how an expired session is noticed.
- The anti-forgery token from `GET /api/guest/csrf` is kept in memory only and sent as `X-CSRF-Token` on every POST and PATCH. Nothing about the session goes in `localStorage` or `sessionStorage`; a test checks this.
- The API stores age attestation and onboarding separately, so the web app keeps the order: the entry button starts the session and records 18+, and only then can a nickname and avatar be saved. If a save is refused with 403 because age was never attested, the guest is sent back to the entry screen.

Rooms in the web app:

- `/rooms` (Hangouts) lists rooms the guest is already in from `GET /api/rooms/mine` (including private rooms) and open public rooms from `GET /api/rooms`, and checks again every 30 seconds. Rooms you're already in open without joining again. "Start a room" makes a public or private room; a private room shows its invite as a ticket straight away. Closing the ticket takes the host into the room, since private rooms aren't on the public list.
- `/rooms/[publicId]` is the live room. It opens the SignalR hub at `/hubs/room` (the guest cookie goes along; the anti-forgery header is sent on the opening handshake), calls `JoinRoom`, and keeps messages, presence and typing in the TanStack Query cache. Opening a public room's link joins it first. After a dropped connection it reconnects on its own (straight away, then after 2, 5, 10, 15 and 30 seconds), joins again and loads a fresh snapshot; after that it shows "Lost the connection" with Try again (which also fetches a fresh anti-forgery token). Events that arrive before the room has loaded are held and replayed. When someone leaves, the room asks for a fresh `GetSnapshot`, because the hub sends the same "left" event for a dropped connection and a real leave; "headed out" only shows if they stay gone for 5 seconds. Leaving the screen inside the app (Leave, Back, the sidebar, the browser's back button) calls `POST /api/rooms/{publicId}/leave`. Closing the tab can't be caught reliably (a reload looks the same), so those seats need clearing on the API side. The private-room host can mint a new invite from Room details (`POST /api/rooms/{publicId}/invitations`); the previous link stops working. A room that reaches its expiry time while you're in it switches to "This room has closed".
- `/join/[token]` is a private invite link. The token goes to `POST /api/invitations/join` in the body, then the page moves to the room so the invite leaves the address bar. Someone without a guest yet makes one first: the invite rides along in the address (`/?invite=…`, then `/welcome?invite=…`) so a refresh on the way keeps it, and they are taken to the invite after. It never goes into web storage.
- To try it, open the app in two different browsers (or a normal and a private window), make a guest in each, and open the same room. The API's `WEB_BASE_URL` must be the web app's exact origin, or the hub refuses the connection.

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

GitHub Actions lints commit messages, scans git history with Gitleaks, fails on vulnerable NuGet packages or `pnpm audit` findings at moderate severity or higher, starts Redis with Compose and waits for it to become healthy, then restores, builds, and tests the backend. Recorded lobby, chat, and matchmaking baselines live in `docs/PERFORMANCE.md`. The frontend job installs `apps/web` with the frozen lockfile, then runs `pnpm lint`, `pnpm build` and `pnpm test`. After CI succeeds on `main`, the Fly Deploy workflow builds and releases the API to `api-huddle`. That workflow reads the `FLY_API_TOKEN` repository secret. Netlify continues to deploy the web app from its own GitHub connection.

## Test deploy

The web app is configured for Netlify in `netlify.toml`. The API is configured for Fly.io in `fly.toml`, with the image built from `Dockerfile`. Redis stays on the hosted instance. SQLite lives on a Fly volume at `/data/Huddle.db`. Pushes to `main` deploy the API automatically after CI passes. A manual `fly deploy` is still valid for a one-off release.

Netlify must run the Next.js Runtime (`@netlify/plugin-nextjs`). The deploy log should say it is using that runtime, and the deploy should upload functions. If Netlify only uploads the raw `.next` folder, every route returns Page not found.

Set these in the Netlify UI before the first production build:

- `NEXT_PUBLIC_API_BASE_URL`: the Fly API origin, for example `https://huddle-api.fly.dev`
- `WEB_BASE_URL`: the exact Netlify origin, with no trailing slash, for example `https://huddle.example`. robots.txt, the sitemap, and share metadata use this value.
- `NEXT_PUBLIC_DEV_STATUS=true` if the health chip should show during the test

Set these as Fly secrets, never in `fly.toml`:

- `ConnectionStrings__Redis`
- `WEB_BASE_URL`: the exact Netlify origin, with no trailing slash

`fly.toml` keeps one machine running so SignalR and the matchmaking worker stay up. Guest cookies on the default `*.netlify.app` and `*.fly.dev` hosts are cross-site. A parent domain such as `test.example.com` and `api.example.com` is more reliable on phones.

The Production API migrates SQLite on startup and trusts Fly's forwarded scheme and client IP. Fly health checks send `X-Forwarded-Proto: https` so `/health` is not redirected.
