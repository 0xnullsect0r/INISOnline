// The game table: players along the top, the island, your hand along the bottom, and a side
// panel that always says what to do now and offers exactly the legal moves.
import { useEffect, useMemo, useState } from "react";
import { AnimatePresence, motion } from "motion/react";
import { Board } from "./Board";
import { Card, CardBack } from "./Card";
import type { GameView } from "../game/useLocalGame";
import type { Catalogue, CardDef, ClanColor, GameState, Move, PlayerState, TerritoryDef } from "../game/types";
import { HIDDEN } from "../game/types";
import { describeEvent, describeMove, makeNames, type Names } from "../game/text";
import { claimsOf } from "../game/claims";
import { isMuted, onMuted, play as sfx, setMuted } from "../audio/sound";
import "./table.css";

export function Table({ game, cat, onExit }: { game: GameView; cat: Catalogue; onExit: () => void }) {
  const { state, legal, viewer, myTurn, submit } = game;
  const cards = useMemo(() => Object.fromEntries(cat.cards.map((c) => [c.Id, c])) as Record<string, CardDef>, [cat]);
  const tdefs = useMemo(() => Object.fromEntries(cat.territories.map((t) => [t.Id, t])) as Record<string, TerritoryDef>, [cat]);
  const names = useMemo(
    () => makeNames(cat, state.Players, (id) => state.Territories[id]?.DefinitionId, viewer),
    [cat, state.Players, state.Territories, viewer],
  );
  const me = state.Players.find((p) => p.PlayerId === viewer)!;
  const [picked, setPicked] = useState<string | null>(null);   // card chosen to play
  const [logOpen, setLogOpen] = useState(false);

  // Forget a picked card when it is no longer playable.
  const playable = legal.filter((m) => m.Type === "PlayCard");
  useEffect(() => { if (picked && !playable.some((m) => m.CardId === picked)) setPicked(null); }, [picked, playable]);

  const pendingKind = myTurn ? state.Pending?.Kind : undefined;
  const pickMove = picked ? playable.find((m) => m.CardId === picked) : undefined;
  const territoryTargets = pickMove && pendingKind === "SeasonTurn" ? new Set(Object.keys(state.Territories)) : new Set<string>();

  const play = (m: Move, territory?: string) => {
    submit(territory ? { ...m, TerritoryId: territory } : m);
    setPicked(null);
  };

  // Sounds: your turn, cards and clans, the end.
  const lastId = game.events.length ? game.events[game.events.length - 1].id : 0;
  const [heard, setHeard] = useState(lastId);
  useEffect(() => {
    if (lastId <= heard) return;
    const fresh = game.events.filter((x) => x.id > heard).map((x) => x.e.Kind);
    setHeard(lastId);
    if (fresh.includes("GameOver")) sfx("victory");
    else if (fresh.some((k) => k === "ClansPlaced" || k === "ClansMoved" || k === "BuildingPlaced")) sfx("place", 0.45);
    else if (fresh.some((k) => k === "CardPlayed" || k === "DrewEpic")) sfx("draw", 0.45);
  }, [lastId, heard, game.events]);
  useEffect(() => { if (myTurn) sfx("chime", 0.5); }, [myTurn, state.Pending?.Kind]);
  useEffect(() => { if (game.error) sfx("error", 0.4); }, [game.error]);
  const [mutedNow, setMutedNow] = useState(isMuted());
  // Hotseat: cover the hand until the next person says it's them.
  const [revealedFor, setRevealedFor] = useState<string | null>(null);
  const covered = !!game.hotseat && myTurn && revealedFor !== viewer;
  useEffect(() => onMuted(setMutedNow), []);

  const recent = game.events.slice(-3).map(({ id, e }) => ({ id, text: describeEvent(e, names) })).filter((x) => x.text);

  return (
    <div className="table">
      <header className="players">
        {state.Players.map((p, i) => (
          <PlayerChip key={p.PlayerId} p={p} names={names} brenn={i === state.BrennIndex}
            active={state.Pending?.PlayerId === p.PlayerId} handCount={handCount(state, i)} />
        ))}
        <div className="spacer" />
        <span className="round">Round {state.RoundNumber} · {phaseLabel(state)}</span>
        <button className="btn btn-quiet icon" onClick={() => setMuted(!mutedNow)} aria-label={mutedNow ? "Sound on" : "Sound off"}>
          <svg viewBox="0 0 24 24" width="20" height="20" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round"><path d="M4 9h4l5-4v14l-5-4H4z" fill="currentColor" stroke="none" />{mutedNow ? <path d="M17 9l5 6M22 9l-5 6" /> : <path d="M17 8.5a5 5 0 0 1 0 7M19.5 6a8.5 8.5 0 0 1 0 12" />}</svg>
        </button>
        <button className="btn btn-quiet icon" onClick={() => setLogOpen((o) => !o)} aria-label="Game log">☰</button>
        <button className="btn btn-quiet icon" onClick={onExit} aria-label="Leave game">✕</button>
      </header>

      <main className="island">
        <Board
          state={state}
          defs={tdefs}
          selectable={territoryTargets}
          clashAt={state.ActiveClash?.TerritoryId}
          zoomable
          onPick={(id) => pickMove && play(pickMove, id)}
        />
        {state.ActiveClash && <ClashTray state={state} names={names} />}
        <ol className="feed" aria-live="polite">
          <AnimatePresence initial={false}>
            {recent.map((x) => (
              <motion.li key={x.id} initial={{ opacity: 0, y: 8 }} animate={{ opacity: 1, y: 0 }} exit={{ opacity: 0 }}>{x.text}</motion.li>
            ))}
          </AnimatePresence>
        </ol>
      </main>

      <aside className="panel">
        <Prompt state={state} myTurn={myTurn} names={names} cards={cards} picked={picked} />
        {pickMove && pendingKind === "SeasonTurn" && (
          <div className="picked">
            <Card def={cards[picked!]} size="full" />
            <p className="hint">Tap a territory to play it there, or play now and the game picks the best spot.</p>
            <div className="row">
              <button className="btn btn-primary" onClick={() => play(pickMove)}>Play now</button>
              <button className="btn btn-quiet" onClick={() => setPicked(null)}>Back</button>
            </div>
          </div>
        )}
        {!pickMove && myTurn && state.Pending?.Kind !== "Draft" && (
          <MoveButtons legal={legal} names={names} cards={cards} pending={state.Pending?.Kind} onMove={play} />
        )}
        {game.error && <p className="error">{game.error}</p>}
        <ClaimMeter state={state} me={me} />
      </aside>

      <footer className="hand" aria-label="Your hand" style={{ ["--n" as string]: Math.max(1, me.Hand.filter((c) => c !== HIDDEN).length) }}>
        {me.Hand.filter((c) => c !== HIDDEN).map((cid, i) => {
          const canPlay = playable.some((m) => m.CardId === cid) && pendingKind === "SeasonTurn";
          return (
            <Card key={cid + i} def={cards[cid]} size="hand" selected={picked === cid}
              disabled={myTurn && pendingKind === "SeasonTurn" && !canPlay}
              onClick={canPlay ? () => setPicked(picked === cid ? null : cid) : undefined}
              style={{ ["--i" as string]: i }} />
          );
        })}
        {me.Hand.length === 0 && <span className="empty">No cards in hand</span>}
      </footer>

      {covered && (
        <div className="overlay pass fade-in">
          <span className="eyebrow">Pass the device</span>
          <h1 className="display">{names.seat(viewer)}</h1>
          <p>It's your turn. Make sure no one else can see the screen.</p>
          <button className="btn btn-primary" onClick={() => setRevealedFor(viewer)}>I'm {names.seat(viewer)}: show my cards</button>
        </div>
      )}
      {!covered && myTurn && state.Pending?.Kind === "Draft" && state.Draft && (
        <DraftPicker state={state} me={me} legal={legal} cards={cards} onPick={(m) => submit(m)} />
      )}
      {logOpen && <LogDrawer events={game.events} names={names} onClose={() => setLogOpen(false)} />}
      {state.Phase === "GameOver" && <GameOver state={state} names={names} onExit={onExit} />}
    </div>
  );
}

