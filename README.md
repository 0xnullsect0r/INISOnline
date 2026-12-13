# INIS Online

A digital adaptation of **INIS** (Christian Martinez, Matagot, 2016), the Celtic card-drafting and
area-control board game, for the browser, iPhone/iPad, Android, Windows, macOS and Linux, with an
online multiplayer server.

> This is a fan project. It uses **original artwork** (not Matagot's) and rules text written in its
> own words. INIS is © Matagot / Christian Martinez. This project is not affiliated with or endorsed
> by Matagot.

## Play

- **Browser:** [inis.aricummings.com/play](https://inis.aricummings.com/play/)
- **Downloads and beta sign-up:** [inis.aricummings.com](https://inis.aricummings.com)
  (Windows, macOS, Linux, Android; iPhone/iPad through TestFlight)
- Online server: `https://inis.aricummings.com/api`

Current state and history: [`HANDOFF.md`](HANDOFF.md). The client rebuild plan:
[`docs/rebuild-plan.md`](docs/rebuild-plan.md).

## How it fits together

```
INISOnline/
  Inis.Core/         # the rules engine (.NET): one implementation of the rules, used everywhere
  Inis.Core.Tests/   # engine tests (rules, cards, Triskel windows, AI soak games)
  Inis.Wasm/         # the engine compiled to WebAssembly with a small JSON API, for the client
  INISServer/        # ASP.NET Core server: accounts, lobbies, authoritative online games; also serves /play
  INISServer.Tests/
  web/               # the client: React + TypeScript (Vite), SVG island and cards
    android/ ios/    #   Capacitor projects (iOS / Android apps)
    src-tauri/       #   Tauri desktop app (Windows / macOS / Linux)
  docs/              # rules transcription, protocol, build notes, rebuild plan
  packaging/         # store listing kits (Google Play, App Store screenshots)
  tools/             # App Store Connect API helper, audio generator
```

Offline games (against the AI, or several people on one device) run the engine inside the client
via WebAssembly; online games run it on the server and stream each player's redacted view over a
WebSocket. Same engine, same rules.

## Building

Needs the **.NET 10 SDK** and **Bun** (plus the Android SDK / Xcode / Rust for the native shells).

```bash
dotnet test Inis.slnx                 # engine + server tests

cd web
bun install
bun run build                         # engine → wasm (public/engine), typecheck, bundle → dist/
bun run dev                           # dev server at http://localhost:5173
node tests/play-local.mjs http://localhost:5173/   # plays a whole game through the UI

bun x --bun cap sync android          # then ./gradlew assembleDebug in web/android
bun x tauri build                     # desktop installers
```

Releases are tag-driven (`vX.Y.Z`): see `.github/workflows/release.yml` and [`docs/build.md`](docs/build.md).

## License

Code is released under the repository [LICENSE](LICENSE). Audio and art credits:
[`docs/credits.md`](docs/credits.md).
