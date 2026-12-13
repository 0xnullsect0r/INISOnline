using Inis.Core.Data;
using Inis.Core.Effects;
using Inis.Core.Model;
using Inis.Core.Moves;
using Inis.Core.Rules;

namespace Inis.Core.Ai;

/// <summary>
/// A deterministic heuristic AI. Given an engine waiting on a decision, it returns a single move
/// the engine can apply. It drives the same public API a human client uses
/// (<see cref="GameEngine.LegalMoves"/> / <see cref="GameEngine.Apply"/>), so it doubles as:
/// single-player opponents, server seat-fill, and an AI-vs-AI soak harness for the rules engine.
/// Card targets are mostly left to the engine, which fills open choices sensibly for the player.
///
/// Determinism: choices are made by stable ordering only (no RNG), so a game seed plus
/// AI-controlled seats reproduces an identical game — see the determinism tests.
/// </summary>
public static class HeuristicAi
{
    /// <summary>Cards worth cancelling with Geis / The Dagda.</summary>
    private static readonly HashSet<string> WorthCancelling = new()
    {
        "action.conquest", "action.new_alliance", "action.migration", "action.warlord", "action.citadel",
        "action.sanctuary", "action.craftsmen_peasants", "epic.balors_eye", "epic.the_otherworld",
        "epic.manannans_horses", "epic.nuada_silverhand", "epic.the_morrigan", "epic.maeves_wealth",
        "epic.eriu", "epic.dagdas_harp", "advantage.plains", "advantage.misty_lands",
    };

    /// <summary>Chooses a complete move for whichever player the engine is waiting on.</summary>
    public static Move ChooseMove(GameEngine e)
    {
        var pending = e.Pending ?? throw new InvalidOperationException("No pending decision for the AI.");
        var legal = e.LegalMoves();
        if (legal.Count == 0) throw new InvalidOperationException("No legal moves for the AI.");
        var me = e.State.PlayerById(pending.PlayerId)!;

        return pending.Kind switch
        {
            PendingKind.Draft => DraftPick(e, legal),
            PendingKind.SeasonTurn => SeasonMove(e, me, legal),
            PendingKind.ClashShelter => Prefer(legal, MoveType.ClashShelter),       // always take cover
            PendingKind.ClashManeuver => Maneuver(e, me, legal),
            PendingKind.AttackResponse => AttackResponse(e, me, legal),
            PendingKind.Reaction => Reaction(e, me, legal),
            _ => legal[0],
        };
    }

    private static Move Prefer(IReadOnlyList<Move> legal, MoveType type)
        => legal.FirstOrDefault(m => m.Type == type) ?? legal[0];

    private static string? Effect(GameEngine e, string? cardId)
        => cardId is not null && e.Data.TryGetCard(cardId, out var d) ? d.ResolvedEffectId : null;

    // ------------------------------------------------------------------- draft

    private static Move DraftPick(GameEngine e, IReadOnlyList<Move> legal)
        => legal.Where(m => m.CardId is not null)
               .OrderByDescending(m => CardValue.Of(Effect(e, m.CardId) ?? m.CardId!))
               .FirstOrDefault() ?? legal[0];

    // ------------------------------------------------------------------ season

    private static Move SeasonMove(GameEngine e, PlayerState me, IReadOnlyList<Move> legal)
    {
        // 1) If we can stake a claim to the throne, do it.
        var pretender = legal.FirstOrDefault(m => m.Type == MoveType.TakePretender);
        if (pretender is not null) return pretender;

        // 2) Play the most valuable card that would do something useful now.
        var play = legal.Where(m => m.Type == MoveType.PlayCard && m.CardId is not null && Useful(e, me, m.CardId!))
            .OrderByDescending(m => CardValue.Of(Effect(e, m.CardId)!))
            .FirstOrDefault();
        if (play is not null) return play;

        // 3) Otherwise pass if allowed.
        var pass = legal.FirstOrDefault(m => m.Type == MoveType.Pass);
        if (pass is not null) return pass;

        // 4) Forced to act (the Brenn must open): play the least valuable card.
        return legal.Where(m => m.Type == MoveType.PlayCard && Effect(e, m.CardId) != "advantage.moor")
                   .OrderBy(m => CardValue.Of(Effect(e, m.CardId) ?? "")).FirstOrDefault()
               ?? legal[0];
    }

