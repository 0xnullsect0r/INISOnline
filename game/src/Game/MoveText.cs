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
    public static string Describe(Move move, Func<string, string> seatName, GameData data) => move.Type switch
    {
        MoveType.DraftPick => $"Draft: {CardName(data, move.CardId)}",
        MoveType.PlayCard => $"Play: {CardName(data, move.CardId)}",
        MoveType.Pass => "Pass",
        MoveType.TakePretender => "Claim victory (take a Pretender)",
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
            "ClanRemoved" => $"lost a clan in {where}",
            "BuildingPlaced" => $"{(e.Detail ?? "building").ToLowerInvariant()} built in {where}",
            "ClansMoved" => $"moved {Clans(n)} into {where}",
            "AdvantageTaken" => $"took the Advantage {card}",
            "ClashStarted" => $"started a clash in {where}",
            "ClanSheltered" => $"sheltered a clan in {where}",
            "Attack" => $"attacked {seatName(e.Detail ?? "")} in {where}",
            "Withdraw" => $"withdrew {Clans(n)} to {where}",
            "DiscardedToAttack" => $"discarded {card} to an attack",
            "ClashEnded" => $"the clash in {where} ended",
            "GameOver" => "wins the game",
            _ => string.Join(" · ", new[] { e.Kind, card, where, e.Detail }.Where(x => !string.IsNullOrEmpty(x))),
        };
        return who is null ? char.ToUpperInvariant(text[0]) + text[1..] : $"{who} · {text}";
    }

    private static string CardName(GameData data, string? cardId) =>
        cardId is not null && data.TryGetCard(cardId, out var def) ? def.Name : cardId ?? "?";
}
