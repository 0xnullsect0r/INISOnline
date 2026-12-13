// Title screen: the island on the right, the name and the menu on the left.
import { motion } from "motion/react";
import { Board } from "./Board";
import type { GameState, TerritoryDef, TerritoryState } from "../game/types";
import "./title.css";

const ISLAND: [string, number, number, Partial<Record<string, number>>][] = [
  ["territory.stone_circle", 0, 0, { Red: 2 }], ["territory.forest", 1, 0, { Blue: 1 }],
  ["territory.mountains", 1, -1, {}], ["territory.meadows", 0, -1, { Green: 2 }],
  ["territory.cove", -1, 0, { Yellow: 1 }], ["territory.moor", -1, 1, {}],
  ["territory.valley", 0, 1, { Red: 1, Blue: 1 }], ["territory.tir_na_nog", 2, -1, {}],
];

export function Title({ defs, onPlay, onOnline, onRules, onContinue }: {
  defs: Record<string, TerritoryDef>; onPlay: () => void; onOnline: () => void; onRules: () => void; onContinue?: () => void;
}) {
  const territories: Record<string, TerritoryState> = {};
  ISLAND.forEach(([id, q, r, clans], i) => {
    territories["T" + i] = { InstanceId: "T" + i, DefinitionId: id, HexQ: q, HexR: r, HasHex: true, Adjacent: [],
      Clans: clans, Sanctuaries: i === 0 ? 1 : 0, Citadels: 0, HasCapital: i === 0 };
  });
  const state = { Territories: territories, Players: ["Red", "Blue", "Green", "Yellow"].map((c) => ({ Color: c })) } as unknown as GameState;

  return (
    <div className="title-screen">
      <motion.div className="title-island" initial={{ opacity: 0, scale: 1.04 }} animate={{ opacity: 1, scale: 1 }} transition={{ duration: 1.2 }}>
        <Board state={state} defs={defs} />
      </motion.div>
      <div className="title-copy">
        <span className="eyebrow">A fan-made adaptation</span>
        <h1 className="display">INIS</h1>
        <p className="tag">Lead your clan, gather the old tales, and be crowned on the island.</p>
        <nav className="menu">
          {onContinue && <button className="btn btn-primary" onClick={onContinue}>Continue your game</button>}
          <button className={`btn${onContinue ? "" : " btn-primary"}`} onClick={onPlay}>{onContinue ? "New game" : "Play"}</button>
          <button className="btn" onClick={onOnline}>Play online</button>
          <button className="btn btn-quiet" onClick={onRules}>How to play</button>
        </nav>
        <p className="fine">Unofficial. INIS is a board game by Christian Martinez, published by Matagot.</p>
      </div>
    </div>
  );
}
