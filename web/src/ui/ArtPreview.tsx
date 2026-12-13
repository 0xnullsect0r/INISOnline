// #/art — all sixteen territories on one island, for judging the tile art.
import { useEffect, useState } from "react";
import { Board } from "./Board";
import { loadCatalogue } from "../engine/engine";
import type { GameState, TerritoryDef, TerritoryState } from "../game/types";

const SPIRAL: [number, number][] = [[0,0],[1,0],[1,-1],[0,-1],[-1,0],[-1,1],[0,1],[2,-1],[2,-2],[1,-2],[0,-2],[-1,-1],[-2,1],[-2,2],[-1,2],[0,2]];

export function ArtPreview() {
  const [defs, setDefs] = useState<Record<string, TerritoryDef> | null>(null);
  useEffect(() => { loadCatalogue().then((c) => setDefs(Object.fromEntries(c.territories.map((t) => [t.Id, t])))); }, []);
  if (!defs) return null;
  const colors = ["Red", "Blue", "Green", "Yellow"] as const;
  const territories: Record<string, TerritoryState> = {};
  Object.keys(defs).forEach((id, i) => {
    const [q, r] = SPIRAL[i];
    territories["T" + i] = {
      InstanceId: "T" + i, DefinitionId: id, HexQ: q, HexR: r, HasHex: true, Adjacent: [],
      Clans: i % 3 === 0 ? { [colors[i % 4]]: 2, [colors[(i + 1) % 4]]: 1 } : { [colors[i % 4]]: 1 + (i % 4) },
      Sanctuaries: i % 5 === 0 ? 1 : 0, Citadels: i % 7 === 2 ? 1 : 0, HasCapital: i === 0,
    };
  });
  const state = { Territories: territories, Players: colors.map((c, i) => ({ PlayerId: "p" + i, DisplayName: c, Color: c, Hand: [], Deeds: 0, ClanReserve: 9 })) } as unknown as GameState;
  return <div style={{ height: "100vh" }}><Board state={state} defs={defs} clashAt="T4" selectable={new Set(["T1", "T2", "T3"])} selected="T2" /></div>;
}
