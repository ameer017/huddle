# Huddle architecture

## 1. Repository inspection

Phase 0 began with an empty workspace. The repository now contains architecture documentation, contribution files, local infrastructure, a layered ASP.NET Core API skeleton, and the Phase 1 web shell.

Findings at the start of Phase 0:

- No application code, packages, configuration, or documentation existed before Phase 0.
- The directory was not a git repository.
- There is no existing production code to preserve or migrate.
- There are no established application conventions beyond the documents in this repository.

The project is now a git repository with `main` tracking `origin/main` at `https://github.com/ameer017/huddle`.

Local toolchain observed on 20 December 2026:

| Tool | Observed state |
| --- | --- |
| Node.js | v22.23.4 |
| npm | 12.2.3 |
| pnpm | 10.11.0 |
| Docker | 29.8.2 |
| Docker Compose | v5.5.0 |
| .NET SDK on default `dotnet` | 8.0.424 via `~/.dotnet` |
| Default .NET runtime | 8.0.30 |
| Other SDKs installed | 8.0.425, 9.0.305, 9.0.320, and 10.0.200 under `/usr/local/share/dotnet` |
| Local PostgreSQL | Homebrew PostgreSQL 14 client present |
| Local Redis | Not installed; Docker will provide it |

The project will use the default machine SDK: **.NET 8 SDK 8.0.424**. Phase 1 must pin that SDK with `global.json`. ASP.NET Core, EF Core, and SignalR packages should stay on the 8.0 line that matches this SDK.

This is a documented alternative to the original .NET 10 LTS requirement. .NET 8 left Microsoft support on 10 November 2026. The installed SDK is also behind the final Microsoft .NET 8 release, 8.0.34 / SDK 8.0.428.

Because the repository contains no existing work, Phase 0 documentation can proceed without a migration plan. Implementation still waits for approval of this architecture.

## 2. Architectural stance

Huddle starts as a **modular monolith**.

One deployable backend owns identity, rooms, chat, presence, matchmaking, activities, and moderation. One Next.js application owns the browser experience. SQLite stores durable state. Redis stores ephemeral coordination state.

This is enough for a real-time social MVP and keeps transactional boundaries understandable. Microservices, Kubernetes, and event-streaming infrastructure are out of scope until a genuine operational need appears.

The backend is designed so a later deployment can run more than one API instance:

- No matchmaking, presence, or room occupancy in process memory as the source of truth
- SignalR scale-out through a Redis backplane
- Distributed locks and atomic Redis operations for queues
- Sticky sessions at the reverse proxy for SignalR

## 3. Proposed repository structure

```text
huddle/
  README.md
  CONTRIBUTING.md
  CODE_OF_CONDUCT.md
  SECURITY.md
  CHANGELOG.md
  global.json
  docker-compose.yml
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
  docs/
    PRODUCT_OVERVIEW.md
    ARCHITECTURE.md
    IMPLEMENTATION_PLAN.md
    SECURITY.md
    DEVELOPMENT.md
    adr/
  apps/
    web/                          # Next.js App Router
      app/
      components/
      features/
      lib/
      styles/
      tests/
    api/                          # ASP.NET Core host
      api.sln
      API/                        # HTTP, SignalR hubs, composition root
      Application/                # Use cases, services, validators, interfaces
      Domain/                     # Entities and domain rules
      Persistence/                # EF Core, Redis, configuration, health checks
  deploy/                         # Phase 7: containers, proxy, runbooks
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

A four-project layered backend is the current split: `API`, `Application`, `Domain`, and `Persistence`. Extra projects will be added only if a boundary becomes hard to enforce.

## 4. Runtime architecture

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
  |-- background workers: queue matching, expiry, retention
  |
  +--> SQLite       durable rooms, membership, messages, reports, sessions
  +--> Redis        presence, queues, locks, typing, SignalR backplane
```

### Frontend responsibilities

- Render the hangout experience.
- Hold only presentation state and the minimum client cache needed for live UI.
- Never decide authorization, scoring, hidden roles, or match formation.
- Reconnect SignalR and restore room or activity state from the server.

