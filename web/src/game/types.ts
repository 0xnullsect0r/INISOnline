// Shapes of the engine's JSON (Inis.Core, serialized by InisJson: PascalCase, enums by name,
// nulls omitted). The same JSON arrives from the WebAssembly engine and from the game server.

export type ClanColor = "Red" | "Blue" | "Green" | "Yellow" | "White" | "Purple" | "Orange" | "Teal";
export type CardType = "Action" | "EpicTale" | "Advantage" | "Reference";
export type CardTiming = "Season" | "Triskel" | "Both";
export type GamePhase = "Assembly" | "Season" | "Clash" | "GameOver";
export type PendingKind = "Draft" | "SeasonTurn" | "ClashShelter" | "ClashManeuver" | "AttackResponse" | "Reaction" | "GameOver";
export type MoveType =
  | "DraftPick" | "PlayCard" | "Pass" | "TakePretender" | "ClashShelter" | "ClashSkipShelter"
  | "Attack" | "Withdraw" | "EndClash" | "AttackRemoveClan" | "AttackDiscardCard" | "Resign" | "Debug";
export type Terrain = "Plains" | "Forest" | "Mountain" | "Bog" | "Coast";

export interface PlayerState {
  PlayerId: string;
  DisplayName: string;
  Color: ClanColor;
  IsAi?: boolean;
  Hand: string[];
  Deeds: number;
  ClanReserve: number;
  HasPretenderToken?: boolean;
  HasPassed?: boolean;
}

export interface TerritoryState {
  InstanceId: string;
  DefinitionId: string;
  Clans: Partial<Record<ClanColor, number>>;
  Sanctuaries: number;
  Citadels: number;
  HasCapital?: boolean;
  HasFestival?: boolean;
  HexQ: number;
  HexR: number;
  HasHex?: boolean;
  Adjacent: string[];
}

export interface DraftState {
  KeepCounts: number[];
  Hands: string[][];
  Held: string[][];
  Accumulated: string[][];
  Round: number;
  PickerSeat: number;
}

export interface ClashState {
  TerritoryId: string;
  InstigatorId: string;
  Order: string[];
  InResolution?: boolean;
  Sheltered: Partial<Record<ClanColor, number>>;
  PendingAttackerId?: string;
  PendingTargetId?: string;
}

export type ReactionTrigger = "CounterPlay" | "TurnEnd" | "AfterAttack" | "ResolutionStart" | "DraftEnd";
export interface ReactionWindow {
  Trigger: ReactionTrigger;
  Queue: string[];
  SubjectPlayerId?: string;
  SubjectCardId?: string;
}

export interface PendingDecision { Kind: PendingKind; PlayerId: string }

export interface GameState {
  GameId: string;
  Players: PlayerState[];
  Territories: Record<string, TerritoryState>;
  ActionDiscard: string[];
  EpicDiscard: string[];
  EpicDeck: string[];
  CitadelsRemaining: number;
  SanctuariesRemaining: number;
  DeedsRemaining: number;
  PretendersRemaining: number;
  CapitalInstanceId?: string;
  Direction: "Clockwise" | "CounterClockwise";
  Phase: GamePhase;
  Draft?: DraftState;
  ActiveClash?: ClashState;
  Pending?: PendingDecision;
  Reaction?: ReactionWindow;
  BrennIndex: number;
  CurrentPlayerIndex: number;
  RoundNumber: number;
  WinnerId?: string;
}

export interface Move {
  Type: MoveType;
  PlayerId?: string;
  CardId?: string;
  TerritoryId?: string;
  FromTerritoryId?: string;
  ToTerritoryId?: string;
  TargetPlayerId?: string;
  TargetColor?: ClanColor;
  Amount?: number;
  CardIds?: string[];
}

export interface GameEvent {
  Kind: string;
  PlayerId?: string;
  CardId?: string;
  TerritoryId?: string;
  Detail?: string;
}

export interface CardDef {
  Id: string;
  Type: CardType;
  Name: string;
  Text: string;
  Count: number;
  Timing: CardTiming;
  TerritoryId?: string;
  Expansion?: string;
}

export interface TerritoryDef {
  Id: string;
  Name: string;
  Terrain: Terrain;
  AdvantageCardId?: string;
}

export interface Catalogue { cards: CardDef[]; territories: TerritoryDef[] }

/** A hidden card (opponent's hand, deck) in a redacted view. */
export const HIDDEN = "?";
