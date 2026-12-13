// Loads the C# rules engine (Inis.Wasm, published to /engine by scripts/build-engine.sh) and
// exposes its JSON API with types. Runs on the main thread: a move costs ~2 ms.
import type { Catalogue, GameEvent, GameState, Move } from "../game/types";

interface Host {
  Create(json: string): number;
  Load(state: string): number;
  Save(game: number): string;
  View(game: number, viewer: string | null): string;
  LegalMoves(game: number): string;
  Apply(game: number, move: string): string;
  AiStep(game: number): string;
  RedactEvents(events: string, viewer: string | null): string;
  Catalogue(): string;
  Dispose(game: number): void;
}

export interface SeatSpec { playerId: string; displayName: string; color: string; isAi: boolean }
export interface NewGameSpec { seed: number; seats: SeatSpec[]; seasons?: boolean; extended?: boolean; /** A saved game to continue (LocalEngine.save()). */ resume?: string }

let hostPromise: Promise<Host> | null = null;

function loadHost(): Promise<Host> {
  hostPromise ??= (async () => {
    const url = `${import.meta.env.BASE_URL}engine/_framework/dotnet.js`;
    // Imported outside Vite's module graph: the engine is a prebuilt static asset in public/.
    const nativeImport = new Function("u", "return import(u)") as (u: string) => Promise<any>;
    const { dotnet } = await nativeImport(new URL(url, location.href).href);
    const { getAssemblyExports, getConfig } = await dotnet.withApplicationArguments().create();
    const exports = await getAssemblyExports(getConfig().mainAssemblyName);
    return exports.Inis.Wasm.EngineHost as Host;
  })();
  return hostPromise;
}

export class EngineError extends Error {}

/** One local game on the engine. */
export class LocalEngine {
  private host: Host;
  private id: number;
  private constructor(host: Host, id: number) { this.host = host; this.id = id; }

  static async create(spec: NewGameSpec): Promise<LocalEngine> {
    const host = await loadHost();
    if (spec.resume) return new LocalEngine(host, host.Load(spec.resume));
    const { resume: _r, ...fresh } = spec;
    return new LocalEngine(host, host.Create(JSON.stringify({ seasons: false, extended: false, ...fresh })));
  }

  static async load(state: string): Promise<LocalEngine> {
    const host = await loadHost();
    return new LocalEngine(host, host.Load(state));
  }

  save(): string { return this.host.Save(this.id); }
  view(viewer: string | null): GameState { return JSON.parse(this.host.View(this.id, viewer)); }
  legalMoves(): Move[] { return JSON.parse(this.host.LegalMoves(this.id)); }

  apply(move: Move): GameEvent[] {
    const out = JSON.parse(this.host.Apply(this.id, JSON.stringify(move)));
    if (!Array.isArray(out)) throw new EngineError(out.error ?? "Illegal move");
    return out;
  }

  aiStep(): { move: Move; events: GameEvent[] } { return JSON.parse(this.host.AiStep(this.id)); }

  redact(events: GameEvent[], viewer: string | null): GameEvent[] {
    return JSON.parse(this.host.RedactEvents(JSON.stringify(events), viewer));
  }

  dispose() { this.host.Dispose(this.id); }
}

let catalogue: Catalogue | null = null;
export async function loadCatalogue(): Promise<Catalogue> {
  if (catalogue) return catalogue;
  const host = await loadHost();
  catalogue = JSON.parse(host.Catalogue()) as Catalogue;
  return catalogue;
}
