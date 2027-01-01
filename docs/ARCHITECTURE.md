# Huddle architecture

Huddle is a modular monolith: one ASP.NET Core API and one Next.js web app. SQLite stores durable state. Redis stores ephemeral coordination state. This document describes the system as it is built, not the Phase 0 proposal.

## 1. Architectural stance

One deployable backend owns identity, rooms, chat, presence, matchmaking, activities, and moderation. One Next.js application owns the browser experience.

This is enough for a real-time social MVP and keeps transactional boundaries understandable. Microservices, Kubernetes, and event-streaming infrastructure stay out of scope until a genuine operational need appears.

The backend can run more than one API instance:

- Matchmaking, presence, and room occupancy do not live in process memory as the source of truth
- SignalR scale-out uses a Redis backplane
- Queues use Redis locks and atomic operations
- A reverse proxy must keep SignalR sticky sessions when more than one API instance is deployed

The current backend target is .NET 8 SDK 8.0.424, pinned in `global.json`. That runtime is out of Microsoft support. Issue #62 tracks the move to .NET 10 LTS.

## 2. Repository structure

```text
huddle/
  README.md
  CONTRIBUTING.md
  CODE_OF_CONDUCT.md
  SECURITY.md
  CHANGELOG.md
  global.json
  docker-compose.yml
  Dockerfile
  fly.toml
  netlify.toml
  .env.example
  .gitignore
  package.json
  commitlint.config.cjs
  .husky/
    commit-msg
  config/
    logging.json
  .github/
    PULL_REQUEST_TEMPLATE.md
    ISSUE_TEMPLATE/
    workflows/
      ci.yml
      fly.yml
  docs/
    PRODUCT_OVERVIEW.md
    ARCHITECTURE.md
    IMPLEMENTATION_PLAN.md
    SECURITY.md
    DEVELOPMENT.md
    DESIGN.md
    PERFORMANCE.md
  apps/
    web/                          # Next.js App Router
      src/
        app/
        components/
        features/
        internationalization/
        lib/
      tests/
    api/                          # ASP.NET Core host
      api.sln
      API/                        # HTTP, SignalR hubs, composition root
      Application/                # Use cases, services, validators, interfaces
      Domain/                     # Entities and domain rules
      Persistence/                # EF Core, Redis, configuration, health checks
      Domain.Tests/
      Application.Tests/
      Persistence.Tests/
      API.Tests/
```

Rules for this structure:

- `API` contains controllers, hubs, middleware, and dependency injection. It does not contain game rules or matchmaking decisions.
- `Application` owns use cases, application services, validators, and interfaces.
- `Domain` owns entities and domain rules.
- `Persistence` owns EF Core mappings, Redis access, configuration, and health checks.
- Feature areas such as guests, rooms, chat, matchmaking, and activities are folders inside those layers.
- Features communicate through explicit application interfaces, not by reaching into another feature's tables from a controller.
- The frontend is feature-oriented: rooms, matchmaking, activities, guest identity, and safety each have their own UI and client state.
- Shared frontend primitives live in a small design-system layer. Feature screens compose those primitives.

The backend split is `API`, `Application`, `Domain`, and `Persistence`. Extra projects are added only if a boundary becomes hard to enforce.

## 3. Runtime architecture

```text
Browser (Next.js)
  |  HTTPS, cookie session
  |  REST for commands and queries
  |  SignalR for live events
  v
Reverse proxy / TLS termination
  |  sticky sessions for SignalR
  v
ASP.NET Core modular monolith
  |-- Identity / guest session middleware
  |-- REST API
  |-- SignalR hubs
  |-- background workers: queue matching, activity timers, room presence
  |
  +--> SQLite       durable rooms, membership, messages, reports, sessions
  +--> Redis        presence, queues, locks, typing, rate limits, SignalR backplane
```

Local development runs Next.js and the API on separate origins, with credentialed CORS limited to the web origin. The test deploy puts the web app on Netlify and the API on Fly.io. Production should prefer one site origin so cookies remain first-party.

### Frontend responsibilities

- Render the hangout experience.
- Hold only presentation state and the minimum client cache needed for live UI.
- Never decide authorization, scoring, hidden roles, or match formation.
- Reconnect SignalR and restore room or activity state from the server.

