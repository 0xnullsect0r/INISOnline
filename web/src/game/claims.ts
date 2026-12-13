// Progress towards the three claims to the throne (same rules as Inis.Core VictoryEvaluator).
import type { GameState, PlayerState } from "./types";

export interface Claims { leadership: number; religion: number; land: number }

export function claimsOf(s: GameState, p: PlayerState): Claims {
  let leadership = 0, religion = 0, land = 0;
  for (const t of Object.values(s.Territories)) {
    const mine = t.Clans[p.Color] ?? 0;
    if (mine <= 0) continue;
    land++;
    religion += t.Sanctuaries;
    const others = Object.entries(t.Clans).filter(([c, n]) => c !== p.Color && (n ?? 0) > 0);
    const best = Math.max(0, ...others.map(([, n]) => n ?? 0));
    if (mine > best) leadership += others.reduce((a, [, n]) => a + (n ?? 0), 0);
  }
  return { leadership, religion, land };
}
