# INIS Online — client rebuild plan (2026-12-13)

Ari: "redo everything that you see; the engine can stay." The Godot client looks like a desktop
panel squeezed onto a phone: default widgets, no art direction, a text HUD around small 3D hexes.
This plan replaces the whole client and all of its visuals. The rules engine (`Inis.Core`), the
AI, the server, accounts, the protocol, store listings and bundle ids stay.

## Decisions

| Area | Choice | Why |
|---|---|---|
| Client | **Web app**: TypeScript + React 19 + Vite, in `web/` | INIS is a 2D card/map game: layout, type, animation and every screen size are what the web does best; same stack as the rest of Ari's sites. |
| Board | **SVG** island (hex tiles as illustrated paths), pan/zoom by pointer/pinch | Crisp at any DPI, cheap on phones, every element is tappable and animatable. |
| Animation | CSS transitions + Motion (`motion` package) for cards, clans, clashes | Declarative, 60 fps on mobile, no game loop to maintain. |
| Rules offline | **`Inis.Core` compiled to WebAssembly** (`Inis.Wasm`, .NET `browser-wasm`, `[JSExport]` JSON API), in a Web Worker | One rules implementation for server and client, no port; offline vs-AI and hotseat keep working with no network. |
| Online | Same WebSocket protocol and REST API as today (`/api/ws/game/{id}`, lobbies, auth) | No server change; online and local games render through one `GameSource` interface. |
| Mobile | **Capacitor** wraps the web build for iOS and Android | Same bundle ids (`com.aricummings.inisonline`), same signing secrets, ships as an update through TestFlight/App Store and Play alpha. |
| Desktop | **Tauri v2** (MSI, DMG, AppImage/deb) + the web build itself at `inis.aricummings.com/play` | Small native installers from the same build; the web version needs no install. |
| LAN mode | **Dropped** for now | Browsers can't do UDP discovery or host sockets. Online lobbies with invite codes cover it; can return later as a native plugin. |
| Godot client | Stays in the repo and in testing until the web client is better, then retired | Testers never lose a working build. |

## Art direction

"Illuminated island": a painted, top-down map of Inis at dusk, with Celtic knotwork framing.
- **Palette:** deep night-sea ground (#0E1622 → #1B2A3A), parchment cards (#EFE4CC), violet brand
  accents (#A77BF3 / #C4A8F8) for interactive things only, torc gold (#D8A24A) for honours
  (Brenn, Pretenders, Deeds). Each clan a saturated, colour-blind-safe hue with a shape mark.
- **Type:** a display serif with an insular feel for titles and card names, a clean humanist sans
  for rules text and UI. Self-hosted, no CDN.
- **Territories:** hexes drawn as land shapes (soft coastline edge, terrain illustration inside,
  name on a ribbon), the sea around them with subtle animated waves. Capital, Sanctuaries and
  Citadels as small illustrated tokens.
- **Clans:** standing figures (simple silhouettes) in clan colours, stacked with a count badge.
- **Cards:** a frame system per type (Action = bronze, Epic Tale = violet, Advantage = green),
  art window, name, Season/Triskel icons, rules text in our own words. Original art only.
- **Motion:** cards fly from hand to the table; clans slide between hexes; a clash pulses its
  hex and opens a clash tray; turn changes ripple the player ring.
- **Sound:** keep the existing original SFX/ambient; replay on the new events.

## Screens (phone landscape first, then tablet, then desktop)

1. **Title**: full-bleed island illustration, logo, Play / Online / How to play / Settings.
2. **New game**: player count, seat colours, AI difficulty, expansions; one screen.
3. **Online**: sign in / register, lobby list, create with invite code, join by code, seats with
   AI fill, ready/start; account deletion in Settings (App Store requirement).
4. **Game table**:
   - The island fills the screen; players ring along the top edge (clan colour, clans in reserve,
     Deeds, hand size, Brenn crown, Pretender token, whose turn).
   - Your hand fans along the bottom; tap a card to lift it, the board highlights valid targets,
     tap a territory to play. Triskel windows slide up as a prompt with the offered cards.
   - Draft as a full-screen card picker; clashes in a tray over the board (exposed vs sheltered
     clans, maneuver buttons).
   - Log as a pull-out drawer; territory details on long-press.
5. **How to play**: short illustrated walkthrough + card glossary.
6. **Settings**: audio, animation speed, reduced motion, colour-blind marks, account.
7. **Game over**: winner banner, victory condition met, rematch.

## Phases

| # | Phase | Output |
|---|---|---|
| 0 | Plan + spikes | This doc; `Inis.Wasm` builds and runs a game in a browser; Vite app boots. |
| 1 | Design system + mockups | Tokens, fonts, tile and card art pipeline, three key screens rendered in the real app with fake data; screenshots to Ari. |
| 2 | Local play | Engine worker, `GameSource` (local), title/new game/table/draft/clash/game over, vs AI + hotseat. |
| 3 | Online | REST + WebSocket `GameSource`, auth, lobbies, reconnection, account deletion. |
| 4 | Mobile packaging | Capacitor iOS/Android projects, icons/splash, safe areas, haptics; CI builds AAB + IPA under the existing ids and secrets. |
| 5 | Desktop + web | Tauri installers in CI; `/play` on the INIS site. |
| 6 | Polish + release | Animations, sound, onboarding, accessibility, store screenshots; v2.0.0 to TestFlight/Play; App Store resubmission with a new recording. |
| 7 | Retire Godot | Remove `game/`, Godot jobs from CI; LAN noted as future work. |

## Quality bar (before testers see it)
- Phone landscape 360×780 up to desktop 2560×1440 without overflow; tap targets ≥ 44 px.
- First paint < 2 s on a mid phone; engine ready < 4 s (wasm cached after first load).
- Full games vs AI and online complete in automated browser runs (Playwright) on phone and desktop sizes.
- Visual review by screenshot at each phase; Ari sees mockups before Phase 2 work goes far.

## Progress (2026-12-13)
Phases 0–5 and 7 done; 6 mostly: v2.0.1 on every platform, `/play` live, store assets replaced.
Open: App Store resubmission (needs Ari's recording), Play listing review, onboarding/tutorial polish,
painted art (needs Ari's OK to spend Figma AI credits, or stays hand-drawn SVG).
