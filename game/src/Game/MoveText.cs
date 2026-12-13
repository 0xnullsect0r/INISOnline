using System;
using System.Linq;
using Inis.Core.Data;
using Inis.Core.Model;
using Inis.Core.Moves;

namespace INISOnline.Game;

/// <summary>
/// Shared human-readable labels for moves and engine events, used by both the local and remote
/// game sources so the HUD reads identically online and offline.
/// </summary>
public static class MoveText
{
    public static string Describe(Move move, Func<string, string> seatName, GameData data, PendingKind? pending = null) => move.Type switch
    {
        MoveType.DraftPick => $"Draft: {CardName(data, move.CardId)}",
        MoveType.PlayCard => $"Play: {CardName(data, move.CardId)}",
        MoveType.Pass when pending == PendingKind.Reaction => "Don't play a card",
        MoveType.Pass => "Pass",
        MoveType.TakePretender => "Claim victory (take a Pretender)",
        MoveType.Attack when move.CardId is not null => $"Attack {seatName(move.TargetPlayerId ?? "")} with {CardName(data, move.CardId)}",
        MoveType.Attack => $"Attack {seatName(move.TargetPlayerId ?? "")}",
        MoveType.Withdraw => "Withdraw",
        MoveType.EndClash => "Offer to end the clash",
        MoveType.ClashShelter => "Shelter a clan in a Citadel",
        MoveType.ClashSkipShelter => "Do not shelter",
        MoveType.AttackRemoveClan => "Lose a clan",
        MoveType.AttackDiscardCard => "Discard an Action card",
        MoveType.Resign => "Resign",
        _ => move.Type.ToString(),
    };

    public static string DescribeEvent(GameEvent e, Func<string, string> seatName, GameData data,
        Func<string, string>? territoryName = null)
    {
        var who = e.PlayerId is not null ? seatName(e.PlayerId) : null;
        var card = e.CardId is not null && data.TryGetCard(e.CardId, out var def) ? def.Name : e.CardId;
        var where = e.TerritoryId is not null ? territoryName?.Invoke(e.TerritoryId) ?? e.TerritoryId : null;
        var n = int.TryParse(e.Detail, out var parsed) ? parsed : 0;
        string Clans(int k) => k == 1 ? "1 clan" : $"{k} clans";
        var text = e.Kind switch
        {
            "CardPlayed" => $"played {card}",
            "Pass" => "passed",
            "TakePretender" => "took a Pretender token",
            "Resign" => "resigned",
            "DrewEpic" => card is null ? "drew an Epic Tale" : $"drew the Epic Tale {card}",
            "DeedGained" => "gained a Deed",
            "ClansPlaced" => $"placed {Clans(n)} in {where}",
            "ClanRemoved" when e.Detail == "cauldron" => $"lost a clan in {where} to Dagda's Cauldron (it comes back)",
            "ClanRemoved" => $"lost a clan in {where}",
            "BuildingPlaced" => $"{(e.Detail ?? "building").ToLowerInvariant()} built in {where}",
            "ClansMoved" => $"moved {Clans(n)} into {where}",
            "AdvantageTaken" => $"took the Advantage {card}",
            "ClashStarted" => $"started a clash in {where}",
            "ClanSheltered" => $"sheltered a clan in {where}",
            "Attack" => $"attacked {seatName(e.Detail ?? "")} in {where}",
            "Withdraw" => $"withdrew {Clans(n)} to {where}",
            "DiscardedToAttack" => card is null ? "discarded an Action card to an attack" : $"discarded {card} to an attack",
            "ClashEnded" => $"the clash in {where} ended",
            "Cancelled" => $"{card} was cancelled",
            "DeedLost" => "had no clans on the island: gave up a Deed",
            "TerritoryAdded" => $"a new territory joined the island: {where}",
            "Festival" => $"held a Festival in {where}",
            "TookBack" => card is null ? "took a card back into their hand" : $"took {card} back into their hand",
            "Discarded" => "discarded a card",
            "TookSetAside" => card is null ? "took the set-aside Action card" : $"took the set-aside {card}",
            "SetAside" => card is null ? "set an Action card aside" : $"set {card} aside",
            "CardTaken" => $"took {(card is null ? "a card" : card)} from {seatName(e.Detail ?? "")}",
            "CardGiven" => $"gave {(card is null ? "a card" : card)} to {seatName(e.Detail ?? "")}",
            "Revealed" => RevealText(e.Detail, seatName),
            "RevealedEpic" => $"revealed the Epic Tale {card}",
            "TookEpic" => card is null ? "kept a revealed Epic Tale" : $"kept {card}",
            "DiscardedEpic" => $"discarded the Epic Tale {card}",
            "AttackIgnored" => $"ignored the attack in {where}",
            "FirstManeuver" => $"maneuvers first in {where}",
            "ShelterBroken" => $"drove every clan out of the Citadels in {where}",
            "DiscardedToMountains" => card is null ? "discarded an Action card to cross the Mountains" : $"discarded {card} to cross the Mountains",
            "TurnOrderReversed" => "reversed the turn order",
            "GameOver" => "wins the game",
            _ => string.Join(" · ", new[] { e.Kind, card, where, e.Detail }.Where(x => !string.IsNullOrEmpty(x))),
        };
        return who is null ? char.ToUpperInvariant(text[0]) + text[1..] : $"{who} · {text}";
    }

    /// <summary>"playerId|cards" (cards empty when it was someone else's look).</summary>
    private static string RevealText(string? detail, Func<string, string> seatName)
    {
        var parts = (detail ?? "|").Split('|', 2);
        var whose = seatName(parts[0]);
        return parts.Length > 1 && parts[1].Length > 0 ? $"looked at {whose}'s cards: {parts[1]}" : $"looked at {whose}'s cards";
    }

    private static string CardName(GameData data, string? cardId) =>
        cardId is not null && data.TryGetCard(cardId, out var def) ? def.Name : cardId ?? "?";
}
