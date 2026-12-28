// New local game: how many players, which seats are people, expansions.
import { useState } from "react";
import type { NewGameSpec } from "../engine/engine";
import type { ClanColor } from "../game/types";
import "./newgame.css";

const COLORS: ClanColor[] = ["Red", "Blue", "Green", "Yellow", "White"];
const AI_NAMES = ["Bran", "Ailbe", "Muirne", "Fiacc"];

export function NewGame({ onStart, onBack }: { onStart: (s: NewGameSpec) => void; onBack: () => void }) {
  const [count, setCount] = useState(4);
  const [people, setPeople] = useState<boolean[]>([true, false, false, false, false]);
  const [seasons, setSeasons] = useState(false);
  const max = seasons ? 5 : 4;
  const n = Math.min(count, max);

  const start = () => {
    let ai = 0, human = 0;
    const seats = Array.from({ length: n }, (_, i) => {
      const isAi = !people[i];
      return { playerId: `p${i}`, color: COLORS[i], isAi,
        displayName: isAi ? AI_NAMES[ai++ % AI_NAMES.length] : (people.filter(Boolean).length > 1 ? `Player ${++human}` : "You") };
    });
    if (seats.every((s) => s.isAi)) seats[0] = { ...seats[0], isAi: false, displayName: "You" };
    onStart({ seed: Math.floor(Math.random() * 2 ** 31), seats, seasons });
  };

  return (
    <div className="newgame">
      <header><button className="btn btn-quiet" onClick={onBack}>‹ Back</button><h1 className="display">New game</h1></header>
      <section>
        <span className="eyebrow">Players</span>
        <div className="seg">
          {[2, 3, 4, ...(seasons ? [5] : [])].map((k) => (
            <button key={k} className={`btn${k === n ? " btn-primary" : ""}`} onClick={() => setCount(k)}>{k}</button>
          ))}
        </div>
      </section>
      <section>
        <span className="eyebrow">Seats</span>
        <div className="seats">
          {Array.from({ length: n }, (_, i) => (
            <button key={i} className={`seat${people[i] ? " person" : ""}`} style={{ ["--clan" as string]: `var(--clan-${COLORS[i]})` }}
              onClick={() => setPeople((p) => p.map((v, j) => (j === i ? !v : v)))}>
              <span className="dot" />
              <span>{people[i] ? "Person" : "Computer"}</span>
            </button>
          ))}
        </div>
        <p className="note">Tap a seat to switch between a person and the computer. Several people share this device and pass it around.</p>
      </section>
      <section>
        <label className="toggle"><input type="checkbox" checked={seasons} onChange={(e) => setSeasons(e.target.checked)} /> Seasons of Inis cards and a fifth clan (experimental)</label>
        {seasons ? <p className="note">Experimental: two of the expansion&apos;s four new Action cards play with provisional effects, the other two are missing (extra base cards fill the deck), and the season board, harbours and sea travel are not in yet.</p> : null}
      </section>
      <footer><button className="btn btn-primary big" onClick={start}>Start the game</button></footer>
    </div>
  );
}