### Frontend state management

Each kind of state has one home, so nobody has to guess where something lives:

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
- Live updates from SignalR (chat, presence, game events) will write into the same cache with `queryClient.setQueryData`, so a screen reads one source whether the data came from REST or the hub.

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
| Matchmaking worker ticks, expiry, retention | In-process hosted services | Same deployable, Redis-coordinated |

The browser talks to the API origin. In local development, Next.js runs on one origin and the API on another, with credentialed CORS limited to the web origin. In production, both sit behind one site origin where practical so cookies remain first-party.

## 5. Module boundaries

### Identity and guests

Owns guest session creation, nickname and avatar, session cookies, expiry, recovery, and the future link from a guest session to a registered user.

Public participant identity is a separate public identifier plus nickname and avatar. Internal session IDs, token hashes, and credential material never leave the server.

### Users

Placeholder for later persistent accounts. The schema allows a guest session to be linked to a user without rewriting room history that is still eligible for retention.

### Rooms

Owns room lifecycle, membership, capacity, invitations, host controls, and room status. Rooms are the social container. Activities attach to a room; they do not replace it.

### Presence

Owns connection tracking and online counts. Presence is derived from live connections with Redis TTLs. SQLite may store last-seen timestamps, but "who is online now" is a Redis question. Discover lists onboarded guests who have heartbeated recently. Room presence stays scoped to the current room.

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

Owns reports, blocks, mutes, host actions, and audit events. Authorization for these actions is server-side.

### Communities and connections

Schema and module seams exist so later work does not require a rewrite. MVP UI for these areas is limited to honest placeholders and account-required prompts.

## 6. Identity architecture

### Guest session

1. The browser requests a guest session.
2. The server creates a `guest_sessions` row and a cryptographically random session token.
3. The raw token is stored only in a `Secure`, `HttpOnly` cookie. HTTPS responses use `SameSite=None`; HTTP responses use `SameSite=Lax`. It is never written to `localStorage`.
4. The database stores a hash of the token, not the token itself.
5. Subsequent REST and SignalR calls authenticate from that cookie.
6. The server resolves the cookie to an internal guest session on every request.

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

Proposed defaults, to be confirmed before Phase 2:

- Idle expiry: 7 days
- Absolute expiry: 30 days
- Sliding renewal on authenticated activity, capped by the absolute expiry

Recovery works only in the same browser while the cookie and server session remain valid. Clearing cookies, using another device, or letting the session expire creates a new guest identity. The product will say this plainly.

If a session expires while a user is in a room, the server treats them as disconnected, then as departed after a short reconnect grace period.

### Future account linking

`guest_sessions.linked_user_id` remains nullable. When accounts arrive, a verified registration can attach the current guest session to a user. Eligible retained data, such as reports the guest filed or a still-valid room membership, can follow that link. Expired anonymous chat is not resurrected.

## 7. Rooms and realtime

### Room identifiers

Rooms have an internal UUID primary key and a separate public identifier used in URLs. Private invite links use a high-entropy token in the web URL `/join/[token]`. The API accepts that token in the JSON body of `POST /api/invitations/join`, never in the request path. Knowing a private room's public identifier is not enough to join.

### Membership

Join, leave, kick, and capacity checks run in a database transaction. Capacity is enforced with a locked room row or an equivalent concurrency token so two simultaneous joins cannot exceed the limit.

Phase 3 defaults: onboarded guests may create public or private rooms; capacity is 2–16 (12 public, 8 private by default); titles are 1–60 characters; rooms expire 24 hours after creation. Private rooms are hidden from discovery. A non-member who knows a private room public ID receives 404. Private join requires `POST /api/invitations/join` with the token in the body. The raw invitation token is returned when the room is created and when the host reissues an invite. Reissuing revokes the previous token. Members can list rooms they already belong to without the invite link.

A participant record tracks role (`host`, `member`), join time, leave time, and mute/block effects.

### SignalR hubs

Hubs:

