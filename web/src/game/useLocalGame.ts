// Drives a local game (vs AI / hotseat) on the WebAssembly engine.
import { useCallback, useEffect, useRef, useState } from "react";
import { LocalEngine, type NewGameSpec } from "../engine/engine";
import { openingDraftLine } from "./text";
import type { GameEvent, GameState, Move } from "./types";

export interface GameView {
  state: GameState;
  legal: Move[];
  /** The seat the screen belongs to right now (the human; in hotseat, whoever must act). */
  viewer: string;
  /** Can the person holding the device act now? */
  myTurn: boolean;
  events: { id: number; e: GameEvent }[];
  error: string | null;
  /** Several people share this device (hide hands between turns). */
  hotseat?: boolean;
  submit: (m: Move) => void;
}

const AI_DELAY = 550;
/** Automated UI tests set window.__fast to skip the pacing. */
const aiDelay = () => ((window as unknown as { __fast?: boolean }).__fast ? 15 : AI_DELAY);

const SAVE_KEY = "inis.localGame";

/** The saved local game, if any, ready to pass to useLocalGame. */
export function savedGame(): NewGameSpec | null {
  try {
    const raw = localStorage.getItem(SAVE_KEY);
    if (!raw) return null;
    const { spec, state } = JSON.parse(raw);
    return { ...spec, resume: state };
  } catch { return null; }
}
export function forgetSavedGame() { localStorage.removeItem(SAVE_KEY); }

export function useLocalGame(spec: NewGameSpec | null): GameView | null {
  const engine = useRef<LocalEngine | null>(null);
  const [tick, setTick] = useState(0);
  const [error, setError] = useState<string | null>(null);
  const log = useRef<{ id: number; e: GameEvent }[]>([]);
  const nextId = useRef(1);
  const humans = spec?.seats.filter((s) => !s.isAi).map((s) => s.playerId) ?? [];
  const solo = humans.length === 1 ? humans[0] : null;

  const record = useCallback((evs: GameEvent[]) => {
    const eng = engine.current!;
    for (const e of eng.redact(evs, solo)) log.current.push({ id: nextId.current++, e });
    if (log.current.length > 300) log.current.splice(0, log.current.length - 300);
  }, [solo]);

  useEffect(() => {
    if (!spec) return;
    let dead = false;
    LocalEngine.create(spec).then((e) => {
      if (dead) { e.dispose(); return; }
      engine.current = e;
      const opening = openingDraftLine(e.view(null));
      if (opening) log.current.push({ id: nextId.current++, e: opening });
      setTick((t) => t + 1);
    });
    return () => { dead = true; engine.current?.dispose(); engine.current = null; log.current = []; };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [spec]);

  // AI seats play on their own, paced so people can follow.
  const pub0 = engine.current?.view(null);
  const pendingId = pub0 && pub0.Phase !== "GameOver" && pub0.Pending?.Kind !== "GameOver" ? pub0.Pending?.PlayerId : undefined;
  const aiToMove = !!pendingId && spec?.seats.find((s) => s.playerId === pendingId)?.isAi;
  useEffect(() => {
    if (!aiToMove) return;
    const h = setTimeout(() => {
      const eng = engine.current;
      if (!eng) return;
      try { record(eng.aiStep().events); } catch (x) { setError(String(x)); }
      setTick((t) => t + 1);
    }, aiDelay());
    return () => clearTimeout(h);
  }, [aiToMove, tick, record]);

  const submit = useCallback((m: Move) => {
    const eng = engine.current;
    if (!eng) return;
    try { record(eng.apply(m)); setError(null); } catch (x) { setError(x instanceof Error ? x.message : String(x)); }
    setTick((t) => t + 1);
  }, [record]);

  // Keep the game across app restarts (phones kill background apps).
  useEffect(() => {
    const eng = engine.current;
    if (!eng || !spec) return;
    const pub = eng.view(null);
    if (pub.Phase === "GameOver") localStorage.removeItem(SAVE_KEY);
    else localStorage.setItem(SAVE_KEY, JSON.stringify({ spec: { ...spec, resume: undefined }, state: eng.save() }));
  }, [tick, spec]);

  if (!engine.current || !spec) return null;
  const pub = engine.current.view(null);
  const actor = pub.Pending?.PlayerId;
  const actorIsHuman = !!actor && humans.includes(actor);
  const viewer = solo ?? (actorIsHuman ? actor! : humans[0]);
  const state = engine.current.view(viewer);
  return {
    state,
    legal: actorIsHuman ? engine.current.legalMoves() : [],
    viewer,
    myTurn: actorIsHuman,
    events: log.current,
    error,
    submit,
    hotseat: humans.length > 1,
  };
}
