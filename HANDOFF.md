# INIS Online — HANDOFF

Newest entry first. `transfer.md` is the older, deeper design handoff (phases, engine
contract, conventions); this file tracks the publishing work and what is really done.

## Current state (2026-12-27, keep this block up to date)

- **Stores**: App Store **2.0.3 live** (approved 2026-12-28 15:37 UTC); **2.0.4** (build 2000499) WAITING_FOR_REVIEW, submission 2128847c, goes live by itself; TestFlight public link
  `https://testflight.apple.com/join/QeVQYKF5`; Play closed test (alpha) gets every `vX.Y.Z` tag; Play production
  empty: needs 12+ testers opted in 14 days in a row, then "Apply for production" (Ari, Play Console u/1 in Brave).
- **Prod**: `INIS_SERVER_IMAGE` on Web pins the server (it also serves `/play`); bump it after each tag
  (`.env.pre-inis-vX` backups). Site copy: `project:inis` via `~/.cache/inis-site/publish-inis*.mjs`.
- **Seasons of Inis**: labelled experimental in the new-game screen. Two 5th-player cards provisional, two
  unknown; Gates of Tír na nÓg not modelled. `origin/claude/finish-project` (497823d, season wheel/harbours/
  sea travel) must NOT be cherry-picked: built on the removed reaction framework (`ReactionState`,
  `GameEngine.Reactions.cs`), conflicts across EffectRegistry/GameEngine, and its festival/season effects are
  invented (the Season reference card text was never sourced). Porting = rewrite on `ReactionWindow` + `HexGrid`
  once the Season card and the 6 new territories' effects are sourced; plus web tiles, harbour/island drawing,
  season wheel, festival and sea-move UI.
- **v2.0.4** (release run 52231660419 green; prod server v2.0.4, `.env.pre-inis-v2.0.4`): hand-fan fix 6ec8132
  (portrait phones: big hands overflowed, leftmost cards unreachable) + UI test taps where a card is on top
  (cc76a62). Verified on prod: /api/health 200, portrait UI game and online game passed. TestFlight 2000199-2000499 all beta APPROVED;
  the public link serves 2000499 (2.0.4).
- **v2.0.5** (cb06999, release run 52432593255 green; prod server v2.0.5, `.env.pre-inis-v2.0.5`): a game's log
  opens with "Draft round N" when it starts mid-draft (new game, rejoin), closing the round-1 gap. Verified on prod:
  health 200, new game shows "Draft round 1: each player keeps 1 card", online game passed (486 actions).
  TestFlight 2000599 in the public group, beta review queued. App Store stays on the 2.0.4 review; send 2.0.5 after.