### Frontend state management

Each kind of state has one home:

| State | Where it lives | Example |
| --- | --- | --- |
| Data from the API | TanStack Query (`@tanstack/react-query`) | API health, open public rooms (`rooms.queries.ts`) |
| A live room | TanStack Query cache, filled from the SignalR hub with `setQueryData` (`rooms.use-live-room.ts`) | Messages, who's here, who's typing; replaced by a fresh snapshot after every reconnect |
| A private room's invite | Memory only, for the tab that made the room (`rooms.invites.ts`) | The invite link on the ticket; never in web storage or a cookie |
| An invite opened before onboarding | The address (`?invite=` on `/` and `/welcome`) | Opened as soon as the guest is ready; survives a refresh, never in web storage |
| The guest | TanStack Query (`guest.queries.ts`), from the API's `HttpOnly` cookie | Nickname and avatar in the lobby, header and Profile; the anti-forgery token stays in memory |
| Settings saved on the device | `localStorage` or a cookie, read with a small hook | Theme (`theme.use.ts`), language (`huddle-locale` cookie) |
| What one screen is doing | `useState` / `useReducer` in that component | The activity picked in Quick Match, an open sheet |
| Shared between nearby components | React context with a memoised value | The developer status shared by the mobile and desktop chips |

TanStack Query conventions:

- One client for the whole app, created in `lib/lib.query-client.ts` and provided in the root layout. The server makes a fresh one per request; the browser keeps one per visit.
- Defaults: data stays fresh for 30 seconds, is fetched again when the tab regains focus, and is retried once. A feature overrides these only when it has a reason (health is always fetched again and never retried).
- Each feature keeps its queries in `<feature>.queries.ts`: a key factory (`healthKeys`) and `queryOptions(...)` builders. Components use them through a small hook (`useApiHealth`), never by building keys inline.
- Fetch functions take the `signal` TanStack Query passes in, so leaving a page or starting a newer request cancels the old one.
- Hooks return stable values: callbacks passed down are wrapped in `useCallback`, and derived objects in `useMemo`, so memoised components don't re-render for nothing.
- Tests render with `renderWithProviders()` or `renderHookWithProviders()` from `tests/support/render.providers.tsx`, which give each test its own empty cache and the language provider.
- Live updates from SignalR write into the same cache with `queryClient.setQueryData`, so a screen reads one source whether the data came from REST or the hub.

### Backend responsibilities

- Create and validate guest sessions.
- Authorize every REST and SignalR operation.
- Persist durable state.
- Coordinate ephemeral state in Redis.
- Run matchmaking and activity state machines.
- Enforce capacity, rate limits, and moderation rules.

### Communication split

| Concern | Transport | Why |
| --- | --- | --- |
| Session bootstrap, profile, room CRUD, reports | HTTPS REST | Request/response, cacheable reads, simpler authz |
| Chat, presence, typing, match found, game events | SignalR | Low-latency fan-out |
| Matchmaking worker ticks, activity timers, room presence | In-process hosted services | Same deployable, Redis-coordinated |

## 4. Module boundaries

### Identity and guests

Owns guest session creation, nickname and avatar, session cookies, expiry, and recovery. Public participant identity is a public identifier plus nickname and avatar. Internal session IDs, token hashes, and credential material never leave the server.

### Users

Placeholder for later persistent accounts. `guest_sessions.linked_user_id` stays unused until accounts exist. The `users` table is not created yet.

### Rooms

Owns room lifecycle, membership, capacity, invitations, host controls, and room status. Rooms are the social container. Activities attach to a room; they do not replace it.

### Presence

Owns connection tracking and online counts. Discover lists onboarded guests who have heartbeated recently. Room presence stays scoped to the current room. "Who is online now" is a Redis question.

### Chat

Owns room messages, timestamps, history windows, typing indicators, and message validation. Chat is room-scoped. Direct messages are not part of the initial release.

### Matchmaking

Owns queues, preferences, match formation, decline/abandon handling, and matched-room creation. Queue state lives in Redis. Match outcomes that must survive process restarts are written to SQLite.

