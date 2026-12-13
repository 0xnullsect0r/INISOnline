# Building and releasing

## Engine and server
```bash
dotnet build Inis.slnx
dotnet test Inis.slnx
dotnet run --project INISServer        # needs ConnectionStrings__Postgres and JWT_SIGNING_KEY
docker build -f INISServer/Dockerfile .   # server image; also builds the web client into /play
```

## Web client (`web/`)
- `scripts/build-engine.sh` publishes `Inis.Wasm` into `public/engine/` (gitignored).
- `bun run build` = engine + typecheck + Vite bundle into `dist/`; `bun run build:web` skips the engine.
- `VITE_BASE=/play/` builds the copy the server serves at `/play`.
- UI tests: `node tests/play-local.mjs <url> <w> <h>` (full game vs AI) and
  `node tests/play-online.mjs <appUrl> <serverApi>` (two players online; deletes its accounts).

## Mobile (Capacitor 9, `web/android`, `web/ios`)
- The CLI needs Node 24; locally run `bun x --bun cap sync android|ios`.
- App id `com.aricummings.inisonline` (same listings as before). Icons/splash: `web/assets/` +
  `bun x --bun @capacitor/assets generate`.
- Android release signing comes from `INIS_KEYSTORE*` env vars (CI maps the repo secrets);
  `INIS_VERSION` / `INIS_VERSION_CODE` set the version (code = X·1e6 + Y·1e4 + Z·100 + 99).
- iOS: CI patches manual signing onto the App target only (Swift packages refuse profiles), archives,
  exports and uploads to TestFlight with the App Store Connect API key.

## Desktop (Tauri 2, `web/src-tauri`)
`bun x tauri build` → MSI (Windows), DMG (macOS, signed + notarized in CI with the Developer ID
secrets), AppImage + deb (Linux).

## Releases
Push `vX.Y.Z`: CI builds every platform, publishes the GitHub Release (+ SHA256SUMS), uploads the AAB
to Google Play (`PLAY_TRACK`, `PLAY_STATUS` variables) and the iOS build to TestFlight, and pushes the
server image to GHCR. A `workflow_dispatch` run with a version is a dry run (nothing published).
Deploy the server by setting `INIS_SERVER_IMAGE` on Web (see HANDOFF).
