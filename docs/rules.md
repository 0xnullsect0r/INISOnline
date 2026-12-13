# INIS — rules transcription & implementation notes

This document tracks the canonical game content the engine implements. Card/tile
**structure** lives in `Inis.Core/Data/*.json`; this file records the authoritative
rules and the transcription status. All effect text in the data is **paraphrased in
our own words** (never the publisher's verbatim copy).

> Sources used for this pass (egress now open): the official **Matagot 2016 rulebook
> PDF**, the **Seasons of Inis** rulebook PDF, the **Esoteric Order of Gamers** v2.2
> reference, the **Inis Errata & FAQ**, **UltraBoardGames**, the **Inis Fandom wiki**
> and **BoardGameGeek** (#155821).

## Players & components (base game, verified against rulebook)
- **2–4 players**, ~60 minutes. (Our engine also allows 5 seats for the later
  *Seasons of Inis* 5th-clan module; the base content is faithful to 2–4.)
- **16 Territory tiles**; **48 clan figures** (12 each in 4 colors).
- **20 buildings: 10 Citadels + 10 Sanctuaries.** One of the 10 Citadels is the
  larger **Capital**.
- **67 cards: 17 Action, 16 Advantage, 30 Epic Tale, 4 Reference.**
- Tokens: 1 Brenn, 1 Flock of Crows, 4 Pretender, 8 Deed, 1 Festival marker.

> **Action-card composition note.** Our `cards.json` holds **23** Action cards =
> the **17 base** cards **+ the *Seasons of Inis* expansion** Action cards (the 4
> new "5th-player" cards — Clans Harmony, Emissaries, Fili, Raid — plus the 2
> updated Exploration/Druid that replace the base versions). In a pure base game
> only the 17 base cards are used; the 4 cards flagged `fourPlayerOnly` are removed
> for games with fewer than four players.

## Victory (threshold 6; deeds = wild +1)
Three conditions, each met at value ≥ 6 (a Deed adds +1 to any one condition; a
single Deed can only complete one condition):
- **Leadership** — chieftain over a combined total of ≥6 opposing clans (sum, across
  territories you are chieftain of, of every clan that isn't yours).
- **Land** — present (≥1 clan) in ≥6 different territories.
- **Religion** — present in territories holding a combined ≥6 Sanctuaries.

**Adjudication (verified).** Checked **only** at Step 2 of the Assembly phase, and
**only** among players holding a **Pretender** token. The player meeting the **most**
conditions wins. On a tie for most: if the **Brenn** is among the tied players the
Brenn wins; otherwise there is no winner, all Pretender tokens are returned, and the
game continues. A player may hold at most one Pretender token (taken during a Season
turn when they meet ≥1 condition).

## Round structure (verified)
1. **Assembly phase** — six steps in order:
   1. **Assign Brenn** — the Capital territory's chieftain becomes Brenn. If the
      Capital has no chieftain, the Brenn is unchanged. (Only changes here.)
   2. **Check for victory** — see above; then return all Pretender tokens.
   3. **Take Advantage cards** — each territory's chieftain takes its Advantage card.
   4. **Flip the Flock of Crows** — tossed like a coin; sets turn-order direction.
   5. **Deal Action cards** — Brenn shuffles all Action cards, sets one aside
      facedown, deals 4 to each player (3 in a 2-player game).
   6. **Action-card draft** — pick-and-pass: keep 1 of 4 / pass 3, then keep 2 / pass
      2, then keep 3 / pass 1, ending with 4 in hand. (2-player: two separate
      3-card drafts → 6 in hand.)
2. **Season phase** — the Brenn must open by playing a Season card (the Brenn may
   not pass on the very first turn). Then, in turn order, each player does one of:
   **play a Season card**, **pass**, or **take a Pretender token**. Ends when all
   players pass consecutively. Action cards are discarded; Epic Tales are kept;
   unplayed Advantage cards held by a non-chieftain are returned face-up.

A player who begins their turn with **no clans on the board** must first discard a
Deed (if any), then place 2 clans anywhere, then take their turn normally.

## Cards & timing (verified)
- **Season** cards are played on your turn; **Triskel** cards are played in response
  to a specific trigger (e.g. Geis after an opponent's Action card; Warlord/Bard
  around clashes). Multiple Triskels can respond to the same trigger; the active
  player resolves first, then in Flock-of-Crows order.
- A clan that is **placed** never starts a clash; a clan that **moves** into a
  territory with opposing clans does.

## Clash (combat) — verified
Triggered when clans move into a territory holding opposing clans, or by a card that
says so (the card names the **instigator**). Resolve immediately, in two steps:
1. **Citadels** — starting after the instigator, in turn order, each *other* player
   may shelter one clan per unoccupied Citadel (one clan per Citadel; the Capital's
   Citadel is just a Citadel). Sheltered clans are safe and uninvolved; everyone
   else's clans here are **exposed**. (If the Festival marker is here, the clash's
   initiator loses one clan before this step.)
2. **Resolution** — starting with the instigator, in turn order, each player with
   exposed clans performs exactly one **maneuver** (no passing). Before each
   maneuver, the involved players may agree to end the clash. Maneuvers:
   - **Attack** — choose an opponent with exposed clans; they either discard an
     Action card (no effect) or remove one exposed clan. With no Action cards they
     must remove a clan.
   - **Withdraw** — move one or more of your exposed clans to adjacent territories
     where **you are chieftain** (does not start a new clash); not allowed if you are
     chieftain of no adjacent territory.
   - **Epic Tale maneuver** — play a Triskel Epic Tale "as a maneuver" (e.g. Tale of
     Cúchulain removes up to 2 exposed clans; Ogma's Eloquence ends the clash).
The clash ends when no exposed clans remain or all involved agree to stop; sheltered
clans then leave their Citadels.

## Transcription status (each data row carries a `verified` flag)
Re-checked 2026-12-12 against the official rulebook (2016), the designer-approved card
clarifications ("Inis All Cards Clarifications", rulings 2019–2022), the "Inis Illustrated
Cards" transcription and the clarifications approved by Christian Martinez.
- [x] **Territories (16):** names verified. Tile effect: **Mountains** (moving clans in costs one
  of them or an Action card; the engine picks: a clan if two or more moved, else the least useful
  Action card). **Gates of Tír na nÓg**'s tile effect could not be confirmed and is not modelled.
  No Citadel can be built in the Swamp (so the Capital is never placed there).
- [x] **Action cards (17 base):** Bard, Citadel, Conquest, Craftsmen & Peasants, Druid,
  Exploration, Festival, Geis, Master Craftsman*, Migration, New Alliance, New Clans,
  Sanctuary, Scouts & Spies*, Warlord, Emissaries*, Raid* (*4-player only). The earlier
  "Coalition" and "The King and the Land" were not real cards and were removed; Emissaries and
  Raid moved from the expansion to the base deck.
- [~] **Seasons of Inis Action cards:** the expansion adds 4 new cards (5th player) and replaces
  Exploration and Druid. Only Clans' Harmony and Fili are present, with provisional effects; a
  5-player Seasons deck is topped up with extra base cards until the other two are known.
- [x] **Advantage cards (16)** and **Epic Tales (30):** every effect verified; texts paraphrased.

## How the engine plays cards
- **Season plays** only offer cards with a Season half. A play only needs the territory the
  player tapped; every other choice (sources, amounts, victims, which card to keep) is filled
  in with a sensible choice for that player. Druid can't be your last Action card; Deirdre's
  Beauty needs a clan on the board.
- **Triskel windows** (optional prompts; "Don't play a card" declines):
  - before a Season card resolves: other players may cancel it with **Geis** (Action cards) or
    **The Dagda** (Epic Tales / Advantage cards);
  - when a turn ends: the player's **Valley, Cove, Salt Mine, Lost Vale** (after a Season card),
    **Forest, Stone Circle, Master Craftsman** (after an Epic Tale); then others' **Lug
    Samildanach** (after an Action card) and **Oengus's Ploy** (take the next turn);
  - after an Attack: the attacker's **Streng's Resolve, Raid, Bard** (Bard only if a clan fell);
  - a clash in the Highlands reaching maneuvers: **Highlands**;
  - the end of the draft: **Cathbad's Word**.
- **In clashes**, at your maneuver: **Ogma's Eloquence, Tale of Cúchulain, The Battle of
  Moytura, The Fianna** (as maneuvers), **Warlord** (place a clan, choose the next maneuver),
  **Battle Frenzy, Lug's Spear**, and **Iron Mine** with an Attack. When attacked: **Hills**
  (in the Hills), **Dagda's Club**, **Diarmuid and Gráinne**, **Dagda's Cauldron**.
- **Automatic:** **Meadows** (on your next Epic Tale draw: draw two, keep the better) and
  **Mountains** (on moving into the Mountains). **Moor** is a free look on your own turn.
- Simplifications: Triskels can't answer Triskels; Geis/The Dagda only answer Season plays;
  automatic choices use a fixed card-value ranking (`Effects/CardValue.cs`).
