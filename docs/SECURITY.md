# Huddle security

Security is part of the first release. Anonymous social software with strangers is an abuse target even before accounts exist.

## Trust model

The browser is untrusted. The API is the security boundary.

The server never trusts client-supplied:

- user or guest identifiers
- room membership
- host or moderator role
- scores, votes, or game outcomes
- invitation validity
- presence counts

Every REST endpoint and SignalR method authenticates the guest session and authorizes the action against server state.

## Assets

- Guest session cookies and token hashes
- Private room invitation tokens
- Room membership and chat
- Hidden activity state: trivia answers, unrevealed votes, impostor roles, secret words
- Moderation reports and audit events
- Database and Redis credentials
- Future account credentials

## Guest session security

- Issue a cryptographically random session token.
- Store only a hash of the token in SQLite.
- Place the raw token in a `Secure`, `HttpOnly` cookie. HTTPS responses use `SameSite=None` so a local HTTP page can call an HTTPS API; HTTP responses keep `SameSite=Lax`.
- Place the CSRF cookie in a `Secure`, `HttpOnly` cookie with the same SameSite rule. The web app reads the token from `GET /api/guest/csrf` and sends it as `X-CSRF-Token`.
- Do not store session credentials in `localStorage` or `sessionStorage`.
- Rotate or revoke the session on logout and on suspected compromise.
- Enforce idle and absolute expiry on the server.
- Bind SignalR connections to the same cookie session.
- Expose a public guest identifier that cannot be used as a credential.

Cross-device recovery is not offered for guests. That limitation is a security property as well as a product property.

## Authorization

- Public rooms: authenticated guests may join if the room is active, below capacity, and the guest is not blocked or banned from it.
- Private rooms: join requires a valid, unexpired, unrevoked invitation token and available capacity. The API accepts the token in the request body. Only the host may mint a replacement invite, and that revokes the previous token. SQLite stores the token hash only.
- Matched rooms: join requires an assigned match ticket for that guest.
- Host actions: only the current host membership may kick, mute, or close, and only in room types that support hosts.
- Activity actions: only active participants in the current session may submit, and only in the current phase. Activity snapshots hide blocked or muted players, their clues, votes, and answers. A vote against a hidden player is rejected.
- Participant lists require active room membership. Public room metadata can still be read without joining.

Knowing a room public ID is never sufficient authorization.

## Input handling

- Validate all request bodies, query strings, and hub arguments.
- Enforce nickname, room title, and message length limits.
- Sanitise text for storage and render chat as text, not HTML.
- Reject unexpected fields where the contract is closed.
- Use parameterized queries through EF Core.

Proposed initial limits, to be confirmed in implementation:

- Nickname: 3–20 characters
- Message: 500 characters
- Room title: 60 characters
- Report details: 1,000 characters

## Abuse controls

Guest sessions are the MVP identity. Persistent accounts stay out of this release. Anonymous identity is cheap to recreate. Logout, a cleared cookie, or session expiry creates a new guest identity. Room bans, blocks, personal mutes, and host mutes bind to the current guest session, so the same person can return as someone else. That residual limit is accepted for the public MVP. Controls focus on rate, room safety, and reporting. They do not make guest identity durable.

The public MVP keeps these controls in place:

- Redis-backed IP rate limits, shared across API instances, on a 60-second window: 10 guest session create-or-recover requests, 30 other guest writes, 30 CSRF issues, 30 room writes, 30 room joins, 30 chat sends, 60 typing events, 30 hub connects, 30 matchmaking writes, 30 activity writes, 10 reports, and 30 moderation writes per minute.
- A 60-second flood block on chat sends and reports from the same IP after those writes exceed their limit. REST report writes and SignalR chat sends share that Redis flood key.
- Guest leave, mute, block, and report.
- Host kick and mute. A kick writes a room ban for that guest session. A host mute still applies if that guest leaves and rejoins on the same session.
- Audit events for reports, blocks, mutes, host mutes, kicks, bans, room close, and invitation revocation.
- No unrestricted stranger direct messages.

Session-creation friction is the IP rate limit on guest CSRF issue, session create-or-recover, and other guest writes. Production reads the client IP from the reverse-proxy forwarded headers.

MVP decision: the current rate limits, flood blocks, reports, blocks, mutes, and host tools are enough for a public MVP while no observed abuse shows they are too weak. Stronger bot or session-creation friction, such as a CAPTCHA, can be added later if abuse appears or a later review finds these limits too weak. Device fingerprinting and hardware-backed identity stay out of scope.

