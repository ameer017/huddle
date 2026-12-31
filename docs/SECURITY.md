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

Anonymous identity is cheap to recreate. Controls therefore focus on rate, room safety, and reporting rather than on pretending guests are durable accounts. Room bans, blocks, personal mutes, and host mutes are bound to the current guest session. A new guest session is a new identity.

- Rate-limit session creation, room joins, messages, typing, matchmaking, reports, and activity submissions. Chat sends are limited to 30 per minute per IP, typing to 60 per minute per IP, and matchmaking writes to 30 per minute per IP.
- Use Redis counters so limits survive multiple API instances.
- Add slow-mode or temporary send blocks after flooding.
- Allow guests to leave, mute, block, and report.
- Allow hosts to remove participants from private rooms.
- Record audit events for kicks, bans, report status changes, and invitation revocation.
- Do not provide unrestricted stranger direct messages in the initial release.

Session-creation friction starts as IP-based rate limits on guest CSRF issue, session creation, and other guest writes. Stronger bot controls can be added if abuse appears. Rate-limit counters live in Redis so they apply across API instances. After a chat or report flood, that IP is blocked from those writes for 60 seconds.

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
- When a report is filed, store the minimum message or context needed for review, because ordinary chat may expire.
- Limit moderation data access to moderation workflows.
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
- Content Security Policy that supports Next.js without `unsafe-eval` in production where possible.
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
- Hidden-state regression tests for trivia answers, Would You Rather votes, and impostor secrets
- Dependency and secret scanning in CI: Gitleaks on git history, NuGet vulnerable-package listing, and `pnpm audit` at moderate severity or higher. GitHub secret scanning and push protection are also enabled on the repository.

## Out of scope for the first release

- End-to-end encrypted chat
- Hardware-backed device identity
- Full trust-and-safety console
- Cross-device guest recovery

These can be revisited after the core hangout loop is safe enough to operate.
