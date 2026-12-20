# Security policy

This file explains how to report a vulnerability in Huddle. Product security requirements and controls live in [docs/SECURITY.md](docs/SECURITY.md).

## Supported versions

Huddle is in early development. Until a versioned release exists, only the current `main` branch is supported.

## Reporting a vulnerability

Please report security issues privately. Do not open a public GitHub issue, pull request, or discussion for a vulnerability.

Use GitHub's private vulnerability reporting for this repository:

[https://github.com/ameer017/huddle/security/advisories/new](https://github.com/ameer017/huddle/security/advisories/new)

If private reporting is unavailable, contact the repository maintainers privately through GitHub and ask for a confidential channel. Do not include exploit details in a public thread.

Include as much of the following as you can:

- A description of the issue
- The affected area, such as guest sessions, rooms, SignalR, matchmaking, or activities
- Steps to reproduce
- Potential impact
- Any suggested fix, if you have one

Do not include live session cookies, invitation tokens, private messages, or personal data unless a maintainer asks for a redacted sample through the private channel.

## What to expect

- Maintainers will acknowledge a complete report as soon as practical.
- We will investigate and keep the reporter informed of progress.
- Please give maintainers a reasonable chance to fix the issue before any public disclosure.
- We will credit reporters who want to be named, unless they prefer to remain anonymous.

## Out of scope for public reports

These belong in a private report if they are exploitable, and never in a public issue with live secrets:

- Guest session theft or fixation
- Private room access without a valid invitation
- Authorization bypass
- Hidden activity state leaks
- Injection, XSS, CSRF, or secret exposure
- Rate-limit or abuse-control bypass that enables harassment or flooding

## Safe harbour

Good-faith security research that follows this policy, avoids privacy violations, and does not disrupt the service is welcome. Do not access data that is not yours, and do not degrade the service while testing.