- `LobbyHub` at `/hubs/lobby` — matchmaking wait state, `MatchFound`, and `TicketChanged`
- `LobbyHub` homepage presence and room-list updates (later)
- `RoomHub` at `/hubs/room` — membership, chat, typing, notifications
- `ActivityHub` at `/hubs/activity` — game actions and filtered game state

`RoomHub` authenticates the `huddle-guest` cookie, checks CSRF on hub POSTs, and validates the browser origin. Clients call `JoinRoom`, `GetSnapshot`, `LeaveRoom`, `SendMessage`, `StartTyping`, and `StopTyping` with a room public ID. They may not send a guest ID, role, or membership claim.

Every hub method:

1. Authenticates the guest session.
2. Loads membership from the server.
3. Validates input.
4. Applies rate limits.
5. Executes domain logic.
6. Broadcasts only the payload each recipient is allowed to see.

Clients may send a room public ID. They may not send a user ID, role, score, or membership claim that the server then trusts.

### Reconnection

SignalR automatic reconnect is enabled. After reconnect, the client calls `GetSnapshot` for room membership, recent messages, presence, typing, and room state. The server re-associates the connection with the guest session and room. Missed events are recovered from the snapshot, not from client memory. A guest who left the room cannot restore membership from the client.

### Message retention

Anonymous room chat is retained only as long as the product needs history:

| Room type | Proposed retention |
| --- | --- |
| Public | 24 hours after room inactivity, or 7 days maximum |
| Private | Until room expiry, then 24 hours |
| Matched | Until activity completion plus 24 hours |

Retention jobs delete expired messages. Exact windows can be tuned before Phase 3, but indefinite retention of anonymous conversations is not the default.

## 8. Matchmaking architecture

Redis is the live queue. SQLite records queue tickets and match results for recovery, audit, and debugging.

### Quick Match

1. Authenticated guest selects an activity.
2. Server rejects a second active ticket for the same guest.
3. Ticket enters a Redis structure keyed by activity, for example `mm:quick:{activityId}`.
4. A matcher forms a group when enough compatible waiting guests exist, or when a configured wait threshold allows a smaller valid group.
5. Matcher acquires a lock, creates a matched room in SQLite, marks tickets matched, and notifies participants over SignalR.
6. Guests enter the room. Decline or timeout returns eligible guests to a clean state and cleans the room if it never became viable.

### Custom Match

Custom Match uses the same pipeline with a stricter compatibility key:

- activity, required
- preferred group size
- language, when the guest sets one

Interests can be stored as optional preference tags. The first matcher will not claim personality or interest compatibility unless a later, tested overlap rule is actually applied. Until then, interests are unused for matching and the UI will not imply otherwise.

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

- Starting a search (Quick Match card or Custom match sheet) writes the returned ticket into that entry, then opens `/match`.
- While queued, `/match` holds a `/hubs/lobby` connection. `MatchFound` and `TicketChanged` write straight into the same entry, and `GET /api/matchmaking/tickets/current` is polled every 5 seconds as a fallback.
- The API answers "no search" both when the 2 minutes ran out and when a dropped connection lost the place, so a search that vanishes while queued is kept and marked expired or cancelled by the clock (`settleTicket`). The screen then says "Nobody turned up" or "Your search stopped".
- A match shows "You're in!" for a moment, then opens the matched room. "Not this time" declines it.
- Leaving `/match` closes the lobby connection, so the API lets the place go after its 15-second grace.
- The screen never shows who else is waiting: the API doesn't say, so the seats stay empty. Interests are not sent.

## 9. Activity architecture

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

The server sends each connection a filtered view. A modified client cannot request another player's private state.

Timers are server-side. Client clocks are display-only.

## 10. Data stores

### SQLite

System of record for:

- guest sessions
- rooms, membership, invitations
- retained messages
- match tickets and match results that must survive Redis loss
- activity sessions and responses
- reports, blocks, mutes, audit events
- later users, communities, and connections

Use EF Core migrations. Prefer relational columns. Store activity payloads that genuinely vary by game as JSON text when they are not queried relationally.

Concurrency:

- SQLite serializes writers. Use transactions, a busy timeout, and WAL mode.
- room capacity and membership: transactions plus concurrency tokens
- guest session updates: last-write with explicit expiry checks
- activity rounds: single-writer per activity session, enforced in application logic and a session version column

