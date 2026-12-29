// An online game over the server's WebSocket, exposed with the same shape as a local game.
import { useCallback, useEffect, useRef, useState } from "react";
import { wsToken, wsUrl } from "./api";
import { openingDraftLine } from "../game/text";
import type { GameView } from "../game/useLocalGame";
import type { GameEvent, GameState, Move } from "../game/types";

type Status = "connecting" | "open" | "reconnecting" | "closed";

export function useOnlineGame(gameId: string | null): (GameView & { status: Status }) | null {
  const [state, setState] = useState<GameState | null>(null);
  const [legal, setLegal] = useState<Move[]>([]);
  const [me, setMe] = useState<string | null>(null);
  const [status, setStatus] = useState<Status>("connecting");
  const [error, setError] = useState<string | null>(null);
  const [, setTick] = useState(0);
  const events = useRef<{ id: number; e: GameEvent }[]>([]);
  const nextId = useRef(1);
  const ws = useRef<WebSocket | null>(null);
  const meRef = useRef<string | null>(null);

  useEffect(() => {
    if (!gameId) return;
    let stopped = false, attempt = 0, timer: ReturnType<typeof setTimeout> | undefined;
    const connect = async () => {
      let token: string;
      try { token = await wsToken(); } catch (x) { setError(String(x)); setStatus("closed"); return; }
      const sock = new WebSocket(wsUrl(`/ws/game/${gameId}`, token));
      ws.current = sock;
      sock.onopen = () => { attempt = 0; setStatus("open"); };
      sock.onmessage = (msg) => {
        const env = JSON.parse(msg.data);
        const p = env.payload ?? {};
        switch (env.type) {
          case "Hello": meRef.current = p.playerId; setMe(p.playerId); break;
          case "StateSync": {
            const opening = events.current.length ? null : openingDraftLine(p as GameState);
            if (opening) events.current.push({ id: nextId.current++, e: opening });
            setState(p as GameState);
            break;
          }
          case "TurnPrompt": setLegal(p.playerId === meRef.current ? (p.legalMoves as Move[]) : []); break;
          case "Event":
            events.current.push({ id: nextId.current++, e: p as GameEvent });
            if (events.current.length > 300) events.current.splice(0, events.current.length - 300);
            setTick((t) => t + 1);
            break;
          case "Error": setError(p.message ?? "The server refused that move."); break;
        }
      };
      sock.onclose = () => {
        if (stopped) return;
        setStatus("reconnecting");
        timer = setTimeout(connect, Math.min(10_000, 500 * 2 ** attempt++));
      };
    };
    connect();
    return () => { stopped = true; clearTimeout(timer); ws.current?.close(); ws.current = null; setStatus("closed"); };
  }, [gameId]);

  const submit = useCallback((m: Move) => {
    setError(null);
    setLegal([]); // wait for the server's next prompt
    ws.current?.send(JSON.stringify({ v: 1, type: "Intent", payload: m }));
  }, []);

  if (!gameId || !state || !me) return null;
  return {
    state, legal, viewer: me, myTurn: legal.length > 0 && state.Pending?.PlayerId === me,
    events: events.current, error, submit, status,
  };
}