### Activities

Owns the shared activity session lifecycle and the three game modules. Each game is an independent state machine with a common interface:

- start session
- accept player action
- advance phase
- produce public state
- produce private state per participant
- complete and clean up

Hidden information is filtered on the server before any payload is sent.

Would You Rather prompts are fetched server-side from `https://dumbapis.com/would-you-rather` at start and stored on the session. The local catalog is the fallback when that API cannot supply a full deck.

Trivia Battle categories and questions are fetched server-side from Open Trivia DB. `GET /api/trivia/categories` returns the live category list. Start may include a category id. Questions are stored on the session with the correct option hidden until reveal. The local trivia catalog is the fallback when Open Trivia DB cannot supply a full deck.

### Moderation

Owns reports, blocks, mutes, host kicks, host mutes, room bans, and audit events. Authorization for these actions is server-side. Bans, blocks, mutes, and host mutes are bound to the current guest session. Filing a report stores the last nearby room messages on the report so later review still has context after ordinary chat expires.

### Communities and connections

Communities remain a lobby teaser. There is no communities route or table. Later work can add those without rewriting guest identity.

## 5. Identity architecture

### Guest session

1. The browser requests a guest session.
2. The server creates a `GuestSessions` row and a cryptographically random session token.
3. The raw token is stored only in a `Secure`, `HttpOnly` cookie. HTTPS responses use `SameSite=None`; HTTP responses use `SameSite=Lax`. It is never written to `localStorage`.
4. The database stores a hash of the token, not the token itself.
5. Subsequent REST and SignalR calls authenticate from that cookie.
6. The server resolves the cookie to an internal guest session on every request.

CSRF uses a separate `Secure`, `HttpOnly` cookie. The web app reads the token from `GET /api/guest/csrf` and sends it as `X-CSRF-Token`.

### Public identity

Other participants see:

- public guest identifier
- nickname
- avatar
- presence in the current room

They do not see:

- internal guest session ID
- session token or hash
- IP address
- cookie metadata
- future account linkage

### Expiry and recovery

- Idle expiry: 7 days
- Absolute expiry: 30 days
- Sliding renewal on authenticated activity, capped by the absolute expiry

Recovery works only in the same browser while the cookie and server session remain valid. Clearing cookies, using another device, or letting the session expire creates a new guest identity.

If a session expires while a user is in a room, the server treats them as disconnected, then as departed after a short reconnect grace period.

### Future account linking

When accounts arrive, a verified registration can attach the current guest session to a user. Eligible retained data, such as reports the guest filed or a still-valid room membership, can follow that link. Expired anonymous chat is not resurrected.

## 6. Rooms and realtime

### Room identifiers

Rooms have an internal UUID primary key and a separate public identifier used in URLs. Private invite links use a high-entropy token in the web URL `/join/[token]`. The API accepts that token in the JSON body of `POST /api/invitations/join`, never in the request path. Knowing a private room's public identifier is not enough to join.

### Membership

Join, leave, kick, and capacity checks run in a database transaction. Capacity uses a concurrency token so two simultaneous joins cannot exceed the limit.

Onboarded guests may create public or private rooms. Capacity is 2–16 (12 public, 8 private by default). Titles are 1–60 characters. Rooms expire 24 hours after creation. Private rooms are hidden from discovery. A non-member who knows a private room public ID receives 404. The raw invitation token is returned when the room is created and when the host reissues an invite. Reissuing revokes the previous token. Members can list rooms they already belong to without the invite link.

A participant record tracks role (`host`, `member`), join time, leave time, and mute state. A kick writes a room ban so the same guest session cannot rejoin. A host mute is stored separately and reapplied if that guest leaves and rejoins.

### SignalR hubs

Hubs:

- `LobbyHub` at `/hubs/lobby` — matchmaking wait state, `MatchFound`, and `TicketChanged`
- `RoomHub` at `/hubs/room` — membership, chat, typing, notifications
- `ActivityHub` at `/hubs/activity` — game actions and filtered game state

Discover presence uses REST heartbeats, not the lobby hub.