### Redis

Used for:

- presence sets and TTLs
- typing indicators
- matchmaking queues and locks
- rate-limit counters
- SignalR backplane
- short-lived reconnect grace markers

Redis is not the system of record for rooms, membership, or moderation.

If Redis is unavailable, live presence and matchmaking degrade, and rate limits are counted per API instance. Durable room membership and chat history remain in SQLite. The API health check reports Redis separately from SQLite.

## 11. Initial database design

Identifiers are UUIDs unless noted. Timestamps are stored as UTC ISO-8601 text. Soft deletion is used only where recovery or audit requires it; otherwise rows expire or are hard-deleted by retention jobs.

### Identity

**guest_sessions**

| Column | Notes |
| --- | --- |
| id | PK, internal |
| public_id | Unique, exposed to other participants |
| token_hash | Unique, never exposed |
| nickname | Required after onboarding |
| avatar_id | Required after onboarding |
| status | `active`, `expired`, `revoked` |
| linked_user_id | Nullable FK to `users.id` |
| created_at, last_seen_at, idle_expires_at, absolute_expires_at | Expiry model |
| revoked_at | Nullable |

Indexes: `public_id`, `token_hash`, `idle_expires_at`, `linked_user_id`.

**users** (later, created empty or omitted until accounts)

| Column | Notes |
| --- | --- |
| id | PK |
| created_at, status | Minimal until registration exists |

**user_profiles** (later)

Persistent display profile for registered users.

### Rooms and chat

**rooms**

| Column | Notes |
| --- | --- |
| id | PK |
| public_id | Unique URL identifier |
| type | `public`, `private`, `matched` |
| activity_id | Nullable FK |
| host_guest_session_id | Nullable FK |
| title | Display name |
| capacity | Enforced maximum |
| status | `active`, `closed`, `expired` |
| visibility | Derived from type, stored for query clarity |
| created_at, expires_at, closed_at | Lifecycle |
| version | Concurrency token |

Indexes: `(type, status, created_at)`, `activity_id`, `expires_at`.

**room_participants**

| Column | Notes |
| --- | --- |
| id | PK |
| room_id | FK |
| guest_session_id | FK |
| role | `host`, `member` |
| joined_at, left_at | Membership window |
| is_muted | Host or system mute |

Unique constraint: one active membership per guest per room, implemented as a partial unique index on `(room_id, guest_session_id)` where `left_at is null`.

**room_invitations**

| Column | Notes |
| --- | --- |
| id | PK |
| room_id | FK |
| token_hash | Unique |
| created_by_guest_session_id | FK |
| max_uses, use_count | Optional limits |
| expires_at, revoked_at | Lifecycle |

**messages**

| Column | Notes |
| --- | --- |
| id | PK |
| room_id | FK |
| sender_guest_session_id | FK |
| body | Length-limited, sanitised text |
| created_at | Server timestamp |
| deleted_at | Moderation deletion |

Indexes: `(room_id, created_at desc)`.

### Matchmaking

**activities**

Seeded catalogue: Trivia Battle, Would You Rather, Find the Impostor. Includes slug, name, min/max players, and enabled flag.

**matchmaking_tickets**

| Column | Notes |
| --- | --- |
| id | PK |
| guest_session_id | FK |
| mode | `quick`, `custom` |
| activity_id | FK |
| preferred_group_size | Nullable |
| language | Nullable |
| status | `queued`, `matched`, `cancelled`, `expired`, `declined` |
| room_id | Nullable FK after match |
| created_at, expires_at, matched_at | Lifecycle |

Partial unique index: one open ticket per guest (`queued` or `matched`).

**matchmaking_preferences**

Optional interest tags for a ticket. Stored relationally as `(ticket_id, interest_key)`. Unused by the first matcher unless a real overlap rule is implemented.

### Activities

**activity_sessions**