// ---------------------------------------------------------------- pieces

function ClaimMeter({ state, me }: { state: GameState; me: PlayerState }) {
  const c = claimsOf(state, me);
  const rows: [string, number][] = [["Leadership", c.leadership], ["Religion", c.religion], ["Land", c.land]];
  return (
    <div className="claims-meter" title="Six of any one, at the start of a year with a Pretender token, can win">
      <span className="eyebrow">Your claims to the throne{me.Deeds > 0 ? ` · ${me.Deeds} Deed${me.Deeds > 1 ? "s" : ""}` : ""}</span>
      {rows.map(([name, v]) => (
        <div key={name} className={`claim${v + me.Deeds >= 6 ? " met" : ""}`}>
          <span className="label">{name}</span>
          <span className="bar"><span style={{ width: `${Math.min(100, (v / 6) * 100)}%` }} /></span>
          <span className="num">{v}/6</span>
        </div>
      ))}
    </div>
  );
}

function handCount(s: GameState, seat: number) {
  if (!s.Draft) return s.Players[seat].Hand.length;
  const prev = s.Draft.Round > 0 ? s.Draft.KeepCounts[Math.min(s.Draft.Round - 1, s.Draft.KeepCounts.length - 1)] : 0;
  return Math.max(s.Draft.Held[seat].length, prev) + s.Draft.Accumulated[seat].length;
}

