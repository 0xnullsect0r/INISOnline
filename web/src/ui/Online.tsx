// Online: sign in / register, then create or join a game, then the lobby until it starts.
import { useEffect, useState } from "react";
import { ApiError, deleteAccount, lobbies, session, signIn, signOut, wsToken, wsUrl, type Lobby } from "../net/api";
import "./online.css";

export function Online({ onBack, onGame }: { onBack: () => void; onGame: (gameId: string) => void }) {
  const [user, setUser] = useState(session()?.username ?? null);
  const [lobby, setLobby] = useState<Lobby | null>(null);

  if (!user) return <SignIn onBack={onBack} onDone={setUser} />;
  if (lobby) return <LobbyView lobby={lobby} onLeave={() => setLobby(null)} onStart={onGame} />;
  return <Hub user={user} onBack={onBack} onLobby={setLobby} onSignOut={() => { signOut(); setUser(null); }} />;
}

function useBusy() {
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const run = async (f: () => Promise<void>) => {
    setBusy(true); setError(null);
    try { await f(); } catch (x) { console.log("AUTOPILOT action failed", String(x)); setError(x instanceof ApiError || x instanceof Error ? x.message : String(x)); }
    finally { setBusy(false); }
  };
  return { busy, error, run, setError };
}

function SignIn({ onBack, onDone }: { onBack: () => void; onDone: (u: string) => void }) {
  const [mode, setMode] = useState<"login" | "register">("login");
  const [name, setName] = useState("");
  const [pw, setPw] = useState("");
  const { busy, error, run } = useBusy();
  const submit = (e: React.FormEvent) => {
    e.preventDefault();
    run(async () => { const s = await signIn(mode, name.trim(), pw); onDone(s.username); });
  };
  return (
    <div className="online">
      <header><button className="btn btn-quiet" onClick={onBack}>‹ Back</button><h1 className="display">Play online</h1></header>
      <form className="signin" onSubmit={submit}>
        <div className="seg">
          <button type="button" className={`btn${mode === "login" ? " btn-primary" : ""}`} onClick={() => setMode("login")}>Sign in</button>
          <button type="button" className={`btn${mode === "register" ? " btn-primary" : ""}`} onClick={() => setMode("register")}>New account</button>
        </div>
        <label>Name<input value={name} onChange={(e) => setName(e.target.value)} autoComplete="username" autoCapitalize="off" required minLength={3} maxLength={24} /></label>
        <label>Password<input type="password" value={pw} onChange={(e) => setPw(e.target.value)} autoComplete={mode === "login" ? "current-password" : "new-password"} required minLength={8} /></label>
        {error && <p className="error">{error}</p>}
        <button className="btn btn-primary" disabled={busy}>{mode === "login" ? "Sign in" : "Create account"}</button>
        <p className="note">An account only stores your name and a hashed password. You can delete it at any time.</p>
      </form>
    </div>
  );
}

function Hub({ user, onBack, onLobby, onSignOut }: { user: string; onBack: () => void; onLobby: (l: Lobby) => void; onSignOut: () => void }) {
  const [code, setCode] = useState("");
  const [players, setPlayers] = useState(4);
  const [deleting, setDeleting] = useState(false);
  const [pw, setPw] = useState("");
  const { busy, error, run } = useBusy();
  return (
    <div className="online">
      <header><button className="btn btn-quiet" onClick={onBack}>‹ Back</button><h1 className="display">Play online</h1>
        <span className="me">Signed in as <b>{user}</b></span></header>
      <div className="hub">
        <section>
          <span className="eyebrow">New game</span>
          <div className="seg">{[2, 3, 4].map((k) => <button key={k} className={`btn${k === players ? " btn-primary" : ""}`} onClick={() => setPlayers(k)}>{k}</button>)}</div>
          <button className="btn btn-primary" disabled={busy} onClick={() => run(async () => onLobby(await lobbies.create(players)))}>Create a game</button>
          <p className="note">You get an invite code to share. Empty seats can be computer players.</p>
        </section>
        <section>
          <span className="eyebrow">Join a game</span>
          <form className="row" onSubmit={(e) => { e.preventDefault(); run(async () => onLobby(await lobbies.joinByCode(code))); }}>
            <input className="code" placeholder="Invite code" value={code} onChange={(e) => setCode(e.target.value)} autoCapitalize="characters" required />
            <button className="btn" disabled={busy}>Join</button>
          </form>
        </section>
      </div>
      {error && <p className="error">{error}</p>}
      <footer className="account">
        <button className="btn btn-quiet" onClick={onSignOut}>Sign out</button>
        {!deleting ? <button className="btn btn-quiet danger" onClick={() => setDeleting(true)}>Delete my account</button> : (
          <form className="row" onSubmit={(e) => { e.preventDefault(); run(async () => { await deleteAccount(pw); onSignOut(); }); }}>
            <input type="password" placeholder="Your password" value={pw} onChange={(e) => setPw(e.target.value)} required />
            <button className="btn danger" disabled={busy}>Delete for good</button>
            <button type="button" className="btn btn-quiet" onClick={() => setDeleting(false)}>Cancel</button>
          </form>
        )}
      </footer>
    </div>
  );
}