| Column | Notes |
| --- | --- |
| id | PK |
| room_id | FK |
| activity_id | FK |
| status | Shared lifecycle |
| current_round | Integer |
| version | Concurrency token |
| started_at, completed_at | Lifecycle |
| public_state | JSON snapshot of non-secret state if useful |

**activity_participants**

Per-session player state: score, role assignment stored server-side, connection status.

**activity_rounds**

Round number, phase, started_at, ends_at, reveal_at.

**activity_responses**

One row per participant action: answer, vote, or clue. Unique constraint per participant per round per response type.

Secret words, correct answers, and impostor assignment live in server-side columns or restricted payload fields. They are not copied into public snapshots before reveal.

### Safety

**moderation_reports**

Reporter, target, room, reason, details, status, created_at.

**user_blocks**

Blocker guest session, blocked guest session, created_at. Unique pair. For guests this is session-scoped and explained as such.

**user_mutes**

Room, muted guest session, muting guest session, created_at. Unique per room, muting guest, and muted guest. A mute applies to one room only.

**moderation_audit_events**

Actor, action, target, room, metadata without message bodies or secrets, created_at.

### Future tables, not required for MVP runtime

Create these only when the corresponding feature starts, or create empty migrations if we want the relationships reserved:

- `communities`, `community_members`
- `follows`, `friend_requests`, `friendships`

They are listed here so identity and guest-session design does not paint us into a corner. They will not be built in Phases 1–5.

### Deletion and retention

- Expired guest sessions are revoked, then deleted after a short grace period unless a report or audit event still references them.
- Messages follow the retention windows above.
- Reports and audit events are retained longer than chat, with access limited to moderation workflows.
- Blocks expire with guest sessions unless accounts later make them durable. Mutes expire with their room or either guest session.

## 12. API sketch

REST examples:

- `POST /api/guest/session`
- `PATCH /api/guest/profile`
- `GET /api/lobby`
- `GET /api/rooms`
- `GET /api/rooms/mine`
- `POST /api/rooms`
- `GET /api/rooms/{publicId}`
- `GET /api/rooms/{publicId}/participants`
- `POST /api/rooms/{publicId}/join`
- `POST /api/rooms/{publicId}/leave`
- `POST /api/rooms/{publicId}/close`
- `POST /api/rooms/{publicId}/invitations`
- `POST /api/invitations/join`
- `POST /api/matchmaking/quick`
- `POST /api/matchmaking/custom`
- `GET /api/matchmaking/tickets/current`
- `DELETE /api/matchmaking/tickets/current`
- `POST /api/matchmaking/tickets/current/decline`
- `GET /api/rooms/{publicId}/activity`
- `POST /api/rooms/{publicId}/activity/start`
- `POST /api/rooms/{publicId}/activity/actions`
- `GET /api/trivia/categories`
- `POST /api/reports`
- `POST /api/rooms/{publicId}/participants/{guestPublicId}/block`
- `DELETE /api/rooms/{publicId}/participants/{guestPublicId}/block`
- `POST /api/rooms/{publicId}/participants/{guestPublicId}/mute`
- `DELETE /api/rooms/{publicId}/participants/{guestPublicId}/mute`

SignalR examples:

- `JoinRoom` / `LeaveRoom` / `GetSnapshot`
- `SendMessage`
- `StartTyping` / `StopTyping`
- `JoinActivity` / `GetSnapshot` / `Start` / `Submit` on `/hubs/activity`
- submit activity action
- server events: `PresenceChanged`, `MessageReceived`, `TypingChanged`, `RoomClosed`, `MatchFound`, `TicketChanged`, `ActivityState`, moderation notice

Exact contracts will be written at the start of each implementation phase.

## 13. Frontend architecture

Next.js App Router with strict TypeScript.

Proposed routes:

- `/` landing and guest entry
- `/onboarding` nickname and avatar
- `/lobby` discovery homepage
- `/activities` activity directory
- `/match/quick`
- `/match/custom`
- `/match/waiting`
- `/rooms` public room discovery
- `/rooms/new` private room creation
- `/rooms/[publicId]` room and activity shell
- `/join/[token]` private invitation
- `/settings` guest profile and privacy
- `/communities` placeholder
- `/safety/report`