## CSRF, CORS, and cookies

- Cookie authentication requires CSRF protection on state-changing REST requests.
- Use anti-forgery tokens or an equivalent double-submit/header pattern that works with the chosen cookie setup.
- Restrict CORS to the known web origin and allow credentials only for that origin.
- Do not use `Access-Control-Allow-Origin: *` with credentialed requests.
- Production should prefer a first-party site origin for web and API.

SignalR must validate origin and authenticate the connection before joining groups. Hub requests must send the configured web origin. Hub POSTs, including negotiate, require the same `X-CSRF-Token` header as REST writes. Hub negotiate and hub methods use the central IP rate limiter.

## Secrets

- No secrets in source control.
- Local secrets live in untracked environment files.
- Production secrets come from the host environment or a secret manager.
- Logs must not contain cookies, tokens, invitation secrets, connection strings, or private messages.
- Invitation tokens must not appear in API URLs, query strings, or request paths.

## Data protection and retention

- Hash session and invitation tokens at rest.
- Retain anonymous chat only for the documented windows.
- When a report is filed, store the minimum message or context needed for review, because ordinary chat may expire. Reports keep up to 20 nearby room messages.
- Limit moderation data access to moderation workflows. Public guest APIs do not return report snapshots.
- Provide guests with a way to leave rooms and end the local session.

## Activity secrecy

Game clients receive filtered views.

- Trivia clients do not receive the correct option before reveal.
- Would You Rather clients do not receive individual votes before reveal.
- Impostor clients do not receive the secret word if they are the impostor, and do not receive the impostor identity before reveal.
- Impostor categories contain more than one possible word, so the public category does not reveal the secret word.
- After a game starts, only active activity participants receive snapshots. A later room joiner cannot read the live round.

Tests must assert these absences. UI hiding is not a control.

## Transport and headers

- HTTPS in every shared environment.
- HSTS in production.
- Content Security Policy on web and API responses. The web policy uses a per-request nonce and `strict-dynamic`, allows the configured API origin and SignalR websockets, and does not use `unsafe-eval` in production. Development still allows `unsafe-eval` because React uses it for debugging. `style-src` allows inline styles because the current UI sets React `style` attributes.
- API responses use `default-src 'none'` outside Development. Development keeps a Swagger-compatible policy.
- `X-Content-Type-Options`, `Referrer-Policy`, and frame protections.
- Secure cookie flags in production.

## Moderation workflow

Huddle is adults-only. The first reporting flow should support:

- harassment
- hate or abusive language
- sexual content
- spam
- impersonation or disruption
- other, with details

Reports enter a review queue. Automated enforcement can start with rate limits and host tools. Human review tooling can be minimal at first, but reports must be stored durably and auditable.

Blocking is available without filing a report. A blocked guest should not be able to continue targeting the blocker in the same room experience.

## Age

The product is for adults 18 and above. The entry experience must state that requirement. Stronger age assurance is a product and legal decision; the architecture will keep an age-attestation flag on the guest session so a later check can be added without redesigning identity.

## Security testing expectations

Before a public MVP:

- Authorization tests for rooms, invitations, and activities
- Session expiry and cookie-flag tests
- Private-room access tests
- Hidden-state payload tests that fail if trivia answers, Would You Rather votes, or impostor secrets appear in unauthorised views
- Activity tests that fail if a client can set score or role, submit as another player, or restore a stale round after reconnect
- Rate-limit tests for chat and session creation, including Redis sharing across API instances and the chat flood block
- Session-scoped ban tests that a kicked guest session cannot rejoin, and that a later guest session is a new identity
- Hidden-state regression tests for trivia answers, Would You Rather votes, and impostor secrets
- Header tests that fail if the Content Security Policy is missing, or if production includes `unsafe-eval`
- Scope tests that fail if communities routes, account tables, or a used guest-to-account link appear in the MVP
- Dependency and secret scanning in CI: Gitleaks on git history, NuGet vulnerable-package listing, and `pnpm audit` at moderate severity or higher. GitHub secret scanning and push protection are also enabled on the repository.

## Out of scope for the first release

- End-to-end encrypted chat
- Device fingerprinting
- Hardware-backed device identity
- Full trust-and-safety console
- Cross-device guest recovery

These can be revisited after the core hangout loop is safe enough to operate.