    /// <summary>Whether playing this card as our Season turn would achieve something now.</summary>
    private static bool Useful(GameEngine e, PlayerState me, string cardId)
    {
        var st = e.State;
        var present = st.Territories.Values.Where(t => t.IsPresent(me.Color)).ToList();
        bool Opp(TerritoryState t) => t.Clans.Any(kv => kv.Key != me.Color && kv.Value > 0);
        var reserve = me.ClanReserve > 0;
        var tilesLeft = st.Territories.Count < e.Data.Territories.Count;
        var canMove = present.Any(t => t.ClansOf(me.Color) >= 2 && t.Adjacent.Count > 0);
        var epicsInHand = me.Hand.Count(c => e.IsCardType(c, CardType.EpicTale));

        return Effect(e, cardId) switch
        {
            "action.new_clans" or "epic.children_of_dana" or "epic.stone_of_fal" => reserve && present.Count > 0,
            "action.sanctuary" => present.Count > 0 && st.SanctuariesRemaining > 0,
            "action.citadel" => present.Any(t => t.DefinitionId != "territory.swamp") && st.CitadelsRemaining > 0,
            "action.craftsmen_peasants" => reserve && present.Any(t => t.TotalCitadels > 0),
            "action.festival" => reserve && present.Any(t => t.Sanctuaries > 0),
            "action.exploration" or "epic.tailtus_land" => reserve && tilesLeft,
            "action.conquest" or "action.migration" or "action.emissaries" or "action.scouts_spies"
                or "epic.manannans_horses" => canMove,
            "advantage.plains" => e.TerritoryOfKind("territory.plains") is { } pl && pl.ClansOf(me.Color) >= 2,
            "action.new_alliance" => reserve && present.Count > 0,
            "action.bard" or "action.master_craftsman" or "epic.tuans_memory" => true,
            "action.druid" => st.ActionDiscard.Any(c => Effect(e, c) != "action.druid"),
            "action.warlord" or "epic.the_morrigan" =>
                st.Territories.Values.Any(t => Opp(t) && t.ClansOf(me.Color) > t.Clans.Where(kv => kv.Key != me.Color).Max(kv => kv.Value)),
            "epic.balors_eye" => st.Territories.Values.Any(Opp),
            "epic.the_otherworld" => present.Any(t => t.Sanctuaries > 0),
            "epic.eriu" => reserve && present.Any(t => t.Sanctuaries > 0),
            "epic.kernunos_sanctuary" => reserve && st.SanctuariesRemaining > 0 && present.Any(t => t.Sanctuaries == 0),
            "epic.dagdas_harp" => reserve && epicsInHand >= 2,
            "epic.champions_share" => st.SetAsideActionCard is not null,
            "epic.breas_tyranny" => present.Any(Opp),
            "epic.maeves_wealth" => st.Players.Any(o => o != me && e.ActionCardsOf(o).Count > 0),
            "epic.nuada_silverhand" => reserve && st.Territories.Values.Any(t => t.Chieftain() == me.Color && Opp(t)),
            "epic.deirdres_beauty" => st.Players.Any(o => o != me && o.Hand.Any(c => e.IsCardType(c, CardType.EpicTale)))
                                      && present.Sum(t => t.ClansOf(me.Color)) >= 4,
            "advantage.misty_lands" => e.ActionCardsOf(me).Count >= 2,
            "advantage.moor" => false,
            _ => false, // no-effect cards (Swamp, provisional expansion cards): only when forced
        };
    }

    // ------------------------------------------------------------------- clash

    private static Move Maneuver(GameEngine e, PlayerState me, IReadOnlyList<Move> legal)
    {
        var clash = e.State.ActiveClash!;
        var t = e.State.Territories[clash.TerritoryId];
        int Exposed(PlayerState p) => t.ClansOf(p.Color) - clash.Sheltered.GetValueOrDefault(p.Color);
        var mine = Exposed(me);
        var strongest = e.State.Players.Where(p => p != me).Select(Exposed).DefaultIfEmpty(0).Max();
        Move? Card(string effect) => legal.FirstOrDefault(m => m.Type == MoveType.PlayCard && Effect(e, m.CardId) == effect);

        if (Card("epic.tale_of_cuchulain") is { } cu) return cu;
        if (mine < strongest && Card("epic.ogmas_eloquence") is { } ogma) return ogma;
        if (mine <= strongest && Card("epic.battle_of_moytura") is { } moy) return moy;

        // Hit the opponent with the most exposed clans (with Iron Mine if we have it).
        var attacks = legal.Where(m => m.Type == MoveType.Attack)
            .OrderByDescending(m => Exposed(e.State.PlayerById(m.TargetPlayerId!)!))
            .ThenByDescending(m => m.CardId is not null).ToList();
        if (attacks.Count > 0 && mine >= strongest) return attacks[0];
        if (mine < strongest && legal.FirstOrDefault(m => m.Type == MoveType.Withdraw) is { } w) return w;
        return attacks.FirstOrDefault() ?? Prefer(legal, MoveType.EndClash);
    }

    private static Move AttackResponse(GameEngine e, PlayerState me, IReadOnlyList<Move> legal)
    {
        foreach (var eff in new[] { "advantage.hills", "epic.dagdas_club", "epic.diarmuid_grainne", "epic.dagdas_cauldron" })
            if (legal.FirstOrDefault(m => m.Type == MoveType.PlayCard && Effect(e, m.CardId) == eff) is { } card) return card;
        // Keep the last clan there if an Action card can pay instead.
        var clash = e.State.ActiveClash!;
        var here = e.State.Territories[clash.TerritoryId].ClansOf(me.Color);
        if (here <= 1 && legal.FirstOrDefault(m => m.Type == MoveType.AttackDiscardCard) is { } discard) return discard;
        return Prefer(legal, MoveType.AttackRemoveClan);
    }

    // ---------------------------------------------------------------- triskels

    private static Move Reaction(GameEngine e, PlayerState me, IReadOnlyList<Move> legal)
    {
        var w = e.State.Reaction!;
        var pass = legal.First(m => m.Type == MoveType.Pass);
        foreach (var m in legal.Where(m => m.Type == MoveType.PlayCard))
        {
            var eff = Effect(e, m.CardId);
            var play = eff switch
            {
                "action.geis" or "epic.the_dagda" => w.SubjectCardId is { } s && WorthCancelling.Contains(Effect(e, s) ?? ""),
                "advantage.stone_circle" => e.TerritoryOfKind("territory.stone_circle") is { } sc && sc.ClansOf(me.Color) >= 2,
                "advantage.highlands" => true,
                _ => true, // the rest are pure gains for the player
            };
            if (!play) continue;
            if (eff == "advantage.highlands") return m with { TargetPlayerId = me.PlayerId };
            return m;
        }
        return pass;
    }
}