UI requirements for every screen: loading, empty, error, and populated states. Mobile layout first. Design tokens for colour, type, spacing, and elevation live in one place.

The visual direction is warm, social, and current. It should feel like a hangout, not an admin dashboard.

## 14. Cross-cutting backend services

- Structured logging with correlation IDs. No session tokens, cookies, or message bodies in logs.
- Health checks for API, SQLite, and Redis.
- FluentValidation for request contracts.
- ASP.NET Core rate limiting with counters in Redis, shared by every API instance.
- Problem Details error responses.
- Background workers for matchmaking, expiry, and retention.
- Clock abstraction for timers and tests.

## 15. Environments

| Environment | Purpose |
| --- | --- |
| Local | SQLite file for durable state; Docker Compose for Redis; web and API on the host or in Compose |
| CI | Build, unit tests, integration tests against a temporary SQLite file and disposable Redis |
| Production | TLS reverse proxy, secrets from the environment, SQLite migrated on API startup |

Secrets never enter source control. `.env.example` documents names only.

## 16. Recommended versions at Phase 0

Use stable releases, then pin exact versions in Phase 1:

| Component | Phase 0 recommendation |
| --- | --- |
| .NET | 8, SDK 8.0.424 and runtime 8.0.30 as installed on this machine |
| ASP.NET Core / EF Core / SignalR | 8.0.x matching the chosen .NET 8 runtime |
| Next.js | 16.5.x stable, currently 16.5.3 |
| React | 19.3.x stable, currently 19.3.1 |
| Tailwind CSS | 4.3.x stable, currently 4.3.5 |
| SQLite | EF Core SQLite provider on the .NET 8 line |
| Redis | 8.12.x, currently 8.12.2 with recent security fixes |
| Node.js | 22 LTS |

SQLite is the durable store. Redis remains the ephemeral store.

## 17. Architectural risks

1. **Guest session theft.** Cookie XSS or leakage would impersonate a guest. Mitigation: HttpOnly cookies, strict CSP, no tokens in web storage, hashed tokens at rest.
2. **Private room leakage.** Guessable IDs or invitation tokens would expose private rooms. Mitigation: high-entropy tokens, hashed storage, membership checks on every operation.
3. **Hidden game state leaks.** A single over-broad SignalR payload can ruin Impostor or Trivia. Mitigation: per-recipient filtering and tests that assert secrets are absent.
4. **Matchmaking races.** Two API instances can double-match or overfill a room. Mitigation: Redis locks, unique queued-ticket constraints, transactional room creation.
5. **Fake or stale presence.** A social lobby dies if counts are wrong. Mitigation: connection heartbeats, TTLs, no hardcoded counts.
6. **Anonymous abuse.** No account means cheap identity reset. Mitigation: rate limits, room-level moderation, reports, blocks, and friction on session creation.
7. **Chat retention vs safety.** Deleting messages quickly protects privacy and can also remove evidence. Mitigation: reports snapshot the minimum necessary context at submission time.
8. **SignalR scale-out.** Without a backplane and sticky sessions, multi-instance chat breaks. Mitigation: Redis backplane from the first multi-instance-capable build.
9. **Unsupported .NET 8 runtime.** The project will use the installed .NET 8 SDK 8.0.424. .NET 8 is out of Microsoft support, and this SDK is behind the final 8.0.34 patch. Future security fixes will not arrive from Microsoft unless the project later moves to a supported release.
10. **Scope creep into communities and accounts.** Those features can consume the MVP. Mitigation: schema seams only until rooms, matchmaking, and activities work.

## 18. Decisions requested before Phase 1

These defaults are proposed so work can start. Confirm or change them:

1. Guest idle expiry of 7 days and absolute expiry of 30 days.
2. SQLite for durable state, with Redis for ephemeral coordination.
3. Cookie sessions and a same-site production origin, with credentialed CORS only for local development.
4. Custom Match evaluates activity, group size, and language only.
5. No direct messages in the initial release.
6. Communities and persistent accounts remain placeholders until the hangout loop works.
7. Backend target is the installed .NET 8 SDK 8.0.424.
