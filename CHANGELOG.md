# Changelog

All notable changes to Huddle will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

## [Unreleased]

### Added

- MVP scope checks that keep communities as a placeholder and guest sessions as the only identity
- Content Security Policy on web and API responses, with no `unsafe-eval` in production
- Report filing stores up to 20 nearby chat messages on the report, and that snapshot remains after ordinary chat retention
- Session-scoped room ban test: a kicked guest session cannot rejoin, and a later guest session is a new identity
- Security trust-boundary tests, hidden-state regression checks, and lobby, chat, and matchmaking performance baselines
- CI secret scanning with Gitleaks, plus NuGet and pnpm dependency audits
- Guest report, block, and mute, plus host kick and mute, with audit events and room bans
- Room snapshots say whether the current guest is host-muted, so a reload can restore the muted composer
- Host mutes persist across leave and rejoin, kicks drop live presence, and activity snapshots hide blocked or muted players
- Redis-backed IP rate limits shared across API instances, with flood blocks after chat or report floods
- Fly Deploy GitHub Action that releases the API to Fly.io after CI succeeds on `main`
- Live Discover presence: onboarded guests heartbeat while the app is open, and the greeting shows how many people are online
- Matchmaking tickets include the public guests waiting in the same queue, and the waiting screen seats those avatars
- Phase 0 product, architecture, implementation, and security documentation
- Contribution guidelines, code of conduct, security reporting policy, and GitHub issue and pull request templates
- Local Docker Compose stack for PostgreSQL 18.7 and Redis 8.12.2
- `.env.example`, `global.json`, structured logging defaults, and CI workflow
- ASP.NET Core API foundation with module folders, PostgreSQL, Redis, Problem Details, and health checks
- Commit lint for conventional messages, a 75-character minimum, and a trailing issue number
- Next.js web app in `apps/web` (App Router, React 19, strict TypeScript, Tailwind CSS 4) with the Discover lobby shell, Activities, Hangouts and Profile pages, and five-item mobile and desktop navigation
- Design system tokens for light and dark themes, theme preference saved on the device, and `docs/DESIGN.md`
- Developer status chip that shows live API, PostgreSQL and Redis health from `GET /health`, with loading, empty, error and unreachable states
- Web unit tests with Vitest and Testing Library
- Web app in five languages: English, French, Portuguese, Spanish and Arabic (right to left), with a language menu in the sidebar, server-side language detection, and checks that stop untranslated text from being added
- TanStack Query for data from the API, with shared defaults, per-feature query keys, a test helper, and a "Frontend state management" section in `docs/ARCHITECTURE.md`
- All web tests moved into `apps/web/tests/`, mirroring `src/`, with shared test data factories and a `renderWithProviders` helper
- Domain unit tests for guest session creation, onboarding, expiry, renewal, revocation, and age attestation
- SQLite guest session persistence with unique public ID and token hash indexes, a session store, and Persistence tests
- Guest session application services for create or recover, profile, age attestation, and logout
- `GET /api/guest/session` returns the current guest public profile from the session cookie
- `POST /api/guest/create-session` creates or recovers a guest session and sets the `huddle-guest` cookie
- `POST /api/guest/logout` revokes the guest session and clears the `huddle-guest` cookie
- `POST /api/guest/attest-age` records guest age attestation
- Credentialed CORS for the configured web origin, and CSRF checks on state-changing API requests
- Guest session middleware that resolves the `huddle-guest` cookie on REST requests
- `Secure`, `HttpOnly`, and `SameSite=Lax` flags on the guest session cookie
- API tests for cookie flags, expired session rejection, nickname and avatar validation, and public guest responses
- Guest onboarding in the web app: entry screen with an adults-only notice, "Make your guest" with nickname, random nickname and avatar, the guest's name and avatar in the lobby welcome, header and sidebar, and an expired-session screen
- Guest profile settings: change nickname and avatar, and end the session with a confirmation
- 36 guest avatars in three sets (animals, masks, carved faces)
- `GuestGate`: every app page needs an onboarded guest; nothing about the session is kept in web storage
- Public and private rooms with membership, hashed invitation tokens, transactional capacity, host close, and participant lists
- Shared IP rate limiter for guest and room endpoints
- Room SignalR hub with cookie authentication, persisted chat, Redis presence and typing, reconnect snapshots, and membership checks
- Authorization tests that a non-member cannot read or send room messages, reconnect restores server membership, and message length is enforced
- Shared IP rate limiter for SignalR hub negotiate, chat sends, and typing
- Matchmaking domain for activities, queue tickets, and interest preferences, with SQLite tables and one open ticket per guest
- Redis matchmaking queues, locks, and TTLs for Quick Match and Custom Match
- Matchmaking REST endpoints, LobbyHub match notifications, a matcher worker, and matched private rooms
- Matchmaking tests for duplicate enqueue, concurrent tickets, formed room capacity, expiry, disconnect grace, and decline
- Web Hangouts lists real open public rooms with seats and time left, with loading, empty and error states; the lobby shows up to three of them
- "Start a room" sheet for public and private rooms, with a random name, seat picker, and an invite ticket for private rooms that is kept in memory only
- Live room screen over SignalR: chat, who's here and away, typing, arrivals and departures, icebreakers for the first one in, host close for private rooms, and Leave
- Leaving a room screen any way inside the app gives the seat back; seats update when someone leaves; closing a private room's invite ticket takes the host in; invites survive a refresh during onboarding
- Live rooms hold events that arrive while loading, retry a stale anti-forgery token, close when their time runs out, and don't show a quick reconnect as leaving; sheets keep keyboard focus inside; the lobby's room error has Try again
- Web Quick Match and Custom match: pick a game (and a group size and language for Custom), wait at a table with a live timer that opens up to smaller groups after 20 seconds, then go straight into the matched room; leave the queue or turn a match down anytime, with timeout, dropped, reconnecting, rate-limited and matchmaker-down states
- Room reconnects on its own after a dropped connection, pauses sending meanwhile, and reloads the room afterwards; "Try again" once it gives up
- `/join/[token]` invite links, with the token sent in the request body and removed from the address once joined; guests without a session make one first and are taken to the invite after
- `GET /api/rooms/mine` lists rooms the guest already belongs to, including private rooms
- `POST /api/rooms/{publicId}/invitations` lets a private-room host mint a new invite and revoke the previous token
- Hangouts lists rooms the guest is already in, including private rooms, and opens them without joining again
- The private-room host can mint a new invite from Room details when this tab no longer has the link
- Netlify and Fly.io config for a test deploy of the web app and API
- robots.txt, a public-only sitemap, and baseline SEO metadata; guest, room, invite, and session pages stay out of the index
- Server-authoritative activity sessions for Would You Rather, Trivia Battle, and Find the Impostor, with filtered snapshots, server timers and scoring, and hidden-state tests
- Would You Rather prompts fetched from `https://dumbapis.com/would-you-rather` when a game starts, with the local catalog as fallback
- Trivia Battle questions and categories fetched from Open Trivia DB, with `GET /api/trivia/categories` and an optional start category
- Timed discussion after Trivia and Would You Rather reveals so players can talk in room chat before the next round
- Hidden-state, scoring, timer, submit-as-another-player, and activity reconnect tests for Trivia Battle, Would You Rather, and Find the Impostor
- Impostor categories now contain more than one possible word, so the public category does not reveal the secret word
- Web games inside the room: a ready screen with the rules, a host game picker (with Trivia categories), Would You Rather voting and the room's split, Trivia answers with the reveal and leaderboard, Find the Impostor role card, one-word clues, voting and the unmasking, timed talk time where chat takes over, final scores with Play again, and the early-stop screen. Everything comes from the server, and reconnecting or refreshing returns to the current round
- Activities page shows player counts, rounds and how each game plays, with Find a match for each game