- **Play (checked 2026-12-28 via the API, service account `inis-play-release`, key in Proton Pass "INIS Online
  Play service account (JSON key)" and repo secret `PLAY_SERVICE_ACCOUNT_JSON`)**: app exists; internal and alpha
  both v2.0.4 (2000499, internal moved up from 1.2.0 today); production empty. The Dec 10 "Blocked / for Ari"
  section is resolved (Chromium on AriPC works: the Playwright prod games run on it).
- **ASC scripts**: `tools/asc_version.py` (status/create/submit an App Store version) and `tools/asc_testflight.py`
  (newest build → public group + beta review). A 3-hourly watcher in the builder session checks 2.0.4's review. `WHATS_NEW=... tools/asc_version.py create X && ... submit X`.
- Everything below is history, newest first; where it disagrees with this block, this block wins.

## 2026-12-27 evening (Claude Code): v2.0.3 to the App Store, Seasons labelled experimental

- 9a742b1: the new-game toggle reads "Seasons of Inis cards and a fifth clan (experimental)" with a note on what is
  provisional or missing (docs/rules.md says so too). Researched card effects from 2026-12-24 never confirmed the
  two missing cards, so the option stays experimental rather than getting guessed effects.
- **v2.0.3** tagged (release run 52220168037); prod server on v2.0.3 (`.env.pre-inis-v2.0.3`), /api/health 200,
  /play bundle carries the label. iOS build 2000399 VALID.
- **App Store 2.0.3** created via the ASC API (build 2000399, What's New set, AFTER_APPROVAL) and submitted:
  review submission 633728a5, WAITING_FOR_REVIEW. 2.0.2 was never sent to the App Store; 2.0.3 contains it.
- TestFlight: 2000299 (2.0.2) and 2000399 (2.0.3) in "INIS beta (public link)", both WAITING_FOR_REVIEW.
- Seasons branch assessment recorded in Current state; `brand-icons` branch deleted (PR #2 closed, files gone).

## 2026-12-27 (Claude Code): v2.0.2 (draft in the game log) released and deployed

- **Draft log** (b9b17c9): the engine emits `DraftRound`, `DraftKept` (card redacted for everyone but the picker in
  `PlayerView.RedactEvent`), `DraftPassed` (count + recipient only) and `DraftEnded`; `web/src/game/text.ts` renders
  them. Round 1 of a new game has no header line (that draft starts during game creation, before any client
  listens). Tests: Inis.Core 106/106, INISServer 9/9.
- **v2.0.2** release run 52194859302 green: GitHub release (9 assets), Play alpha upload, TestFlight build 2000299
  VALID, added to "INIS beta (public link)" and submitted for beta review (WAITING_FOR_REVIEW).
- **Prod server v2.0.2** on Web (`.env.pre-inis-v2.0.2` backup; roll back by restoring it and
  `docker compose up -d inis-server`). Verified: /api/health 200, the /play bundle has the draft lines,
  `web/tests/play-online.mjs` full online game on prod: 318 actions, no errors.
- Store state audited: App Store 2.0.1 READY_FOR_SALE (not resubmitted for 2.0.2; the change is small, ship it with
  the next App Store version); TestFlight 2000199 beta APPROVED; Play alpha 2.0.1 → 2.0.2; Play production empty
  (needs 12+ testers for 14 days, Ari); Play internal still 1.2.0 (unused).
- aricummings.com main run 52063277734 (port clash) re-run.

## 2026-12-26 (Claude Code): App Store 2.0.1 live, site switched

- **INIS Online 2.0.1 is live on the App Store** since 2026-12-25: https://apps.apple.com/app/id6783459844
  (iTunes lookup answers for the id).
- **Site**: live `project:inis` document republished through the admin API (`~/.cache/inis-site/publish-inis-appstore.mjs`;
  `admin.env` there had stale credentials, refreshed from the vault item `admin.aricummings.com`). The CMS caps
  `status` at 100 characters. Front page now has the App Store link, iPhone platform "Released · App Store", FAQ and
  action text updated. Code: aricummings.com d8f88bd / **v0.2.33** (tenant `content.json` + API seed, downloads page
  "Get it on the App Store" button, Test it page iOS section points to the App Store; TestFlight wording gone).
- **PR #2** (Godot adaptive icon layers) reviewed and closed as superseded: its files were removed with the Godot
  client. The current launcher icons are in `web/android/app/src/main/res/`; the circle-mask clipping check was not
  redone for them.
- **v0.2.33 live** 2026-12-27 06:35 UTC. The first tag build failed 10 xUnit tests on port clashes ("Not enough free
  ports in 8100-8109": the main and tag runs tested on the same runner VM at once); the failed job was re-run, then
  went green (tests 05:53, images + smoke + updater test + push 06:26), and the updater installed it. curl: `/` 3×,
  `/download` 2×, `/test` 2× `apps.apple.com/app/id6783459844`, 0× TestFlight on all three.
- TestFlight public link still works for betas; nothing on the site links it.

## 2026-12-23 (Claude Code): App Store 2.0.1 resubmitted

- **App Store 2.0.1 is WAITING_FOR_REVIEW** (submission 45b2120e, resubmitted 2026-12-24 02:01 UTC). Replied to
  the 2.1 request in Resolution Center with the answers + `packaging/appstore/review-recording.mp4` (81 s,
  recorded on the iOS 26.5 iPhone 17 Pro **simulator**, labelled as such, offering a device recording if Apple
  insists). If Apple rejects it for not being a physical-device recording, Ari records the same flow on his
  iPhone from TestFlight.
- The blocker after the rename was a **new required "Header" product-page asset** (5244×2950 or 3840×1646):
  `packaging/appstore/header-5244x2950.png` uploaded on the version page, then "Update Review" made the item
  Ready for Review. The ASC API only said "Version is not ready to be submitted yet".
- Recording: `.github/workflows/ios-review-video.yml` (dispatch) builds a `VITE_DEMO=1` app (in-app autopilot,
  `web/src/demo/autopilot.ts`: register → 2-seat online game with a computer seat → moves → delete account) and
  records it with `simctl io recordVideo` (it drops the final frame; append `last-frame.png`).
- TestFlight 2.0.1 added to the public group, beta review WAITING_FOR_REVIEW.
- **After Apple approves** (version is AFTER_APPROVAL, it goes live by itself): switch the site's iPhone copy from
  TestFlight to the App Store link (`project:inis` via `~/.cache/inis-site/publish-inis.mjs`-style admin API
  script + `apps/projects-web/src/tenants/inis/content.json`/seed + `downloads.ts` ios note, site release).
  Checked 2026-12-24 03:50 UTC: still WAITING_FOR_REVIEW; Play listing update approved and live; all endpoints 200.
- DivoMax3 (shared Lackner Mac): its Xcode 26.5 has an outdated CoreSimulator (needs an admin component install)
  and only the iOS 18.5 runtime, so it can't build for the simulator; nothing left on it (`~/Repos/inis` removed).
- App Compliance shows China-only items (Security Assessment, AIGC); China mainland isn't in availability.

## 2026-12-13 later (Claude Code): v2.0.0 / v2.0.1 shipped, /play live, Godot retired

- **v2.0.0** (new client on mobile) and **v2.0.1** (desktop via Tauri too) released, all CI green:
  Play alpha committed both; TestFlight builds 2000099 + 2000199 VALID, 2.0.0 sent to the public group
  (beta review WAITING_FOR_REVIEW). macOS DMG signed + notarized (Accepted).
- **Prod server v2.0.1** (`.env.pre-inis-v2.0.1` backup on Web). The image also serves the web client at
  **https://inis.aricummings.com/play/** (NPM host 67 gained a `/play` location → 10.83.6.10:8188; backup of
  the old locations in `~/.cache/inis-site/npm-host67-locations.backup.json`). Verified with full local and
  online UI games on prod.
- **Site**: `project:inis` copy published (browser play first, LAN gone), download rules updated
  (AppImage tar.gz, .deb, no iOS file), aricummings.com **v0.2.8** tagged.
- **Play listing**: new screenshots + text without LAN **submitted for review** (Publishing overview). The
  service account has no listing permission; listing edits go through the console in Ari's Brave (u/1).
- **App Store**: version renamed **1.2.3 → 2.0.1**, build 2.0.1 attached, new screenshots (iPhone 6.9"
  + iPad 13"), description/promo/keywords without LAN, review notes rewritten for the new UI. Still
  REJECTED-state waiting on **Ari's iPhone screen recording** of the v2 app; then reply in Resolution
  Center and resubmit.
- **Godot client removed** from the repo (history keeps it); README/docs rewritten.
- Store screenshot script: `/tmp/storeshots.mjs`-style (Playwright at 956×440@3, 1376×1032@2, 960×540@2).

## 2026-12-13 (Claude Code): client rebuild in web/ (Ari: "redo everything you see")

Plan: `docs/rebuild-plan.md`. The Godot client looked like a desktop panel on a phone; it is being
replaced by a web client. Engine (`Inis.Core`), AI, server, protocol, store ids and signing stay.

- **Engine on WebAssembly**: `Inis.Wasm` (.NET browser-wasm, `[JSExport]` JSON API, partial trimming +
  `JsonSerializerIsReflectionEnabledByDefault`). `web/scripts/build-engine.sh` publishes it to
  `web/public/engine` (gitignored, ~5 MB raw, 1.6 MB brotli; .gz/.br dropped so Android accepts the assets).
- **web/**: Vite + React 19 + TS + motion. Direction "illuminated manuscript at night": night-sea ground,
  parchment cards, violet only for interactive things, gold for honours, Alegreya SC + Alegreya Sans.
  16 hand-drawn SVG territories (`src/art/territories.tsx`), island board with pinch/wheel zoom
  (`ui/Board.tsx`), title, new game, game table (players bar, hand fan, prompt panel, draft picker,
  clash tray, log, game over), online (sign in/register, lobby with live seats + invite code, WS games,
  account deletion), How to play, save/continue local games, original SFX + mute.
- **Tests**: `web/tests/play-local.mjs` plays full games through the UI (CI: 3 viewport sizes);
  `web/tests/play-online.mjs` = 2 browsers + 2 AI on a real server, deletes its accounts (passed on prod).
- **Mobile**: Capacitor 9 (`web/android`, `web/ios`), same id `com.aricummings.inisonline`. Verified on an
  Android emulator (engine runs in the WebView). CLI needs Node 24: run `bun x --bun cap …` locally.
  Icons/splash from `~/nullsector-brand/logos/inis` via `@capacitor/assets` (`web/assets/`).
- **Release CI**: Android/iOS jobs now build the web client (gradle reads `INIS_VERSION[_CODE]` +
  `INIS_KEYSTORE*`; iOS archives `web/ios/App` with the existing dist cert/profile and uploads with the
  ASC key). Desktop installers are still the Godot ones until the Tauri step. **v2.0.0 will be the first
  release of the new client** (versionCode 2000099 > 1020599).
- Not done yet: Tauri desktop, `/play` on the site, LAN (dropped for now), App Store resubmission
  (still needs Ari's iPhone recording; record it on v2.0.0).

## History before the web client (superseded where it mentions Godot, LAN, 1.x builds)

## 2026-12-12 (Claude Code): card rules pass, hex island, v1.2.5; App Store 2.1 rejection

- **App Store 1.2.3 was REJECTED (2.1 Information Needed)**, not a bug: Apple wants a screen recording
  from a physical device (launch, register, login, play, delete account) plus answers 1–7. Answers are
  in the version's App Review notes (ASC API, `appStoreReviewDetails/73dd3549-…`). **Waiting on Ari's
  iPhone recording** (asked via Aetheris). Then: reply in Resolution Center (Brave, live desktop; ASC
  login = Pass Shared "Apple Developer", needs `PROTON_PASS_AGENT_REASON`), attach the video, attach build
  1.2.5 (rename the version 1.2.3 → 1.2.5 first; the build's short version must match) and resubmit.
- **Rules**: researched the real card list (rulebook + designer-approved card clarifications). The base deck
  had two invented cards (Coalition, The King and the Land), Emissaries/Raid were filed under the expansion,
  and many effects were no-ops; human Conquest/Migration/Emissaries/Scouts did nothing (no source
  territory was sent). Now: every Season effect, one-tap targeting (engine fills choices), Triskel windows
  (`PendingKind.Reaction`, `GameEngine.Cards.cs`), clash Triskels, attack defences, Mountains tile effect,
  no-clans rule. Details and simplifications in `docs/rules.md`. Gates of Tír na nÓg tile effect and two of
  the four Seasons 5th-player cards are unconfirmed (5p Seasons deck topped up with base cards).
- **Board**: tiles have axial hex positions (`HexGrid`), adjacency = touching hexes, the client draws the
  real island; Exploration draws a random tile. Old saved games fall back to the ring.
- **Chat** relay disabled server-side (no moderation; App Store 1.2). AI private draws redacted in local logs.
- **Site**: `project:inis` published live with the TestFlight beta (admin API); `/test` iPhone section in
  aricummings.com v0.2.3 (tagged); INIS DB backup timer files committed there (already installed on Web).
- Local AriPC: aspnet-runtime + dotnet-runtime-8.0 installed, so `dotnet test Inis.slnx` runs locally (103 + 9).
- Client playtested (virtual KWin session, OpenGL driver: `godot --path game --rendering-driver opengl3`).
- **v1.2.5 released** (all jobs green): Play alpha committed; iOS build 1.2.5 VALID, added to the public
  TestFlight group, beta review WAITING_FOR_REVIEW. **Prod server on v1.2.5** (`.env` backup
  `.env.pre-inis-v1.2.5` on Web). Soak test `~/.cache/inis-work/mp_soak.py <api-base> <seed>` (2 scripted
  humans + 2 AI over WS, deletes its accounts): clean locally (4 games) and on prod.
- Ari DM'd (via Aetheris): closed beta genuinely playable.

## 2026-12-11 00:00 (Claude Code): closed-beta pass, TestFlight public link, v1.2.4

- **Multiplayer verified on production**: scripted 2 accounts + AI over `wss://…/api/ws/game` to
  GameOver (no errors); client register → lobby (invite code, live seat push, AI seats) → game with a
  remote second player; scripted 2-human + 2-AI game with no missing TurnPrompts. Test accounts deleted,
  except one stray `joiner_d97685` (password lost when its script was killed; harmless).
- **Client fixes (v1.2.4)**: the online lobby was unusable (seat labels one glyph per line); the
  board never showed explored territories (tiles built once); camera fits the island; territory names;
  card rules text + tooltips; draft-round guidance; tap-a-territory hint; readable action log;
  "Sending your move…" state; the selected-target row no longer breaks the action bar.
- **Server**: Epic Tale draws are redacted for other players (`PlayerView.RedactEvent`, server + LAN).
  Prod needs `INIS_SERVER_IMAGE` → v1.2.4 on Web (done in this pass if noted below).
- **TestFlight public link** `https://testflight.apple.com/join/QeVQYKF5` (external group "INIS beta
  (public link)", build 1.2.3, beta review WAITING_FOR_REVIEW). New builds must be added to that
  group and submitted for beta review (ASC API: `betaGroups/{id}/relationships/builds`,
  `betaAppReviewSubmissions`); internal group gets all builds automatically.
- App Store 1.2.3 still WAITING_FOR_REVIEW (left on 1.2.3 so the review isn't restarted).
- Known gaps for later: board is a ring (no adjacency map); cards resolve with engine-chosen details
  beyond the one territory target; the draft writes nothing to the online log.

## 2026-12-10 23:30 (Claude Code): Play closed test approved

- Google **approved** the closed track "alpha": 1.2.0 is available to the "INIS testers" list.
- 1.2.3 (code 1020399), uploaded by CI as a draft, was rolled out on alpha via the API (edit committed).
- `PLAY_STATUS=completed`: every `vX.Y.Z` tag now publishes straight to alpha.
- Next for production: 12+ opted-in testers for 14 days (opt-in link
  `https://play.google.com/apps/testing/com.aricummings.inisonline`), then "Apply for production".
- Brave (Ari's profile) has the Play developer account as Google account **u/1**
  (`play.google.com/console/u/1/...`); u/0 is andrew@artistechendeavors.com (no Play account).

## 2026-12-10 23:00 (Claude Code): TestFlight live, App Store review submitted

- **v1.2.3** (iOS 15 min, encryption exempt) uploaded by CI, processed VALID. v1.2.2 was cancelled and
  its tag deleted (built before the iOS 15 fix).
- **TestFlight**: internal group "INIS internal" (all builds): andrew@artistechendeavors.com, ari@aricummings.com.
- **App Store** (app id 6783459844, version 1.2.3, release after approval): **WAITING_FOR_REVIEW**
  since ~23:00 2026-12-10. Done via the ASC API (`tools/asc_api.py`, key R9477ZYG6X): category
  Games > Board + Strategy, subtitle, privacy URL, age rating (all none), description/keywords/promo from
  `packaging/play/README.md`, support/marketing URL, copyright, review contact + demo account
  `storereview`, screenshots `packaging/appstore/` (iPhone 6.9" 2868x1320, iPad 13" 2752x2064, landscape),
  free, 173 territories (**China mainland and Vietnam removed**: they need a game license and blocked
  submission via China-only compliance forms), Game Center disabled on the version (the build has none),
  content rights "no third-party content" (original art; the INIS name is the known review risk, guideline 5.2).
- **App Privacy** published in the web UI (Ari's Brave, live desktop): User ID + Gameplay Content,
  app functionality, linked to identity, no tracking.
- Browser rule (Ari): Apple/Google sign-ins only in his Brave profile; the Firefox/Selenium profiles are
  retired. The screen gets unlocked with `loginctl unlock-session 2` for web steps and locked again after.

## 2026-12-10 night (Claude Code): App Store Connect API key, iOS signing

- Signed in to App Store Connect in Ari's Brave (SMS code; the browser is now **trusted**, so no
  more codes there). From now on everything Apple goes through the **API key** instead.
- **API key** "INIS Online CI" (Team key, App Manager), Key ID `R9477ZYG6X`, issuer
  `e3f301c3-ed01-43e1-ac76-3645c1898d6c`. Secrets `ASC_API_KEY_P8` (base64), `ASC_API_KEY_ID`,
  `ASC_API_KEY_ISSUER_ID`. Local `~/.appstoreconnect/private_keys/AuthKey_R9477ZYG6X.p8`; backup in
  Pass **Personal** "App Store Connect API key - INIS Online CI" (the Shared vault is read-only to the CLI).
- **iOS signing**: the team was at the 3 Distribution-cert limit, and nobody had the private key
  for 3MG443TL7R (the cert behind the old "INIS Online" profile; `APPLE_CERT_P12` is Developer ID only).
  Revoked it, created **Apple Distribution K4726P9AAT** (exp 2027-12-11; key generated here) and
  profile **"INIS Online App Store"** 36J38CYLD7 (uuid ce5a6438-…). Secrets `IOS_DIST_P12`,
  `IOS_DIST_P12_PASSWORD`, `IOS_PROVISIONING_PROFILE`. Local `~/.appstoreconnect/ios-dist/`; backup
  in Pass Personal "INIS Online iOS Apple Distribution cert (p12)". The Enclave cert (3R9NT5HHXT)
  and the unused PN74WRKHA9 were left alone.
- Dry run v1.2.1-rc.1: iOS **ARCHIVE + EXPORT SUCCEEDED**. v1.2.1 upload was refused (deployment target
  iOS 12; Apple wants 13+), so `min_ios_version` is now 15.0 and v1.2.2 carries the first TestFlight build.
  A TestFlight failure only warns (the job stays green): check the iOS log for `UPLOAD SUCCEEDED`.

## 2026-12-10 late (Claude Code): brand, v1.2.0, Google Play

- **Brand**: violet cairn icons from nullsector-brand f778adb on every platform (`game/icon.svg`,
  `game/art/icons/`: Windows .ico, macOS 1024, iOS full-bleed 1024, Android main + adaptive
  fg/bg/monochrome, wired in `export_presets.cfg`). UI chrome (buttons, focus, title) is violet
  `#A77BF3/#C4A8F8`; torc gold/bronze stay as in-game secondary (labels, panel borders, pieces).
- **v1.2.0 released** (CI green). Android code 1020099.
- **Google Play** (developer account ari@arigreenecummings.com, "nullsector", id 6644393870181468111;
  app id 4976170474653825073). Console automation was headless Firefox + Selenium (`~/inis-play-tools`); retired, use Ari's Brave.
  - Internal testing: 1.2.0 rolled out, tester list "List 1" (Ari).
  - Store listing, category Board, contact ari@aricummings.com, and every App content form are done
    (privacy, sign-in details, ads, content rating, target 13+, data safety, gov/financial/health, ad ID).
  - Closed testing "alpha": 178 countries, email list "INIS testers" (Ari; paste approved testers
    there), feedback ari@aricummings.com, release 1.2.0. **Submitted for review 2026-12-10 ~22:00.**
  - Store-review login: INIS account `storereview` (Pass Personal "INIS Online store review account").
  - CI: service account `inis-play-release@inis-online-play.iam.gserviceaccount.com` (GCP project
    `inis-online-play`), invited with release/testing permissions for INIS Online only; key in secret
    `PLAY_SERVICE_ACCOUNT_JSON` and Pass Personal "INIS Online Play service account (JSON key)".
    API access verified. Repo vars: `PLAY_TRACK=alpha`, `PLAY_STATUS=draft`.
  - (done 23:30) after approval: `gh variable set PLAY_STATUS --body completed` (a draft
    app only accepts draft releases through the API; until then each tag leaves a draft on alpha to roll
    out by hand). Production needs 12+ testers opted in for 14 days, then "Apply for production".
- Screenshots in `packaging/play/` are 1920x1080 with the violet UI.
- Local AriPC note: the .NET 8 and ASP.NET runtimes are missing after the system update, so server tests
  don't run locally (CI runs them).

## 2026-12-10 (Claude Code, publishing pass)

### Assessment: done vs claimed (before this pass)

| Claim (README/transfer.md) | Reality found |
|---|---|
| Rules engine, AI, server, tests | **True.** 83 engine tests + server integration tests green; engine plays full AI games. |
| "Godot client done, validated in editor" | **Partly.** It booted only at exactly 1280×720. Any other window size or phone drew every screen off-centre (anchors without offsets), and the in-game HUD wrapped the player list one glyph per line. The board/HUD were unusable on mobile. Fixed in `ad2debf` and checked visually on desktop (1600×900) and an Android emulator. |
| "Release CI/CD done" | **No.** Releases v1.0.0–v1.0.10 shipped a **36 KB empty MSI** (relative WiX `ExportDir` harvested nothing), no Android, no iOS, no checksums. Rewritten (see below). |
| "Cross-platform export: 5 targets" | Presets existed; Android/iOS had never been exported. Android now builds and boots (C# runtime included). |
| Server "deployed at inis.nullsect0r.dev" | Running on the **traccar** LXC (10.83.6.29, compose project `inisserver` in `/root/INISOnline/INISServer`), always "unhealthy": the compose healthcheck called `wget`, which the image doesn't have. |
| Game UX | Plays end to end vs AI, but thin: during the draft there is no hand view and the action log stays empty; the board is small. Needs a playtest/polish pass before a public (production) Play release. |

### What changed

- **Server** (`INISServer`): mounted at `/api` (`UsePathBase`; bare paths still work for old
  clients on inis.nullsect0r.dev), non-root on port 8080, read-only root OK, image
  `HEALTHCHECK` is the binary itself (`dotnet INISServer.dll --healthcheck`). Account
  deletion `POST /auth/account/delete` (password-confirmed; removes user, tokens,
  friendships; anonymises their seats, unfinished games continue with an AI). Tests: 8 green.
- **Lobby push**: `/ws/lobby/{id}` sends the lobby view on connect and on every change (until the
  game starts); the client listens and only polls REST while the socket is down.
- **Client**: default server `https://inis.aricummings.com/api`; layout fixes; mobile renderer
  GL Compatibility (+ GL fallback); Settings → Account → Delete my account.
- **Android**: `tools/android-export.sh <version> <outdir>` → signed APK + AAB. versionCode =
  X·1e6 + Y·1e4 + Z·100 + 99, target SDK 36, arm64 + x86_64, needs JDK **17** (Godot's
  Gradle template refuses 21). Package `com.aricummings.inisonline`. Uses the existing
  repo secrets `ANDROID_KEYSTORE_BASE64/…` (cert "CN=Ari Cummings, O=Artistech Endeavors",
  SHA-256 36ed81dc…). Emulator note: the SwiftShader GPU can't run it; use `-gpu swangle_indirect`.
- **Release CI** (`.github/workflows/release.yml`): one `vX.Y.Z` tag → Linux tar.gz + Flatpak,
  Windows MSI (size-guarded) + zip, macOS DMG (signed + notarized with the existing Developer
  ID secrets), Android APK + AAB, iOS Xcode build (archive/TestFlight only when `IOS_DIST_*` +
  `ASC_API_KEY_*` secrets exist), server image health-checked then pushed to GHCR,
  `SHA256SUMS`, GitHub Release, then the AAB to Play (`PLAY_TRACK` var, default `internal`;
  skipped without `PLAY_SERVICE_ACCOUNT_JSON`). `workflow_dispatch` = dry run (no publish).
- `tools/set-version.py` stamps the version into presets / WiX / metainfo.

### Server move — DONE 2026-12-10

- Web (10.83.6.10) `/opt/aricummings/deploy`: services `inis-server` (image pinned by
  `INIS_SERVER_IMAGE` in `.env`, now `v1.1.1`) and `inis-db` (volume `deploy_inis_pgdata`),
  healthy, read-only, non-root. `.env` has `INIS_POSTGRES_PASSWORD`, `INIS_JWT_SIGNING_KEY`
  (new key: old sign-ins expired), `INIS_BIND=10.83.6.10:8188`.
- The live `compose.yml` is an **interim** (the pre-INIS live file + only the two INIS
  services; backup in `predeploy-inis-*`). The full one from the aricummings.com repo (api health
  probe network `inis-api`, PROJECTS_SITES with inis, updater following INIS_SERVER_IMAGE) goes
  in with the next aricummings.com `v*` tag — coordinated via Jarvis with the site worker.
- NPM (proxy 10.83.6.250): host 67 `inis.aricummings.com` → 8183 (site), custom location
  `/api/` → 10.83.6.10:8188 (websockets via host setting; location only adds timeouts — do NOT
  add proxy_http_version there, it duplicates and breaks `nginx -t` for the whole proxy);
  host 26 `inis.nullsect0r.dev` → 10.83.6.10:8188. LE cert npm-96.
- Data: the one user (`nullsector`) copied over. Old stack on traccar is **stopped**
  (restart=no), volume `inisserver_pgdata` + `/root/inis-backup/*.dump` kept for rollback.
- Verified in prod: `/api/health`, register → lobby → `wss://…/api/ws/lobby/{id}`, account
  deletion (204, then login 401).
- The site itself (`https://inis.aricummings.com/`) 404s until that aricummings.com release.

### Releases

- **v1.1.0, v1.1.1 published** (v1.1.1 = Latest): Linux tar.gz + Flatpak, Windows MSI (57 MB) +
  zip, macOS DMG (Developer ID signed + notarized), Android APK + AAB (release-signed), SHA256SUMS.
  The empty 36 KB MSIs were removed from v1.0.0–v1.0.10.
- Website **https://inis.aricummings.com** live (aricummings.com v0.2.1/v0.2.2, built by this pass,
  released by the site worker; accent later changed to violet #A77BF3 there). Download page reads
  GitHub releases every 30 min.

### iOS / App Store — evaluated

- Feasible: the Godot iOS export + `xcodebuild` of the game **builds** on CI (unsigned).
- Already in secrets: `APPLE_PROVISIONING_PROFILE` = App Store profile "INIS Online" for
  `com.aricummings.inisonline` (expires 2027-06-23), `APPLE_ID` + `APPLE_APP_PASSWORD` (used for
  the TestFlight upload too), `APPLE_TEAM_ID`. `APPLE_CERT_P12` is **Developer ID** (macOS only).
- **Missing: an Apple Distribution certificate** → `IOS_DIST_P12` (base64 .p12) +
  `IOS_DIST_P12_PASSWORD`. It must be the cert the profile was made with (or regenerate the
  profile with a new cert). With it, the next tag archives, signs, attaches the .ipa and uploads to
  TestFlight. Also needed in App Store Connect: the app record (bundle id above), age rating,
  privacy labels (same facts as Play's data safety), screenshots, review notes.

### Blocked / for Ari (RESOLVED, kept as history: app created, key in the repo secret and Proton Pass, tracks live)

- **Play Console (needs Ari or a working browser)**: create the app, grant the existing Play
  service account access, add its JSON key as `PLAY_SERVICE_ACCOUNT_JSON`, upload the first AAB
  to Internal testing by hand, then create closed track `alpha` and `gh variable set PLAY_TRACK
  --body alpha`. Listing kit: `packaging/play/`.
- **Browser automation on AriPC is broken right now**: every Chromium-based browser (Brave,
  Chromium, fresh profiles, headless or not) hangs on any network request, even to localhost;
  curl works. Probably clears with the pending reboot. Play Console app creation needs it.
- **Play service account key**: not in Proton Pass; Lapboard/Enclave keep theirs only as a
  GitHub secret. Needed as `PLAY_SERVICE_ACCOUNT_JSON` in this repo (same service account,
  granted access to the new app, new JSON key).
