# Huddle product overview

## Purpose

Huddle is a digital hangout. The product should feel like arriving somewhere people are already spending time, choosing an activity or a room, and joining in.

The central principle is:

**Show up. Find people. Do something together.**

Huddle is not a conventional social network. Profiles, follows, and communities matter later. The first experience is presence, rooms, chat, matchmaking, and shared activities.

## Audience

The initial audience is adults aged 18 and above.

Anonymous use is the default. Registration is optional and introduced later. Anonymous users must be able to finish an activity without being forced to create an account.

## Product principles

- **Anonymous-first.** A guest can arrive, pick a nickname and avatar, and participate immediately.
- **Mobile-first.** The primary layout is a phone-sized viewport. Desktop is an expansion of that layout.
- **Activity-driven.** People gather around something to do, not around a feed.
- **Real-time.** Presence, chat, rooms, and games update live.
- **Honest presence.** Online counts and live indicators come from actual connected sessions. Production must never invent activity.
- **Safety by design.** Adults-only social interaction with strangers requires reporting, blocking, muting, host controls, and rate limits from the first public release.

## Guest experience

A guest should be able to:

1. Open Huddle.
2. Receive a temporary guest identity.
3. Choose or randomise a nickname.
4. Choose an avatar.
5. Discover people, rooms, and activities.
6. Join a public room or a matchmaking queue.
7. Chat, play, leave, report, or block.
8. Return later in the same browser while the guest session is still valid.

Guest identity is bound to a secure browser session. Cross-device persistence is not promised for anonymous guests.

## Core surfaces

### Discovery homepage

The homepage is a live lobby, not a marketing page. It shows:

- Welcome section with the guest nickname
- People currently online
- Recommended activities
- Active public hangout rooms
- Trending or featured communities, once community data exists
- Quick Match
- Custom Match

Until real community data exists, the communities section is an honest empty or coming-soon state. It must not display fabricated communities or fake member counts.

### Rooms

| Type | Discoverable | Access | Typical use |
| --- | --- | --- | --- |
| Public | Yes | Open, subject to capacity and moderation | Drop-in hangouts |
| Private | No | Secure invitation link | Friends hanging out |
| Matched | No | Assigned by matchmaking | Activity groups |

Every room has identity, type, membership, capacity, timestamps, status, chat, and moderation controls.

### Matchmaking

- **Quick Match:** choose an activity, wait, get grouped, enter a matched room.
- **Custom Match:** choose activity, preferred group size, and language where supported. Interests may be collected, but the product must not claim compatibility based on attributes the matcher does not actually evaluate.

Matching is activity-first.

### Activities in the first release

1. **Trivia Battle** — timed multiplayer quiz with scoring and a leaderboard.
2. **Would You Rather** — vote on two options, reveal group results, continue through rounds.
3. **Find the Impostor** — hidden roles, clues, discussion, voting, and reveal.

Game rules, timers, scoring, hidden information, and results are authoritative on the backend.

### Safety actions available to guests

Guests can leave a room, mute or block another participant in the current experience, and report abuse. Hosts of private rooms can remove participants and close the room.

Unrestricted stranger-to-stranger private messaging is out of scope for the initial release.

## Later product areas

These are designed for, but they stay out of the MVP. Guest sessions remain the only identity until the hangout loop is ready to operate:

- Persistent accounts and guest-to-account linking
- Following, friendships, and reconnecting with previous contacts
- Communities, membership, and community rooms
- Additional activities

When an anonymous user tries to preserve a connection, the product explains that a persistent identity is required and offers optional account creation.

## MVP success criteria

A first public-quality MVP is successful when an adult can:

1. Arrive without registering.
2. See real live presence.
3. Join a public room and chat.
4. Create or join a private room by invitation.
5. Quick Match or Custom Match into an activity.
6. Complete Trivia Battle, Would You Rather, or Find the Impostor.
7. Leave, reconnect, report, and block.
8. Do all of the above on a phone.

## Explicit non-goals for the first release

- Native mobile apps
- Unrestricted direct messages
- Public follower graphs for guests
- Algorithmic compatibility scoring based on personal characteristics
- Microservices or multi-region active-active deployment
- Fake seed activity in production