### Changed

- Backend target moved from unsupported .NET 8 to .NET 10 LTS, with SDK 10.0.405, ASP.NET Core / EF Core / SignalR 10.0.16, and .NET 10 container images
- Security and architecture docs now record the residual anonymous-abuse limit: a new guest session is a new identity, the public MVP keeps the current rate limits and moderation tools, and device fingerprinting stays out of scope
- Architecture docs now describe the current system and keep only the risks that are still open
- Entity Framework Core SQLite packages updated to 8.0.34 so the native SQLite library is no longer on a vulnerable release

- Find the Impostor now starts at 2 players, matching Trivia Battle and Would You Rather
- Activity snapshots catch up every expired phase so a reconnect restores the round the server clock is actually in
- Live activity snapshots are limited to active participants, so a later room joiner cannot read the current round
- Web app pages moved into the `src/app/(app)` route group behind the guest gate; `/` is now the guest entry screen instead of a redirect to the lobby
- Backend target set to the installed .NET 8 SDK 8.0.424
- ASP.NET Core API refactored to a layered solution: `API`, `Application`, `Domain`, and `Persistence`
- Local mock seed data in `apps/api/snippet`, one `.txt` file per collection
- Durable storage switched from PostgreSQL to SQLite; Redis remains the ephemeral store

### Fixed

- CI workflow YAML so the generated `.env` heredoc stays inside the job step
- API correlation IDs longer than 128 characters are replaced instead of echoed
- CI pnpm setup so the Action no longer conflicts with `packageManager` in `package.json`
- CI backend restore, build, and test now use `apps/api/api.sln`
- `global.json` pinned back to .NET SDK 8.0.424
- Guest onboarding now requires age attestation, and the API accepts only the 36 catalog avatar IDs
- A profile save refused for missing age attestation now sends the guest back to the entry screen
- Guest CSRF cookie is HttpOnly, guest writes are rate-limited, and validation errors no longer include parameter names
- Guest cookies use `SameSite=None` on HTTPS so a local HTTP page can call an HTTPS API
- Private room join accepts the invitation token in the request body instead of the URL
- Restored `GET /health` so the developer status chip can report API, SQLite, and Redis
- Room hub now requires the configured web origin and uses the central rate limiter for chat
- A matched guest who entered the room is no longer declined when the accept window ends
- Leaving a matched room declines the ticket so the guest can queue again
- A REST-only queue expires after the disconnect grace when the guest stops checking the ticket
- The matcher re-checks tickets before forming a room and continues with remaining groups
- Leave and close no longer hang when Redis still holds chat connections from before a restart
- Production startup migrates SQLite without development seed data
- Production honours reverse-proxy forwarded scheme and client IP so guest cookies and `/health` work behind TLS termination
- Netlify deploy now enables the Next.js Runtime so App Router pages are served instead of a 404
