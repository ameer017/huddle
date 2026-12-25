# Huddle design system

The visual rules for the web app. Tokens live in one file, [`apps/web/src/app/globals.css`](../apps/web/src/app/globals.css); components use the semantic utilities it defines and never hard-code colours.

The Phase 1 design canvas (mobile and desktop, both themes, every developer-status state) is the reference for the lobby: [Huddle — Phase 1 lobby design](https://claude.ai/artifact/MRPtrNGSuDnJmJWDugLTEB).

## Principles

- **Mobile first.** Design from 360px up. Desktop is an expansion of the phone layout, not the other way round.
- **Real activity only.** Never show invented people, counts, rooms or connection states. Use empty states, skeletons or clearly labelled "Soon" markers until the backend serves real data.
- **Calm, warm, social.** Neutral surfaces, one accent for interaction, terracotta sparingly. No gradients, glows or neon.
- **Both themes are designed.** Light is not an inverted dark. Every component must work in both.
- **Accessible by default.** Text meets 4.5:1, touch targets are at least 44px, motion respects `prefers-reduced-motion`.

## Colour

Brand: Deep Slate `#273747`, Muted Blue `#66809A`, Terracotta `#C77F60`, Warm Sand `#D8CBB8`.

| Token (utility) | Dark | Light | Use |
| --- | --- | --- | --- |
| `bg` | `#191D21` | `#F3F0E9` | Page background |
| `surface` | `#22272C` | `#FFFEFC` | Cards |
| `elevated` | `#2B3238` | `#EAE6DE` | Raised surfaces, secondary buttons, badges |
| `line` | `#343C42` | `#E2DDD4` | Borders and dividers |
| `fg` | `#F3F0E9` | `#273747` | Primary text |
| `muted` | `#AAB3BA` | `#62666A` | Secondary text |
| `accent` | `#8AA1B8` | `#526D88` | Links, active nav, selected states (text and icons) |
| `accent-fill` | `#7891AA` | `#526D88` | Primary button fill |
| `on-accent` | `#14181C` | `#FFFEFC` | Text on `accent-fill` |
| `warm` | `#D18A6B` | `#9A5A3F` | Terracotta text highlights |
| `ok` / `warn` / `danger` | green / amber / red | | Status only: online, success, degraded, error |

Where a token differs from the brand brief it is for contrast: light `muted` (brief `#777B7C`), light `warm` text (brief `#B66E50`) and dark `accent` text (brief `#7891AA`) are darker or lighter so small text passes 4.5:1. Dark primary buttons use dark text because white on `#7891AA` is 3.3:1.

**Green is semantic.** Use `ok` only for online presence, success and healthy states, never as decoration.

**Feature card.** The Quick Match card is solid deep slate with cream text in both themes. It is the one strong colour block on Discover.

## Type

Manrope (loaded with `next/font`), Inter as fallback.

| Role | Mobile | Desktop | Weight |
| --- | --- | --- | --- |
| Page title | 30px | 36px | 800 |
| Feature title | 22px | 28px | 800 |
| Section heading | 18px | 18px | 800 |
| Body | 15px | 15–16px | 500 |
| Secondary | 13–14px | 14px | 500–600 |
| Label / badge | 11px uppercase, 0.05em tracking | | 800 |

## Shape and spacing

- Radius: controls 14px, cards 18px, feature card 22px, bottom sheet 24px.
- Spacing follows Tailwind's 4px scale; sections on Discover are 28px apart.
- Shadows only on overlays (`shadow-pop`) and the feature card in light theme.

## Components

All in `apps/web/src/components/ui`:

- `Button`: `primary`, `secondary`, `ghost`, `feature` (on the slate card), `danger` and `danger-outline` (only for actions that can't be undone, such as ending a guest session); `loading`; `unavailable` for features that exist in the UI but not yet in the product (focusable, announced, does nothing).
- `Badge` / `SoonBadge`: "Soon" markers for unbuilt features.
- `Card`, `EmptyState`, `Skeleton`, `SectionHeader`, `StatusDot`, `Icon` (stroke icons on a 24px grid).

## Logo

The brand pack lives in `apps/web/public/brand/`, trimmed to the artwork:

- Full logo, mark and "Huddle" wordmark: `huddle-logo-light.png` (navy, blue and terracotta, for light backgrounds) and `huddle-logo-dark.png` (cream and sand, for dark backgrounds). `huddle-primary.png` is the full-size light logo, used on share cards.
- The mark on its own: `huddle-icon-light.png`, `huddle-icon-dark.png`, and one-colour `huddle-icon-black.png` and `huddle-icon-white.png`.

In the app, `LogoFull` and `LogoMark` show the light or dark artwork to match the theme (the `.theme-light-only` and `.theme-dark-only` classes follow the same rules as the colour tokens). On the deep slate brand panel the dark artwork is used in both themes. The browser tab icon (`src/app/icon.svg`) switches with the system theme, and the home-screen icon (`src/app/apple-icon.png`) sits on cream.

## Guest avatars

36 avatars in three sets of twelve, in `apps/web/public/avatars/<id>.webp` (256px, round, about 6 to 12 KB each):

- Animals: `bear`, `bunny`, `cat`, `fox`, `owl`, `sprout`, `bot`, `ghost`, `star`, `moon`, `cloud`, `drop`
- Masks: `mask-01` to `mask-12`
- Carved faces: `face-01` to `face-12`

The id is what the API stores as `avatarId`, so never rename one. The list lives in `features/guest/guest.avatars.ts`; a new set is its images plus one line there and a name in each language. `GuestAvatar` draws one at any size; an id the app doesn't know (old seed data, say) shows the nickname's first letter instead. The picker shows the sets as tabs and opens the set that holds the current avatar.

Random nicknames are an English adjective and animal ("Calm Otter"), in every language, because other people read the name.

## Rooms

Every room is a door: an arched tile in one of four brand colours, picked from the room's id so it keeps the same colour everywhere, with the first letter of its name. On hover it gives a small knock. A row of seat dots, filled for the people inside, shows how busy a room is. A private room's invite is drawn as an admission ticket. Arrivals and departures appear in the chat as small pills ("Swift Puffin pulled up a chair"), typing as three bouncing dots under the person's avatar, and the first one in a room sees a table with empty seats and tap-to-send icebreakers. Inside a room the conversation gets the whole phone screen: no app header or bottom nav, just the room's header with Back, the people in it, and Leave. Every animation stops when the system asks for reduced motion.

## Games

A game lives inside its room, never on its own page, so the chat is always one glance away. On a phone the game takes the top and a few lines of chat stay below; during talk time it flips and the chat becomes the main thing, with the round's result above it. On desktop the game sits in the middle and the chat beside it. Every round has the same strip on top: the round number with little progress pips, a countdown ring that turns red in the last five seconds, and everyone's avatar, ticked once they've answered. Would You Rather uses two big coloured sides (muted blue and terracotta) that fill to their share when votes are revealed. Trivia answers are letter tiles that turn green or red only when the server reveals the answer. Find the Impostor has Mox, its masked mascot: a secret card you tap to look at and can hide again, a detective on the vote, and Mox losing the mask (or sneaking off) at the unmasking. The game screens never know an answer, role or word before the server sends it.

## Navigation

Five destinations, always in this order: Discover, Activities, Hangouts, Communities, Profile. A fixed bottom bar on phones and a sidebar from `md` (768px) up. A destination that is not built yet (Communities today) is dimmed, marked Soon and is not a link.

## Theme

`<html data-theme="light|dark">` is set before first paint by a small inline script. The choice is stored in `localStorage` under `huddle-theme`; with no stored choice the app follows the system setting. The appearance icon shows the current choice and cycles system, light, then dark. Language is a menu in the sidebar on desktop, and in the header on phones and guest screens.

## Languages

The app speaks English, French, Portuguese, Spanish and Arabic. Only the app's own text is translated; game content such as trivia questions is not, and will need its own plan.

- The language comes from the guest's choice in Profile → Language, saved in a `huddle-locale` cookie for a year. With no choice saved, the browser's preferred languages decide, falling back to English.
- It is read on the server, so the first paint is already in the right language and `<html lang dir>` is set correctly.
- Arabic is right to left. Layouts use logical `start`/`end` spacing so they mirror on their own. Arabic text uses IBM Plex Sans Arabic, because Manrope has no Arabic letters; it is only downloaded when Arabic is on screen. Letter-spacing is switched off in right-to-left text so the letters stay joined.
- Dates, times, numbers and lists use the built-in `Intl` formatting for the active language: `format.date`, `format.time`, `format.number` and `format.list` from `useInternationalization()`. Numbers passed into `t()`, such as `{seconds}`, are formatted the same way.
- Plurals: sentences today only name things ("Redis is degraded"), so a one/many pair is enough. Before a sentence shows a count, use `Intl.PluralRules`, because Arabic has six plural forms.
- The "huddle" wordmark and service names such as SQLite and Redis stay the same in every language.

## Developer status

A small "Dev" chip (mobile header) or sidebar row (desktop) opens the API, SQLite and Redis health from `GET /health`. It is shown in development and hidden in production builds unless `NEXT_PUBLIC_DEV_STATUS=true`. It only ever shows what the API reported.
