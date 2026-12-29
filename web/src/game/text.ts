// Human-readable moves and events (ported from the Godot client's MoveText).
import type { Catalogue, GameEvent, GameState, Move, PendingKind } from "./types";

/** The engine's "draft round" line for a draft already under way when a log starts (a new game's first draft
 *  starts during setup, before anyone listens; or rejoining mid-draft). Null when there is nothing to add. */
export function openingDraftLine(state: GameState): GameEvent | null {
  const d = state.Draft;
  return d ? { Kind: "DraftRound", Detail: `${d.Round + 1}|${d.KeepCounts[d.Round]}` } : null;
}

export interface Names {
  seat: (playerId: string) => string;
  card: (cardId?: string) => string;
  territory: (instanceId?: string) => string;
}

export function makeNames(cat: Catalogue, players: { PlayerId: string; DisplayName: string }[],
  territoryDefOf: (instanceId: string) => string | undefined, me?: string): Names {
  const cards = new Map(cat.cards.map((c) => [c.Id, c.Name]));
  const terr = new Map(cat.territories.map((t) => [t.Id, t.Name]));
  return {
    seat: (id) => (id === me ? "You" : players.find((p) => p.PlayerId === id)?.DisplayName ?? "Someone"),
    card: (id) => (id ? cards.get(id) ?? "a card" : "a card"),
    territory: (id) => (id ? terr.get(territoryDefOf(id) ?? "") ?? "a territory" : "a territory"),
  };
}

export function describeMove(m: Move, n: Names, pending?: PendingKind): string {
  switch (m.Type) {
    case "DraftPick": return `Keep ${n.card(m.CardId)}`;
    case "PlayCard": return `Play ${n.card(m.CardId)}`;
    case "Pass": return pending === "Reaction" ? "Don't play a card" : "Pass";
    case "TakePretender": return "Claim the throne";
    case "Attack": return m.CardId ? `Attack ${n.seat(m.TargetPlayerId ?? "")} with ${n.card(m.CardId)}` : `Attack ${n.seat(m.TargetPlayerId ?? "")}`;
    case "Withdraw": return "Withdraw";
    case "EndClash": return "Offer peace";
    case "ClashShelter": return "Shelter a clan";
    case "ClashSkipShelter": return "Don't shelter";
    case "AttackRemoveClan": return "Lose a clan";
    case "AttackDiscardCard": return "Discard an Action card";
    default: return m.Type;
  }
}

/** One log line, or null for events not worth a line. */
export function describeEvent(e: GameEvent, n: Names): string | null {
  const who = e.PlayerId ? n.seat(e.PlayerId) : null;
  const card = e.CardId ? n.card(e.CardId) : null;
  const where = n.territory(e.TerritoryId);
  const k = Number(e.Detail) || 0;
  const clans = (x: number) => (x === 1 ? "a clan" : `${x} clans`);
  let t: string | null;
  switch (e.Kind) {
    case "CardPlayed": t = `played ${card}`; break;
    case "Pass": t = "passed"; break;
    case "TakePretender": t = "claimed the throne (Pretender)"; break;
    case "DrewEpic": t = card ? `drew the Epic Tale ${card}` : "drew an Epic Tale"; break;
    case "DraftRound": {
      const [round, keep] = (e.Detail ?? "|").split("|");
      return `Draft round ${round}: each player keeps ${keep === "1" ? "1 card" : `${keep} cards`}`;
    }
    case "DraftKept": t = card ? `kept ${card}` : "kept a card"; break;
    case "DraftPassed": {
      const [count, to] = (e.Detail ?? "|").split("|");
      const dest = n.seat(to);
      t = `passed ${count === "1" ? "1 card" : `${count} cards`} to ${dest === "You" ? "you" : dest}`;
      break;
    }
    case "DraftEnded": return `The draft is over: each player holds ${k === 1 ? "1 Action card" : `${k} Action cards`}`;
    case "DeedGained": t = "earned a Deed"; break;
    case "DeedLost": t = "gave up a Deed"; break;
    case "ClansPlaced": t = `placed ${clans(k)} in ${where}`; break;
    case "ClanRemoved": t = `lost a clan in ${where}`; break;
    case "BuildingPlaced": t = `a ${(e.Detail ?? "building").toLowerCase()} now stands in ${where}`; break;
    case "ClansMoved": t = `moved ${clans(k)} into ${where}`; break;
    case "AdvantageTaken": t = `took the ${card} Advantage`; break;
    case "ClashStarted": t = `started a clash in ${where}`; break;
    case "ClanSheltered": t = `sheltered a clan in ${where}`; break;
    case "Attack": t = `attacked ${n.seat(e.Detail ?? "")}`; break;
    case "Withdraw": t = `withdrew ${clans(k)} to ${where}`; break;
    case "DiscardedToAttack": t = "discarded an Action card"; break;
    case "ClashEnded": t = `The clash in ${where} is over`; break;
    case "Cancelled": return `${who ? (who === "You" ? "Your" : `${who}'s`) : "The"} ${card} was cancelled`;
    case "TerritoryAdded": t = `${where} rose from the sea`; break;
    case "Festival": t = `held a Festival in ${where}`; break;
    case "TookBack": t = card ? `took ${card} back` : "took a card back"; break;
    case "TookSetAside": t = "took the set-aside card"; break;
    case "SetAside": t = "set a card aside"; break;
    case "CardTaken": t = `took ${card ?? "a card"} from ${n.seat(e.Detail ?? "")}`; break;
    case "CardGiven": t = `gave ${card ?? "a card"} to ${n.seat(e.Detail ?? "")}`; break;
    case "Revealed": {
      const [whose, cards] = (e.Detail ?? "|").split("|");
      t = cards ? `looked at ${n.seat(whose)}'s hand: ${cards}` : `looked at ${n.seat(whose)}'s hand`;
      break;
    }
    case "RevealedEpic": t = `revealed ${card}`; break;
    case "TookEpic": t = card ? `kept ${card}` : "kept a tale"; break;
    case "DiscardedEpic": t = `discarded ${card}`; break;
    case "AttackIgnored": t = "shrugged off the attack"; break;
    case "FirstManeuver": t = "takes the first maneuver"; break;
    case "ShelterBroken": t = "drove the clans out of the Citadels"; break;
    case "DiscardedToMountains": t = "paid the Mountains with a card"; break;
    case "TurnOrderReversed": t = "reversed the turn order"; break;
    case "GameOver": t = "wins the game!"; break;
    case "Discarded": t = "discarded a card"; break;
    default: t = null;
  }
  if (t === null) return null;
  return who ? `${who} ${t}` : t.charAt(0).toUpperCase() + t.slice(1);
}
