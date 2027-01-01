# Contributing to Huddle

Thank you for helping build Huddle. This project is a browser-based social hangout platform: anonymous-first, mobile-first, activity-driven, and real-time.

Please read this guide before opening an issue or pull request. By participating, you agree to follow the [Code of Conduct](CODE_OF_CONDUCT.md).

## Current project status

Huddle is in early development.

- Phase 0 architecture and product docs are in `docs/`.
- Phase 1 infrastructure uses a local SQLite file and can start Redis with Docker Compose.
- The ASP.NET Core API lives in `apps/api` as `API`, `Application`, `Domain`, and `Persistence`.
- Web scaffolding lands in a later Phase 1 issue.
- Do not open large implementation pull requests that skip the current phase.

If you want to change product scope, architecture, security posture, or the data model, open an issue first.

## Ways to contribute

- Report bugs
- Propose product or engineering improvements
- Improve documentation
- Implement an agreed issue
- Add or strengthen tests
- Review pull requests

Security vulnerabilities must be reported privately. See [SECURITY.md](SECURITY.md). Do not open a public issue for a vulnerability.

## Before you start

1. Read [README.md](README.md).
2. Read the relevant docs:
   - [docs/PRODUCT_OVERVIEW.md](docs/PRODUCT_OVERVIEW.md)
   - [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md)
   - [docs/IMPLEMENTATION_PLAN.md](docs/IMPLEMENTATION_PLAN.md)
   - [docs/SECURITY.md](docs/SECURITY.md)
3. Search existing issues and pull requests.
4. For anything larger than a small fix, open an issue and wait for agreement on the approach.

## Development setup

Local development requires:

- Git
- Docker and Docker Compose
- Node.js 22+
- pnpm
- .NET 10 SDK 10.0.405

Use the .NET 10 SDK for this repository. Confirm with `dotnet --version` before building the API.

Copy `.env.example` to `.env`, then follow [docs/DEVELOPMENT.md](docs/DEVELOPMENT.md). Never commit real secrets, cookies, tokens, or connection strings.

Install commit hooks from the repository root:

```bash
pnpm install
```

## Branching and commits

- Branch from `main`.
- Use a short, descriptive branch name, for example `docs/contributing-guide` or `feat/guest-session`.
- Keep commits focused.
- Write commit messages in the conventional commit format, in the imperative mood.
- The first line must be at least 75 characters and must end with the related issue number:
  - `docs: add contribution guidelines for local setup, hooks, and commit messages #1`
  - `feat: create an anonymous guest session cookie for first-time lobby visitors #8`
  - `fix: reject expired guest sessions before any room or chat request can run #9`
- Install Git hooks once after cloning with `pnpm install` at the repository root.
- Do not rewrite published history on `main`.
- Do not force-push to `main`.

## Pull requests

1. Create a branch for the change.
2. Keep the pull request small enough to review.
3. Fill in the pull request template.
4. Link the related issue.
5. Update documentation in the same change when behaviour, setup, or architecture changes.
6. Add or update tests for the behaviour you changed.
7. Make sure the project still builds and the relevant tests pass.

A pull request is ready for review when:

- The change matches the agreed issue or documented plan
- Authorization and validation are handled on the server where relevant
- Loading, empty, and error states exist for user-facing work
- No secrets or environment-specific credentials are included
- The description explains what changed and how it was tested

Draft pull requests are welcome for early feedback.

## Engineering standards

Follow the architecture and security docs. In particular:

- Keep domain logic out of controllers and SignalR hubs.
- Treat the browser as untrusted.
- Never trust client-supplied user IDs, room membership, roles, scores, or permission claims.
- Use strict TypeScript on the frontend.
- Use nullable reference types in C#.
- Prefer clear layer and feature boundaries over premature abstractions.
- Do not introduce microservices, Kubernetes, or event-streaming infrastructure unless the architecture docs are updated first.
- Do not invent live user counts or fake production activity.
- Do not expose hidden game state, session credentials, or internal guest identifiers.

User-facing work is incomplete if only the happy-path UI exists.

## Testing

Add tests for the behaviour you change.

Expected coverage as the codebase grows:

- Unit tests for business logic
- Integration tests for critical flows
- Authorization and room-access tests
- Matchmaking concurrency tests
- SignalR behaviour tests
- Hidden-state tests for activities

Do not mark a feature complete if it is mocked or only partially implemented.

## Documentation

Update docs in the same pull request when you change:

- Setup or run instructions
- Architecture or layer and feature boundaries
- Security controls
- Public behaviour
- The implementation plan

Architecture Decision Records belong in `docs/adr/` once that folder exists. Use them for decisions that future contributors would otherwise have to reverse-engineer.

## Reporting bugs

Use the bug report template and include:

- What you expected
- What happened
- Steps to reproduce
- Environment details
- Screenshots or logs with secrets and personal data removed

## Proposing features

Use the feature request template. Explain the user problem, the proposed behaviour, and how it fits the current phase. Features that skip anonymous hangout basics, or that add communities and accounts before rooms and activities work, will usually be deferred.

## Security and privacy

- Report vulnerabilities privately through [SECURITY.md](SECURITY.md).
- Do not include session cookies, invitation tokens, private messages, or personal data in issues, pull requests, logs, or screenshots.
- Do not add analytics, tracking, or third-party scripts without prior discussion.

## Review

Maintainers may request changes, ask for a smaller pull request, or decline work that conflicts with the current phase or architecture. Review comments should stay specific and respectful.

## Questions

Open a GitHub issue for project questions that are not security-sensitive. For conduct concerns, follow [CODE_OF_CONDUCT.md](CODE_OF_CONDUCT.md).