function phaseLabel(s: GameState) {
  if (s.Phase === "Assembly") return "Assembly";
  if (s.Phase === "Clash") return "Clash";
  if (s.Phase === "GameOver") return "Game over";
  return "Season";
}

function PlayerChip({ p, names, brenn, active, handCount }: { p: PlayerState; names: Names; brenn: boolean; active: boolean; handCount: number }) {
  return (
    <div className={`chip${active ? " active" : ""}${p.HasPassed ? " passed" : ""}`} style={{ ["--clan" as string]: `var(--clan-${p.Color})` }}>
      <span className="dot" />
      <span className="who">{names.seat(p.PlayerId)}</span>
      {brenn && <span className="honour" title="Brenn">♛</span>}
      {p.HasPretenderToken && <span className="honour" title="Pretender">✦</span>}
      <span className="stats">
        <span title="Clans in reserve">{p.ClanReserve}<i className="clan-ico" /></span>
        <span title="Cards in hand">{handCount}<CardBack /></span>
        {p.Deeds > 0 && <span title="Deeds" className="deeds">{p.Deeds}◆</span>}
      </span>
    </div>
  );
}

function Prompt({ state, myTurn, names, cards, picked }: { state: GameState; myTurn: boolean; names: Names; cards: Record<string, CardDef>; picked: string | null }) {
  const pend = state.Pending;
  if (state.Phase === "GameOver") return <h2 className="prompt">The game is over</h2>;
  if (!pend) return null;
  if (!myTurn) return (
    <div className="prompt waiting">
      <span className="eyebrow">Waiting</span>
      <h2>{names.seat(pend.PlayerId)} {verb(pend.Kind)}</h2>
    </div>
  );
  if (picked) return null;
  const w = state.Reaction;
  const text = (() => {
    switch (pend.Kind) {
      case "Draft": return ["The draft", "Choose the cards to keep."];
      case "SeasonTurn": return ["Your turn", "Pick a card from your hand, or pass."];
      case "ClashShelter": return ["Clash", "Shelter a clan in a Citadel to keep it safe?"];
      case "ClashManeuver": return ["Your maneuver", "Attack, withdraw, offer peace, or play a Triskel card."];
      case "AttackResponse": return ["You are attacked", "Lose a clan, discard an Action card, or answer with a card."];
      case "Reaction": {
        if (!w) return ["Triskel", "Play a card now?"];
        const who = names.seat(w.SubjectPlayerId ?? "");
        const card = w.SubjectCardId ? cards[w.SubjectCardId]?.Name : "";
        switch (w.Trigger) {
          case "CounterPlay": return ["Cancel it?", `${who} is playing ${card}.`];
          case "TurnEnd": return ["Before the turn ends", "You may play a Triskel card now."];
          case "AfterAttack": return ["After your Attack", "You may play a Triskel card now."];
          case "ResolutionStart": return ["Highlands", "Take the first maneuver in this clash?"];
          case "DraftEnd": return ["Cathbad's Word", "Swap a card for the set-aside one?"];
        }
        return ["Triskel", ""];
      }
      default: return ["", ""];
    }
  })();
  return (
    <div className="prompt">
      <span className="eyebrow">{text[0]}</span>
      <h2>{text[1]}</h2>
    </div>
  );
}

function verb(kind: string) {
  switch (kind) {
    case "Draft": return "is drafting…";
    case "ClashManeuver": return "is maneuvering…";
    case "ClashShelter": return "is taking shelter…";
    case "AttackResponse": return "is answering an attack…";
    case "Reaction": return "may play a Triskel card…";
    default: return "is thinking…";
  }
}

