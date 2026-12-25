# Huddle implementation plan

Work proceeds in phases. Each phase leaves the project runnable. A phase is complete only when backend behaviour, authorization, tests, and documentation match the definition of done.

Phase 0 is documentation and design. Application code starts in Phase 1 after approval.

## Phase 0 — Repository inspection and architecture

Status: complete, awaiting approval.

Delivered:

- Repository inspection
- Product overview
- Architecture and data model
- Security posture
- This implementation plan
- Contribution guidelines, code of conduct, and repository templates

No application scaffolding has been generated.

## Phase 1 — Foundation

Status: in progress. Infrastructure, a layered API skeleton, and the web app shell are in place. `GET /health` reports API, SQLite, and Redis status.

Goal: a runnable skeleton with no fake product behaviour.

Implement:

- Git repository, `.gitignore`, and `global.json` pinning .NET SDK 8.0.424
- `apps/web` Next.js application with strict TypeScript and Tailwind
- `apps/api` ASP.NET Core solution with `API`, `Application`, `Domain`, and `Persistence` projects
- SQLite for durable state and Docker Compose for Redis
- Environment configuration through `.env.example`
- Health checks for API, database, and Redis
- Structured logging
- Initial CI workflow for restore, build, and test
- Empty but real lobby shell that reports API health rather than invented presence

Exit criteria:

- `docker compose up` starts Redis
- API health endpoint reports dependency status
- Web app loads and can reach the API
- CI runs unit-test placeholders successfully

## Phase 2 — Anonymous identity

Goal: a guest can arrive, receive a session, and set a nickname and avatar.

Implement:

- Guest session creation and hashed cookie credentials
- Onboarding for nickname and avatar
- Session middleware for REST
- Idle and absolute expiry
- Same-browser recovery
- Logout / leave that revokes or clears the local session as specified
- Public guest DTO that excludes internal identifiers

Tests:

- Session cookie flags
- Expired session rejection
- Token hash verification
- Nickname and avatar validation
- Public responses never include token material or internal IDs

## Phase 3 — Rooms and realtime chat

Goal: guests can hang out in public and private rooms.

Implement:

- Public room discovery, creation rules, join, and leave
- Private room creation, invitation tokens, and join-by-link
- Capacity enforcement
- SignalR room hub
- Message send, history window, timestamps
- Presence and typing
- Reconnect snapshot
- Host close and basic participant list

Tests:

- Non-member cannot read or send room messages
- Private room cannot be joined without a valid invitation
- Capacity cannot be exceeded under concurrent joins
- Reconnect restores membership from the server
- Message length and rate limits

## Phase 4 — Matchmaking

Goal: guests can be grouped into activity rooms without duplicate or lost queue state.

Implement:

- Quick Match
- Custom Match for activity, group size, and language
- Redis queues, locks, and TTLs
- Match notification and room entry
- Leave, disconnect, expiry, decline, and cleanup
- Duplicate ticket protection

Tests:

- Concurrent enqueue creates one active ticket
- Two matchers cannot assign the same guest twice
- Expired and disconnected tickets leave the queue
- Matched room capacity matches the formed group

## Phase 5 — Activities

Status: backend modules are in place. Hidden-state, scoring, timer, submit-as-another-player, and reconnect tests cover the three games. The activity directory and game interfaces are a later frontend issue.

Goal: the three launch games run as server-authoritative modules.

Order:

1. Shared activity session lifecycle
2. Would You Rather, the smallest ruleset
3. Trivia Battle
4. Find the Impostor

Each game includes lobby-to-start, rounds, filtered state, results, and cleanup.

Tests:

- Correct answers, votes, and impostor secrets are absent from unauthorised payloads
- Timers and scoring are decided on the server
- A player cannot submit for another participant
- Disconnect and reconnect restore the current round view

## Phase 6 — Safety and polish

Goal: the hangout is usable and defensible with strangers.

Implement:

- Report, block, and mute
- Host moderation actions
- Audit events
- Rate limiting and flood protection
- Consistent error handling
- Responsive layout, accessibility, and empty/error states
- Security tests for authorization and room access
- Basic performance checks for lobby, chat, and matchmaking

## Phase 7 — Deployment preparation

Goal: a documented path to a production environment.

Prepare:

- Production configuration
- Container builds
- Migration strategy
- Redis and SQLite deployment notes
- Reverse proxy, HTTPS, and sticky sessions
- Monitoring, logging, and backups
- Deployment runbook

## Working method

- One phase at a time
- Small reviewable increments inside a phase
- No mocked feature described as complete
- Documentation updated in the same increment as the behaviour
- Questions only when a requirement blocks a sound decision

## Definition of done

A feature is done when:

1. Backend behaviour works.
2. Persistence is correct where required.
3. Authorization is enforced.
4. Realtime behaviour is handled where applicable.
5. Loading, error, and empty states exist.
6. Tests cover the important behaviour.
7. Documentation is updated.
8. The implementation matches this architecture.

## Immediate next step after approval

Start Phase 1 only:

1. Initialise the repository.
2. Pin the toolchain.
3. Scaffold web, API, Compose, health checks, logging, and CI.
4. Stop and review before guest identity work.