`RoomHub` authenticates the `huddle-guest` cookie, checks CSRF on hub POSTs, and validates the browser origin. Clients call `JoinRoom`, `GetSnapshot`, `LeaveRoom`, `SendMessage`, `StartTyping`, and `StopTyping` with a room public ID. They may not send a guest ID, role, or membership claim.

Every hub method:

1. Authenticates the guest session.
2. Loads membership from the server.
3. Validates input.
4. Applies rate limits.
5. Executes domain logic.
6. Broadcasts only the payload each recipient is allowed to see.

### Reconnection

After reconnect, the client calls `GetSnapshot` for room membership, recent messages, presence, typing, room state, and whether this guest is host-muted. The server re-associates the connection with the guest session and room. Missed events are recovered from the snapshot, not from client memory. A guest who left the room cannot restore membership from the client.

### Message retention

Anonymous room chat is retained only as long as the product needs history:

| Room type | Retention |
| --- | --- |
| Public | 24 hours after room inactivity, or 7 days maximum |
| Private and matched | Until room expiry, then 24 hours |

History reads hide messages outside those windows. There is no separate retention worker yet.

## 7. Matchmaking architecture

Redis is the live queue. SQLite records queue tickets and match results for recovery, audit, and debugging.

### Quick Match

1. Authenticated guest selects an activity.
2. Server rejects a second active ticket for the same guest.
3. Ticket enters a Redis structure keyed by activity.
4. A matcher forms a group when enough compatible waiting guests exist, or when a configured wait threshold allows a smaller valid group.
5. Matcher acquires a lock, creates a matched room in SQLite, marks tickets matched, and notifies participants over SignalR.
6. Guests enter the room. Decline or timeout returns eligible guests to a clean state and cleans the room if it never became viable.

### Custom Match

Custom Match uses the same pipeline with a stricter compatibility key:

- activity, required
- preferred group size
- language, when the guest sets one

Interests can be stored as optional preference tags. The matcher does not use them, and the UI does not imply personality or interest compatibility.

### Failure handling

| Case | Behaviour |
| --- | --- |
| Duplicate enqueue | Return the existing active ticket |
| Leave queue | Remove ticket atomically and notify the client |
| Disconnect | Keep the ticket for a short grace period, then expire it. A REST-only queue uses the same grace unless the guest keeps reading the current ticket |
| Queue expiry | Ticket TTL plus a cleanup worker |
| Concurrent matchers | Redis lock or single-flight match per queue key |
| Decline / abandon | Mark ticket declined, do not start the activity short-handed unless the activity allows it |
| Room capacity | Matched room capacity equals the formed group size, with a hard maximum |

Matchmaking never depends on in-memory dictionaries in the API process.

### Web waiting screen

The web app's `features/matchmaking` keeps the guest's search in one TanStack Query entry (`matchKeys.current`).

- Starting a search writes the returned ticket into that entry, then opens `/match`.
- While queued, `/match` holds a `/hubs/lobby` connection. `MatchFound` and `TicketChanged` write into the same entry, and `GET /api/matchmaking/tickets/current` is polled as a fallback.
- The ticket includes the public guests waiting in the same queue. The waiting table seats those avatars and leaves unused seats empty.
- A match opens the matched room. Decline leaves the matched room.
- Leaving `/match` closes the lobby connection, so the API lets the place go after the disconnect grace.

## 8. Activity architecture

Activities share room membership, chat, presence, and SignalR transport. Each game owns its rules. Players ask each other questions through the existing room chat. After a Trivia or Would You Rather reveal, and during Find the Impostor discussion, the session enters a timed `discussion` phase so the next round waits while people talk.

Shared lifecycle:

1. `pending` — room exists, activity not started
2. `in_progress` — rounds advancing
3. `revealing` — answers, votes, or roles becoming public
4. `completed`
5. `abandoned` — too few players or host/system cancellation

### Hidden information

| Activity | Hidden until |
| --- | --- |
| Trivia Battle | Correct answer stays server-side until the round reveal |
| Would You Rather | Individual votes stay server-side until the group reveal |
| Find the Impostor | Secret word is withheld from the impostor; impostor identity is withheld until the reveal |

The server sends each connection a filtered view. A modified client cannot request another player's private state. After a game starts, only active activity participants receive snapshots.