function MoveButtons({ legal, names, cards, pending, onMove }: {
  legal: Move[]; names: Names; cards: Record<string, CardDef>; pending?: string;
  onMove: (m: Move) => void;
}) {
  const plays = legal.filter((m) => m.Type === "PlayCard");
  const others = legal.filter((m) => m.Type !== "PlayCard");
  return (
    <div className="moves">
      {/* Outside your Season turn, offered cards are played straight from here. */}
      {pending !== "SeasonTurn" && plays.length > 0 && (
        <div className="offer">
          {plays.map((m) => (
            <Card key={m.CardId} def={cards[m.CardId!]} size="hand" onClick={() => onMove(m)} />
          ))}
        </div>
      )}
      {pending === "SeasonTurn" && plays.length > 0 && <p className="hint">Tap a card in your hand.</p>}
      <div className="row wrap">
        {others.map((m, i) => (
          <button key={i} className={`btn${m.Type === "TakePretender" ? " btn-primary" : ""}`} onClick={() => onMove(m)}>
            {describeMove(m, names, pending as never)}
          </button>
        ))}
      </div>
    </div>
  );
}

function ClashTray({ state, names }: { state: GameState; names: Names }) {
  const c = state.ActiveClash!;
  const t = state.Territories[c.TerritoryId];
  const rows = state.Players.filter((p) => (t.Clans[p.Color] ?? 0) > 0);
  return (
    <div className="clash-tray">
      <span className="eyebrow">Clash in {names.territory(c.TerritoryId)}</span>
      <div className="clash-rows">
        {rows.map((p) => {
          const total = t.Clans[p.Color] ?? 0;
          const safe = c.Sheltered[p.Color as ClanColor] ?? 0;
          return (
            <div key={p.PlayerId} className="clash-row" style={{ ["--clan" as string]: `var(--clan-${p.Color})` }}>
              <span className="dot" /> {names.seat(p.PlayerId)}
              <span className="nums">{total - safe} exposed{safe > 0 ? ` · ${safe} sheltered` : ""}</span>
            </div>
          );
        })}
      </div>
    </div>
  );
}

function DraftPicker({ state, me, legal, cards, onPick }: { state: GameState; me: PlayerState; legal: Move[]; cards: Record<string, CardDef>; onPick: (m: Move) => void }) {
  const d = state.Draft!;
  const seat = state.Players.indexOf(me);
  const keep = d.KeepCounts[Math.min(d.Round, d.KeepCounts.length - 1)];
  const left = keep - d.Held[seat].length;
  const kept = d.Held[seat];
  return (
    <div className="overlay draft fade-in">
      <div className="draft-head">
        <span className="eyebrow">Draft · round {d.Round + 1} of {d.KeepCounts.length}</span>
        <h2 className="display">Keep {left} {left === 1 ? "card" : "cards"}</h2>
        <p>The rest pass to the next player. {d.Round > 0 && kept.length === 0 ? "Cards you kept before are back in this pile." : ""}</p>
      </div>
      <div className="draft-cards">
        {legal.filter((m) => m.Type === "DraftPick").map((m, i) => (
          <motion.div key={m.CardId! + i} initial={{ y: 30, opacity: 0 }} animate={{ y: 0, opacity: 1 }} transition={{ delay: i * 0.05 }}>
            <Card def={cards[m.CardId!]} size="full" onClick={() => onPick(m)} />
          </motion.div>
        ))}
      </div>
      {(kept.length > 0 || d.Accumulated[seat].length > 0) && (
        <div className="draft-kept">
          <span className="eyebrow">Kept</span>
          {[...d.Accumulated[seat], ...kept].map((c, i) => <Card key={c + i} def={cards[c]} size="mini" />)}
        </div>
      )}
    </div>
  );
}

function LogDrawer({ events, names, onClose }: { events: GameView["events"]; names: Names; onClose: () => void }) {
  const lines = events.map(({ id, e }) => ({ id, text: describeEvent(e, names) })).filter((x) => x.text);
  return (
    <motion.aside className="log" initial={{ x: 320 }} animate={{ x: 0 }}>
      <div className="log-head"><span className="eyebrow">Chronicle</span><button className="btn btn-quiet icon" onClick={onClose}>✕</button></div>
      <ol>{lines.slice(-120).reverse().map((x) => <li key={x.id}>{x.text}</li>)}</ol>
    </motion.aside>
  );
}

function GameOver({ state, names, onExit }: { state: GameState; names: Names; onExit: () => void }) {
  return (
    <div className="overlay over fade-in">
      <span className="eyebrow">The island has a king</span>
      <h1 className="display">{state.WinnerId ? names.seat(state.WinnerId) : "No one"} {state.WinnerId && names.seat(state.WinnerId) === "You" ? "win!" : "wins"}</h1>
      <button className="btn btn-primary" onClick={onExit}>Back to the title</button>
    </div>
  );
}
