# INIS Online — HANDOFF

Newest entry first. `transfer.md` is the older, deeper design handoff (phases, engine
contract, conventions); this file tracks the publishing work and what is really done.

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

### Blocked / for Ari

- **Browser automation on AriPC is broken right now**: every Chromium-based browser (Brave,
  Chromium, fresh profiles, headless or not) hangs on any network request, even to localhost;
  curl works. Probably clears with the pending reboot. Play Console app creation needs it.
- **Play service account key**: not in Proton Pass; Lapboard/Enclave keep theirs only as a
  GitHub secret. Needed as `PLAY_SERVICE_ACCOUNT_JSON` in this repo (same service account,
  granted access to the new app, new JSON key).