Timers are server-side. Client clocks are display-only.

## 9. Data stores

### SQLite

System of record for:

- guest sessions
- rooms, membership, invitations
- retained messages
- match tickets and match results that must survive Redis loss
- activity sessions and responses
- reports, blocks, mutes, host mutes, room bans, audit events

Use EF Core migrations. Prefer relational columns. Store activity payloads that genuinely vary by game as JSON text when they are not queried relationally.

Concurrency:

- SQLite serializes writers. Use transactions, a busy timeout, and WAL mode.
- Room capacity and membership: transactions plus concurrency tokens
- Guest session updates: last-write with explicit expiry checks
- Activity rounds: single-writer per activity session, enforced in application logic and a session version column

### Redis

Used for:

- presence sets and TTLs
- typing indicators
- matchmaking queues and locks
- rate-limit counters
- SignalR backplane
- short-lived reconnect grace markers

Redis is not the system of record for rooms, membership, or moderation.

If Redis is unavailable, live presence and matchmaking degrade. Durable room membership and chat history remain in SQLite. The API health check reports Redis separately from SQLite.

## 10. Database design

Identifiers are UUIDs unless noted. Timestamps are stored as UTC. Soft deletion is used only where recovery or audit requires it; otherwise rows expire or are filtered by retention rules.

### Identity

**GuestSessions**

| Column | Notes |
| --- | --- |
| Id | PK, internal |
| PublicId | Unique, exposed to other participants |
| TokenHash | Unique, never exposed |
| Nickname | Required after onboarding |
| AvatarId | Required after onboarding |
| Status | `active`, `expired`, `revoked` |
| LinkedUserId | Nullable, unused until accounts exist |
| CreatedAt, LastSeenAt, IdleExpiresAt, AbsoluteExpiresAt | Expiry model |
| RevokedAt | Nullable |

### Rooms and chat

**Rooms**

| Column | Notes |
| --- | --- |
| Id | PK |
| PublicId | Unique URL identifier |
| Type | `public`, `private`, `matched` |
| ActivityId | Nullable FK |
| HostGuestSessionId | Nullable FK; matched rooms have no host |
| Title | Display name |
| Capacity | Enforced maximum |
| Status | `active`, `closed`, `expired` |
| Visibility | Derived from type, stored for query clarity |
| CreatedAt, ExpiresAt, ClosedAt | Lifecycle |
| Version | Concurrency token |

**RoomParticipants**

| Column | Notes |
| --- | --- |
| Id | PK |
| RoomId | FK |
| GuestSessionId | FK |
| Role | `host`, `member` |
| JoinedAt, LeftAt | Membership window |
| IsMuted | Host mute flag, reapplied from `RoomHostMutes` on join |

**RoomInvitations**

| Column | Notes |
| --- | --- |
| Id | PK |
| RoomId | FK |
| TokenHash | Unique |
| CreatedByGuestSessionId | FK |
| MaxUses, UseCount | Optional limits |
| ExpiresAt, RevokedAt | Lifecycle |

Invitation expiry currently matches the room lifetime.

**Messages**

| Column | Notes |
| --- | --- |
| Id | PK |
| RoomId | FK |
| SenderGuestSessionId | FK |
| Body | Length-limited, sanitised text |
| CreatedAt | Server timestamp |
| DeletedAt | Moderation deletion |

### Matchmaking

**Activities**

Seeded catalogue: Trivia Battle, Would You Rather, Find the Impostor. Includes slug, name, min/max players, and enabled flag.

**MatchmakingTickets**

| Column | Notes |
| --- | --- |
| Id | PK |
| GuestSessionId | FK |
| Mode | `quick`, `custom` |
| ActivityId | FK |
| PreferredGroupSize | Nullable |
| Language | Nullable |
| Status | `queued`, `matched`, `cancelled`, `expired`, `declined` |
| RoomId | Nullable FK after match |
| CreatedAt, ExpiresAt, MatchedAt | Lifecycle |

One open ticket per guest (`queued` or `matched`).

**MatchmakingPreferences**

Optional interest tags for a ticket. Stored relationally. Unused by the matcher.