const SEAT_COLORS = ["Red", "Blue", "Green", "Yellow", "White"];

function LobbyView({ lobby: initial, onLeave, onStart }: { lobby: Lobby; onLeave: () => void; onStart: (gameId: string) => void }) {
  const [lobby, setLobby] = useState(initial);
  const { busy, error, run } = useBusy();

  // Live seat updates over the lobby socket; falls back to polling if it drops.
  useEffect(() => {
    let sock: WebSocket | null = null, poll: ReturnType<typeof setInterval> | undefined, stopped = false;
    wsToken().then((t) => {
      if (stopped) return;
      sock = new WebSocket(wsUrl(`/ws/lobby/${initial.id}`, t));
      sock.onmessage = (m) => setLobby(JSON.parse(m.data));
      sock.onclose = () => { if (!stopped) poll = setInterval(() => lobbies.get(initial.id).then(setLobby).catch(() => {}), 2500); };
    });
    return () => { stopped = true; sock?.close(); clearInterval(poll); };
  }, [initial.id]);

  useEffect(() => { if (lobby.gameId) onStart(lobby.gameId); }, [lobby.gameId, onStart]);

  const me = lobby.seats.find((s) => s.you);
  const allSet = lobby.seats.every((s) => s.isAi || (s.occupant && s.ready));
  return (
    <div className="online">
      <header><button className="btn btn-quiet" onClick={() => run(async () => { await lobbies.leave(lobby.id); onLeave(); })}>‹ Leave</button>
        <h1 className="display">Lobby</h1></header>
      <div className="invite">
        <span className="eyebrow">Invite code</span>
        <span className="code-big">{lobby.inviteCode}</span>
        <button className="btn btn-quiet" onClick={() => navigator.clipboard?.writeText(lobby.inviteCode)}>Copy</button>
      </div>
      <ul className="lobby-seats">
        {lobby.seats.map((s) => (
          <li key={s.index} style={{ ["--clan" as string]: `var(--clan-${SEAT_COLORS[s.index]})` }}>
            <span className="dot" />
            <span className="who">{s.isAi ? "Computer" : s.occupant ? `${s.occupant}${s.you ? " (you)" : ""}` : "Open seat"}</span>
            <span className="state">{s.isAi ? "" : s.occupant ? (s.ready ? "Ready" : "Not ready") : "Waiting…"}</span>
            {lobby.isHost && !s.you && (!s.occupant || s.isAi) && (
              <button className="btn btn-quiet" disabled={busy} onClick={() => run(async () => setLobby(await lobbies.seatAi(lobby.id, s.index, !s.isAi)))}>
                {s.isAi ? "Open it" : "Computer"}
              </button>
            )}
          </li>
        ))}
      </ul>
      {error && <p className="error">{error}</p>}
      <div className="row">
        {me && <button className={`btn${me.ready ? "" : " btn-primary"}`} disabled={busy} onClick={() => run(async () => setLobby(await lobbies.ready(lobby.id, !me.ready)))}>{me.ready ? "Not ready" : "I'm ready"}</button>}
        {lobby.isHost && <button className="btn btn-primary" disabled={busy || !allSet} onClick={() => run(async () => {
          const r = await lobbies.start(lobby.id);
          if (r.gameId) onStart(r.gameId); else setLobby(await lobbies.get(lobby.id));
        })}>Start the game</button>}
      </div>
      {lobby.isHost && !allSet && <p className="note">Everyone must be ready, and open seats filled or given to the computer.</p>}
    </div>
  );
}
