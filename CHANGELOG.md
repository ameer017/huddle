# Changelog

All notable changes to Huddle will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

## [Unreleased]

### Added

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
- Web app in five languages: English, French, Portuguese, Spanish and Arabic (right to left), with a language picker in Profile, server-side language detection, and checks that stop untranslated text from being added
- TanStack Query for data from the API, with shared defaults, per-feature query keys, a test helper, and a "Frontend state management" section in `docs/ARCHITECTURE.md`
- All web tests moved into `apps/web/tests/`, mirroring `src/`, with shared test data factories and a `renderWithProviders` helper

### Changed

- Backend target set to the installed .NET 8 SDK 8.0.424
- ASP.NET Core API refactored to a layered solution: `API`, `Application`, `Domain`, and `Persistence`
- Local mock seed data in `apps/api/mock-data.json` for development play

### Fixed

- CI workflow YAML so the generated `.env` heredoc stays inside the job step
- API correlation IDs longer than 128 characters are replaced instead of echoed
- CI pnpm setup so the Action no longer conflicts with `packageManager` in `package.json`
- CI backend restore, build, and test now use `apps/api/api.sln`