### Activities

**ActivitySessions** — room, activity, status, current round, version, timestamps, public state.

**ActivityParticipants** — per-session player state, including score and server-side role assignment.

**ActivityRounds** — round number, phase, started_at, ends_at, reveal_at.

**ActivityResponses** — one row per participant action. Secret words, correct answers, and impostor assignment stay off public snapshots before reveal.

### Safety

**ModerationReports** — reporter, target, room, reason, details, status, created_at. Unique per reporter, target, and room.

**ModerationReportMessages** — nearby chat copied onto a report: sender public ID, nickname, body, sent_at, and sequence. These rows stay with the report after ordinary room history is pruned.

**UserBlocks** — blocker guest session, blocked guest session, created_at. Session-scoped and bidirectional in the room experience.

**UserMutes** — room-scoped personal mute.

**RoomHostMutes** — durable host mute for a guest in a room.

**RoomBans** — kick ban for a guest session in a room.

**ModerationAuditEvents** — actor, action, target, room, metadata without message bodies or secrets.

### Future tables

Create these only when the corresponding feature starts:

- `users`, `user_profiles`
- `communities`, `community_members`
- `follows`, `friend_requests`, `friendships`

### Deletion and retention

- Expired guest sessions are rejected on the next request.
- Message history follows the retention windows above.
- Reports and audit events are retained longer than chat, with access limited to moderation workflows.
- A report keeps up to 20 nearby messages. Public room and report endpoints do not return that snapshot.
- Blocks, mutes, host mutes, and bans last for the current guest session.

## 11. API

Guest:

- `GET /api/guest/csrf`
- `GET /api/guest/session`
- `POST /api/guest/create-session`
- `POST /api/guest/attest-age`
- `PATCH /api/guest/update-profile`
- `POST /api/guest/logout`

Presence and health:

- `GET /health`
- `GET /api/presence`
- `POST /api/presence/heartbeat`

Rooms and invitations:

- `GET /api/rooms`
- `GET /api/rooms/mine`
- `POST /api/rooms`
- `GET /api/rooms/{publicId}`
- `GET /api/rooms/{publicId}/participants`
- `POST /api/rooms/{publicId}/join`
- `POST /api/rooms/{publicId}/leave`
- `POST /api/rooms/{publicId}/close`
- `POST /api/rooms/{publicId}/kick`
- `POST /api/rooms/{publicId}/mute`
- `POST /api/rooms/{publicId}/invitations`
- `POST /api/invitations/join`

Matchmaking:

- `POST /api/matchmaking/quick`
- `POST /api/matchmaking/custom`
- `GET /api/matchmaking/tickets/current`
- `DELETE /api/matchmaking/tickets/current`
- `POST /api/matchmaking/tickets/current/decline`

Activities:

- `GET /api/rooms/{publicId}/activity`
- `POST /api/rooms/{publicId}/activity/start`
- `POST /api/rooms/{publicId}/activity/actions`
- `GET /api/trivia/categories`

Safety:

- `POST /api/reports`
- `POST /api/blocks`
- `POST /api/mutes`

SignalR:

- `/hubs/lobby`: `MatchFound`, `TicketChanged`
- `/hubs/room`: `JoinRoom`, `LeaveRoom`, `GetSnapshot`, `SendMessage`, `StartTyping`, `StopTyping`
- `/hubs/activity`: `JoinActivity`, `GetSnapshot`, `Start`, `Submit`
- Server events include `PresenceChanged`, `MessageReceived`, `TypingChanged`, `ActivityState`, and `ModerationNotice`

Request contracts are enforced in application code. The API returns Problem Details for errors.

## 12. Frontend architecture

Next.js App Router with strict TypeScript. Routes:

- `/` guest entry
- `/welcome` nickname and avatar
- `/session-ended` expired session
- `/lobby` discovery homepage
- `/activities` activity directory
- `/match` Quick Match and Custom Match waiting
- `/rooms` hangouts and public room discovery
- `/rooms/[publicId]` live room and activity shell
- `/join/[token]` private invitation
- `/settings` guest profile

There is no `/communities` page. Communities appear only as a lobby teaser.

