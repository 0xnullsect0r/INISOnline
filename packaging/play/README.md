# Google Play listing — INIS Online

Package `com.aricummings.inisonline`. The icon and feature graphic are copied from nullsector-brand
(`logos/inis/`, commit f778adb: the violet cairn); `game/art/icons/` holds the app icons from the same set.

| File | Play Console field |
| --- | --- |
| `icon-512.png` | App icon (512 × 512, full-bleed; Play applies the mask) |
| `feature-graphic.png` | Feature graphic (1024 × 500) |
| `phone-*.png` | Phone screenshots (1920 × 1080, 16:9, violet UI; taken on desktop at 1080p) |

## Store listing

**App name** (30 max): `INIS Online`

**Short description** (80 max):

```
Celtic card-drafting and area control: play the island vs AI, LAN or online.
```

**Full description** (4,000 max):

```
INIS Online is an unofficial, fan-made digital adaptation of the board game INIS: lead a Celtic clan across a growing island, draft action cards, spread your clans, build sanctuaries and citadels, and become the island's High King.

Ways to play
- Single-player against AI opponents
- Local hotseat: pass the device around the table
- LAN: host a game for players on the same network
- Online: free account, lobbies with private codes, friends, fill empty seats with AI

The game
- 2 to 5 players, plus an optional house-ruled 6–8 player mode
- Optional Seasons of Inis expansion cards and fifth clan
- Card drafting each round, then actions, clashes and the race to a victory condition
- A tilted 2.5D island that grows as territories are explored

Fair and quiet
No ads, no in-app purchases, no tracking. Online play needs only a username and password.

Open source
INIS Online is free software (AGPL-3.0): github.com/0xnullsect0r/INISOnline

INIS Online is an unofficial fan project with original artwork. INIS is © Matagot / Christian Martinez; this project is not affiliated with or endorsed by Matagot.
```

## Categorisation and contact

- App or game: **Game**. Category: **Board**. Tags: Board, Strategy, Card, Multiplayer.
- Email: ari@aricummings.com (public on the listing).
- Website: `https://inis.aricummings.com`

## App content

- **Privacy policy:** `https://inis.aricummings.com/privacy`
- **Account deletion URL** (Data safety): `https://inis.aricummings.com/delete-account`.
  In app: Settings → Account → Delete my account.
- **App access:** "All or some functionality is restricted" is NOT needed: single-player,
  hotseat and LAN need no account; online play lets reviewers register their own account
  in-app (no invite). Choose "All functionality is available without special access".
- **Ads:** No.
- **Content rating (IARC):** Category **Game** (board/strategy). Violence: fantasy clan
  "clashes" shown only as tokens being removed, no depiction → answer **No** to violence
  depictions (or "mild fantasy, no blood" if asked). Sex, language, drugs, gambling: **No**.
  Users can interact (online lobbies; no free-text chat) → **Yes, users can interact**;
  shares location: **No**; digital purchases: **No**.
- **Target audience:** 13+ (not designed for children).
- **News app:** No. **COVID / government / financial / health:** No.
- **Data safety:**
  - Collected: **Personal info → User IDs** (username) — required for online play,
    App functionality / Account management. **App activity → Other actions** (game moves
    and records) — App functionality. No data shared with third parties.
  - Encrypted in transit: **Yes** (HTTPS/WSS). Users can request deletion: **Yes**.
  - Not collected: location, contacts, email, phone, photos, device IDs, analytics, crash logs.

## Testing tracks

- Internal testing: Ari + test devices.
- Closed testing (track `alpha`, "INIS testers"): testers come from the shared tester system
  (`https://inis.aricummings.com/test` → admin.aricummings.com → Testers), approved emails pasted
  into the Play email list (Play's API can't manage it). Opt-in link:
  `https://play.google.com/apps/testing/com.aricummings.inisonline`.
  Production access needs ≥ 12 testers opted in for 14 consecutive days.
- CI: `gh variable set PLAY_TRACK --body alpha` (or `internal,alpha` style is not supported by
  r0adkll: one track per upload) once the closed track exists.