Every screen needs loading, empty, error, and populated states. Mobile layout first. Design tokens live in `docs/DESIGN.md`.

The web app sends a Content Security Policy on each HTML response. A proxy nonce lets Next.js scripts and the theme boot script run. The policy allows the configured API origin and SignalR websockets. Production does not use `unsafe-eval`.

## 13. Cross-cutting backend services

- Structured logging. No session tokens, cookies, or message bodies in logs. Correlation IDs are not emitted yet.
- Health checks for API, SQLite, and Redis.
- Security headers: `X-Content-Type-Options`, `Referrer-Policy`, `X-Frame-Options`, Content Security Policy, and HSTS outside Development. The web policy uses a per-request nonce, allows the API origin and SignalR, and omits `unsafe-eval` in production.
- Redis-backed IP rate limiting for REST and SignalR.
- Problem Details error responses.
- Background workers for matchmaking, activity timers, and room presence heartbeats.
- Clock abstraction for timers and tests.

## 14. Environments

| Environment | Purpose |
| --- | --- |
| Local | SQLite file for durable state; Docker Compose for Redis; web and API on the host |
| CI | Commit lint, secret and dependency scanning, backend tests against a temporary SQLite file and disposable Redis, frontend lint, build, and test |
| Test deploy | Netlify for the web app, Fly.io for the API, hosted Redis, SQLite on a Fly volume |

Secrets never enter source control. `.env.example` documents names only.

## 15. Current versions

| Component | Current pin |
| --- | --- |
| .NET | 8, SDK 8.0.424 |
| ASP.NET Core / EF Core / SignalR | 8.0.34 |
| Next.js | 16.5.3 |
| React | 19.3.1 |
| Tailwind CSS | 4.3.5 |
| SQLite | EF Core SQLite provider on the .NET 8 line |
| Redis | 8.12.2 |
| Node.js | 22 LTS |

## 16. Remaining architectural risks

These are the risks that are still open. Session theft controls, private-room authorization, hidden-state filtering, matchmaking locks, honest presence, Redis rate limits, and the SignalR backplane are already in the product and covered by tests.

1. **Unsupported .NET 8 runtime.** The API, SDK pin, and container images still target .NET 8, which left Microsoft support on 10 November 2026. Issue #62 tracks the move to .NET 10 LTS.
2. **Anonymous abuse.** A new guest session is a new identity. Logout, a cleared cookie, or expiry drops room bans, blocks, and mutes that were bound to the previous session. The public MVP accepts that residual limit and keeps the current rate limits and moderation tools. Those controls reduce abuse; they do not make identity durable. Stronger bot or session-creation friction waits for observed abuse or a later review that finds the current limits too weak. Device fingerprinting is out of scope.
3. **Chat retention vs safety.** Chat history expires on the documented windows. A report now stores up to 20 nearby messages for later review. There is still no moderator review UI; snapshot access stays off the public guest APIs.
4. **Production SignalR topology.** The Redis backplane is in place. A multi-instance production deploy still needs a reverse proxy with sticky sessions, HTTPS, and a documented runbook. Issues #21 and #22 already cover that Phase 7 work.
5. **Scope creep into communities and accounts.** The public MVP keeps guest sessions as the only identity. Communities stay a lobby teaser with no route or table. `guest_sessions.linked_user_id` stays unused, and the `users` table is not created. Later work can add those seams without rewriting guest identity. Issue #66 records that constraint.

## 17. Settled decisions

1. Guest idle expiry of 7 days and absolute expiry of 30 days.
2. SQLite for durable state, with Redis for ephemeral coordination.
3. Cookie sessions. Local development uses credentialed CORS for the web origin. Production should prefer a first-party site origin.
4. Custom Match evaluates activity, group size, and language only.
5. No direct messages in the initial release.
6. Communities and persistent accounts remain placeholders until the hangout loop works. Guest sessions stay the MVP identity. Issue #66 records that constraint.
7. Backend target remains .NET 8 until #62 moves it to .NET 10 LTS.
8. The public MVP accepts the residual anonymous-abuse limit in section 16: a new guest session is a new identity, the current rate limits and moderation tools stay in place, and device fingerprinting stays out of scope.
