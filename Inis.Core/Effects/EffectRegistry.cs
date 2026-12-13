using Inis.Core.Data;
using Inis.Core.Model;
using Inis.Core.Moves;
using Inis.Core.Rules;

namespace Inis.Core.Effects;

/// <summary>Signature of a card-effect handler. Reads targets from the move and mutates via the engine.</summary>
public delegate void EffectHandler(GameEngine engine, PlayerState player, CardDefinition card, Move move);

/// <summary>
/// The Season halves of every card. A move only has to carry what the player chose (usually the
/// territory they tapped, <see cref="Move.TerritoryId"/>); anything left open is filled in with a
/// sensible choice for that player, so a one-tap play always does something useful. Triskel halves
/// live in the engine (<c>GameEngine.Cards.cs</c>) because they depend on when they are played.
/// Cards with no modelled Season effect (Triskel-only cards, the provisional expansion cards) are
/// a legal no-op: the rules allow playing a card for no effect.
/// </summary>
public static class EffectRegistry
{
    private static readonly Dictionary<string, EffectHandler> Handlers = Build();

    public static void Resolve(GameEngine engine, PlayerState player, CardDefinition card, Move move)
    {
        if (Handlers.TryGetValue(card.ResolvedEffectId, out var handler)) handler(engine, player, card, move);
    }

    /// <summary>True if a handler is registered for the given effect id (every card has one).</summary>
    public static bool HasHandler(string effectId) => Handlers.ContainsKey(effectId);

    private static Dictionary<string, EffectHandler> Build()
    {
        var map = new Dictionary<string, EffectHandler>
        {
            // ----- Action cards (Season halves) -----
            ["action.bard"] = (e, p, c, m) => e.DrawEpic(p),
            ["action.citadel"] = Citadel,
            ["action.conquest"] = Conquest,
            ["action.craftsmen_peasants"] = CraftsmenPeasants,
            ["action.druid"] = Druid,
            ["action.exploration"] = Exploration,
            ["action.festival"] = Festival,
            ["action.master_craftsman"] = MasterCraftsman,
            ["action.migration"] = Migration,
            ["action.new_alliance"] = NewAlliance,
            ["action.new_clans"] = NewClans,
            ["action.sanctuary"] = Sanctuary,
            ["action.scouts_spies"] = ScoutsAndSpies,
            ["action.warlord"] = Warlord,
            ["action.emissaries"] = Emissaries,
            ["action.clans_harmony"] = ClansHarmony,

            // ----- Advantage cards (Season ones) -----
            ["advantage.misty_lands"] = MistyLands,
            ["advantage.plains"] = PlainsAdvantage,
            ["advantage.swamp"] = NoOp,

            // ----- Epic Tales (Season ones) -----
            ["epic.eriu"] = Eriu,
            ["epic.kernunos_sanctuary"] = KernunosSanctuary,
            ["epic.the_otherworld"] = TheOtherworld,
            ["epic.balors_eye"] = BalorsEye,
            ["epic.deirdres_beauty"] = DeirdresBeauty,
            ["epic.dagdas_harp"] = DagdasHarp,
            ["epic.tuans_memory"] = (e, p, c, m) => e.DrawEpicsKeepOne(p, 3, m.CardIds?.FirstOrDefault()),
            ["epic.the_morrigan"] = TheMorrigan,
            ["epic.champions_share"] = ChampionsShare,
            ["epic.stone_of_fal"] = StoneOfFal,
            ["epic.tailtus_land"] = TailtusLand,
            ["epic.breas_tyranny"] = BreasTyranny,
            ["epic.manannans_horses"] = ManannansHorses,
            ["epic.children_of_dana"] = ChildrenOfDana,
            ["epic.maeves_wealth"] = MaevesWealth,
            ["epic.nuada_silverhand"] = NuadaSilverhand,
        };

        // Guarantee one handler per card definition: fill any gaps with the legal no-op.
        foreach (var c in GameData.Default.Cards)
            map.TryAdd(c.ResolvedEffectId, NoOp);
        return map;
    }

    // ------------------------------------------------------------- targeting

    private static IEnumerable<TerritoryState> All(GameEngine e) =>
        e.State.Territories.Values.OrderBy(t => t.InstanceId, StringComparer.Ordinal);

    private static IEnumerable<TerritoryState> Present(GameEngine e, PlayerState p) => All(e).Where(t => t.IsPresent(p.Color));

    private static IEnumerable<TerritoryState> Adjacent(GameEngine e, TerritoryState t) =>
        t.Adjacent.Select(id => e.State.Territories[id]).OrderBy(x => x.InstanceId, StringComparer.Ordinal);

    private static bool HasOpponents(TerritoryState t, PlayerState p) => t.Clans.Any(kv => kv.Key != p.Color && kv.Value > 0);

    /// <summary>The tapped territory if it satisfies <paramref name="ok"/>, else the best one that does.</summary>
    private static TerritoryState? Pick(GameEngine e, Move m, Func<TerritoryState, bool> ok,
        Func<TerritoryState, int>? score = null, string? explicitId = null)
    {
        var chosen = e.Territory(explicitId ?? m.TerritoryId);
        if (chosen is not null && ok(chosen)) return chosen;
        var options = All(e).Where(ok);
        return score is null ? options.FirstOrDefault() : options.OrderByDescending(score).FirstOrDefault();
    }

    /// <summary>Clans worth moving out of a territory: all but one where you lead or stand alone; else all.</summary>
    private static int Spare(TerritoryState t, PlayerState p)
    {
        var mine = t.ClansOf(p.Color);
        if (mine <= 1) return mine;
        return t.Chieftain() == p.Color || !HasOpponents(t, p) ? mine - 1 : mine;
    }

    /// <summary>How attractive moving into <paramref name="t"/> is: new ground first, then contested ground you can win.</summary>
    private static int DestinationScore(TerritoryState t, PlayerState p) =>
        (t.IsPresent(p.Color) ? 0 : 100) + (HasOpponents(t, p) ? 10 : 30) + t.Sanctuaries * 5 - t.TotalClans;

    // ---------------------------------------------------------------- actions

    private static void Citadel(GameEngine e, PlayerState p, CardDefinition c, Move m)
    {
        var t = Pick(e, m, x => x.IsPresent(p.Color) && x.DefinitionId != "territory.swamp",
            x => (x.Citadels == 0 ? 10 : 0) + (AdvantageFree(e, x) ? 20 : 0) + x.ClansOf(p.Color));
        if (t is null) return;
        e.BuildCitadel(t);
        // Take this territory's Advantage card unless it has been played this round.
        var adv = e.Data.Territory(t.DefinitionId).AdvantageCardId;
        if (adv is null || !AdvantageFree(e, t) || p.Hand.Contains(adv)) return;
        foreach (var other in e.State.Players) other.Hand.Remove(adv);
        e.TakeAdvantage(p, adv);
    }

    private static bool AdvantageFree(GameEngine e, TerritoryState t)
        => e.Data.Territory(t.DefinitionId).AdvantageCardId is { } adv && !e.State.PlayedAdvantages.Contains(adv);

    private static void Conquest(GameEngine e, PlayerState p, CardDefinition c, Move m)
    {
        // Destination: the tapped territory (or the best one next to your clans).
        bool Reachable(TerritoryState t) => Adjacent(e, t).Any(a => a.ClansOf(p.Color) > 0);
        var to = Pick(e, m, Reachable, t => DestinationScore(t, p), m.ToTerritoryId);
        if (to is null) return;
        var sources = Adjacent(e, to).Where(a => a.ClansOf(p.Color) > 0).ToList();
        if (e.Territory(m.FromTerritoryId) is { } only && sources.Contains(only)) sources = new() { only };
        var moved = 0;
        foreach (var from in sources)
        {
            var n = m.Amount > 0 && sources.Count == 1 ? m.Amount : Spare(from, p);
            moved += Math.Min(n, from.ClansOf(p.Color));
            e.MoveClans(p, from, to, n, startClash: false);
        }
        if (moved == 0 && sources.OrderByDescending(s => s.ClansOf(p.Color)).FirstOrDefault() is { } fallback)
            e.MoveClans(p, fallback, to, 1, startClash: false);
        if (to.IsPresent(p.Color) && HasOpponents(to, p)) e.StartClash(to.InstanceId, p.PlayerId);
    }

    private static void CraftsmenPeasants(GameEngine e, PlayerState p, CardDefinition c, Move m)
    {
        foreach (var t in Present(e, p).ToList())
            if (t.TotalCitadels > 0) e.PlaceClans(p, t, t.TotalCitadels);
    }

    private static void Druid(GameEngine e, PlayerState p, CardDefinition c, Move m)
    {
        var options = e.State.ActionDiscard.Where(x => e.EffectOf(x) != "action.druid").ToList();
        var pick = m.CardIds?.FirstOrDefault(options.Contains) ?? CardValue.BestOf(options);
        if (pick is null || !e.State.ActionDiscard.Remove(pick)) return;
        p.Hand.Add(pick);
        e.EmitEvent("TookBack", p.PlayerId, pick);
    }

    private static void Exploration(GameEngine e, PlayerState p, CardDefinition c, Move m)
    {
        var anchor = e.Territory(m.TerritoryId) ?? Present(e, p).FirstOrDefault() ?? All(e).FirstOrDefault();
        if (anchor is null) return;
        var tile = AddTile(e, anchor);
        if (tile is not null) e.PlaceClans(p, tile, 1);
    }

    /// <summary>Draws a territory tile and places it touching <paramref name="anchor"/> and at least one more.</summary>
    internal static TerritoryState? AddTile(GameEngine e, TerritoryState anchor)
    {
        var inPlay = e.State.Territories.Values.Select(t => t.DefinitionId).ToHashSet();
        var pool = GameData.Default.Territories.Where(d => !inPlay.Contains(d.Id)).ToList();
        if (pool.Count == 0) return null;
        var nextDef = pool[e.NextRandom(pool.Count)];

        var inst = new TerritoryState { InstanceId = $"T{e.State.Territories.Count}", DefinitionId = nextDef.Id };
        var placed = e.State.Territories.Values.ToList();
        if (placed.All(t => t.HasHex))
            HexGrid.Place(inst, HexGrid.PickFreeHex(placed, anchor), placed);
        else
        {
            // Legacy state without hex positions: link to the anchor and one more tile.
            inst.Adjacent.Add(anchor.InstanceId);
            anchor.Adjacent.Add(inst.InstanceId);
            var second = placed.FirstOrDefault(t => t != anchor);
            if (second is not null) { inst.Adjacent.Add(second.InstanceId); second.Adjacent.Add(inst.InstanceId); }
        }
        e.State.Territories[inst.InstanceId] = inst;
        e.EmitEvent("TerritoryAdded", territoryId: inst.InstanceId);
        return inst;
    }

    private static void Festival(GameEngine e, PlayerState p, CardDefinition c, Move m)
    {
        var t = Pick(e, m, x => x.IsPresent(p.Color) && x.Sanctuaries > 0);
        if (t is null) return;
        t.HasFestival = true;
        e.PlaceClans(p, t, 1);
        e.EmitEvent("Festival", p.PlayerId, territoryId: t.InstanceId);
    }

    private static void MasterCraftsman(GameEngine e, PlayerState p, CardDefinition c, Move m)
    {
        // Discard one card if you can (your choice, else your least useful Action card), then draw a tale.
        var discard = m.CardIds?.FirstOrDefault(p.Hand.Contains) ?? CardValue.Worst(e.ActionCardsOf(p));
        if (discard is not null && p.Hand.Remove(discard))
        {
            if (e.IsCardType(discard, CardType.EpicTale)) e.State.EpicDiscard.Add(discard);
            else if (e.IsCardType(discard, CardType.Advantage)) e.State.PlayedAdvantages.Add(discard);
            else e.State.ActionDiscard.Add(discard);
            e.EmitEvent("Discarded", p.PlayerId);
        }
        e.DrawEpic(p);
    }

    private static void Migration(GameEngine e, PlayerState p, CardDefinition c, Move m)
    {
        // Source: the tapped territory where you are present (or your best-stocked one); spread outward.
        var from = Pick(e, m, x => x.ClansOf(p.Color) > 0 && x.Adjacent.Count > 0, x => Spare(x, p) * 10 + x.ClansOf(p.Color), m.FromTerritoryId);
        if (from is null) return;
        MoveOut(e, p, from, m, m.Amount > 0 ? m.Amount : Spare(from, p));
    }

    /// <summary>Moves up to <paramref name="amount"/> clans out of <paramref name="from"/>, to the chosen or best neighbours.</summary>
    private static void MoveOut(GameEngine e, PlayerState p, TerritoryState from, Move m, int amount, bool clash = true)
    {
        amount = Math.Min(amount, from.ClansOf(p.Color));
        if (amount <= 0) return;
        var dests = Adjacent(e, from).ToList();
        if (e.Territory(m.ToTerritoryId) is { } to && dests.Contains(to)) dests = new() { to };
        else dests = dests.OrderByDescending(t => DestinationScore(t, p)).ThenBy(t => t.InstanceId, StringComparer.Ordinal).ToList();
        if (dests.Count == 0) return;

        // One clan to each new territory first (Land), then the rest to the best destination.
        var touched = new List<TerritoryState>();
        foreach (var d in dests.Where(d => !d.IsPresent(p.Color)))
        {
            if (amount <= 0 || dests.Count == 1) break;
            e.MoveClans(p, from, d, 1, startClash: false);
            touched.Add(d);
            amount--;
        }
        if (amount > 0)
        {
            e.MoveClans(p, from, dests[0], amount, startClash: false);
            if (!touched.Contains(dests[0])) touched.Add(dests[0]);
        }
        if (!clash) return;
        foreach (var d in touched)
            if (d.IsPresent(p.Color) && HasOpponents(d, p)) e.StartClash(d.InstanceId, p.PlayerId);
    }

    private static void NewAlliance(GameEngine e, PlayerState p, CardDefinition c, Move m)
    {
        if (p.ClanReserve <= 0) return;
        bool CanReplace(TerritoryState t, ClanColor victim) => victim != p.Color && t.ClansOf(victim) >= 2;
        var t = Pick(e, m, x => x.IsPresent(p.Color),
            x => x.Clans.Keys.Any(v => CanReplace(x, v)) ? 100 + x.Clans.Where(kv => kv.Key != p.Color).Max(kv => kv.Value) : 0);
        if (t is null) return;
        var victimColor = m.TargetColor is { } tc && CanReplace(t, tc) ? tc
            : t.Clans.Where(kv => CanReplace(t, kv.Key)).OrderByDescending(kv => kv.Value).Select(kv => (ClanColor?)kv.Key).FirstOrDefault();
        if (victimColor is { } v) e.RemoveClan(t, v);
        e.PlaceClans(p, t, 1);
    }

    private static void NewClans(GameEngine e, PlayerState p, CardDefinition c, Move m)
    {
        if (e.Territory(m.TerritoryId) is { } t && t.IsPresent(p.Color)) { e.PlaceClans(p, t, 2); return; }
        // No choice made: shore up your two weakest holdings.
        for (var i = 0; i < 2; i++)
            if (e.WeakestPresent(p) is { } w) e.PlaceClans(p, w, 1);
    }

    private static void Sanctuary(GameEngine e, PlayerState p, CardDefinition c, Move m)
    {
        var t = Pick(e, m, x => x.IsPresent(p.Color), x => (x.Chieftain() == p.Color ? 10 : 0) - x.Sanctuaries * 3);
        if (t is null) return;
        e.BuildSanctuary(t);
        e.DrawEpic(p);
    }

    private static void ScoutsAndSpies(GameEngine e, PlayerState p, CardDefinition c, Move m)
    {
        var target = e.State.PlayerById(m.TargetPlayerId ?? "") is { } x && x != p ? x
            : e.State.Players.Where(o => o != p).OrderByDescending(o => e.ActionCardsOf(o).Count).First();
        e.RevealHand(p, target, CardType.Action);
        // Then an optional move into the tapped territory (or out of it, if it is yours and nothing feeds it).
        var tapped = e.Territory(m.ToTerritoryId ?? m.TerritoryId);
        if (tapped is null) return;
        var feeder = e.Territory(m.FromTerritoryId) is { } f && f.Adjacent.Contains(tapped.InstanceId) ? f
            : Adjacent(e, tapped).Where(a => a.ClansOf(p.Color) > 0).OrderByDescending(a => Spare(a, p)).FirstOrDefault();
        if (feeder is not null)
        {
            e.MoveClans(p, feeder, tapped, m.Amount > 0 ? m.Amount : Math.Max(1, Spare(feeder, p)));
            return;
        }
        if (tapped.ClansOf(p.Color) > 0) MoveOut(e, p, tapped, m with { ToTerritoryId = null }, Spare(tapped, p));
    }

    private static void Warlord(GameEngine e, PlayerState p, CardDefinition c, Move m)
    {
        var t = Pick(e, m, x => x.IsPresent(p.Color) && HasOpponents(x, p),
            x => x.ClansOf(p.Color) - x.Clans.Where(kv => kv.Key != p.Color).Sum(kv => kv.Value));
        if (t is not null) e.StartClash(t.InstanceId, p.PlayerId);
    }

    private static void Emissaries(GameEngine e, PlayerState p, CardDefinition c, Move m)
    {
        // One clan, never a clash: into the tapped territory from a neighbour, or out of it.
        var tapped = e.Territory(m.ToTerritoryId ?? m.TerritoryId);
        TerritoryState? from = e.Territory(m.FromTerritoryId), to = null;
        if (tapped is not null && from is null)
        {
            from = Adjacent(e, tapped).Where(a => a.ClansOf(p.Color) > 0).OrderByDescending(a => Spare(a, p)).FirstOrDefault();
            if (from is not null) to = tapped;
            else if (tapped.ClansOf(p.Color) > 0) from = tapped;
        }
        else to = tapped;
        from ??= Present(e, p).OrderByDescending(x => Spare(x, p)).FirstOrDefault();
        if (from is null) return;
        to ??= Adjacent(e, from).OrderByDescending(t => DestinationScore(t, p)).FirstOrDefault();
        if (to is null || !from.Adjacent.Contains(to.InstanceId)) return;
        e.MoveClans(p, from, to, 1, startClash: false);
    }

    private static void ClansHarmony(GameEngine e, PlayerState p, CardDefinition c, Move m)
    {
        // Seasons of Inis (provisional): add a clan to a territory you share with another player.
        var t = Pick(e, m, x => x.IsPresent(p.Color) && HasOpponents(x, p));
        if (t is not null) e.PlaceClans(p, t, m.Amount > 0 ? m.Amount : 1);
    }

    // -------------------------------------------------------------- advantages

    private static void MistyLands(GameEngine e, PlayerState p, CardDefinition c, Move m)
    {
        // Discard Action cards (your choice, else your least useful one), draw that many tales, keep one.
        var chosen = m.CardIds?.Where(x => p.Hand.Contains(x) && e.IsCardType(x, CardType.Action)).Distinct().ToList();
        if (chosen is null || chosen.Count == 0)
            chosen = CardValue.Worst(e.ActionCardsOf(p)) is { } w ? new List<string> { w } : new List<string>();
        if (chosen.Count == 0) return;
        foreach (var x in chosen) { p.Hand.Remove(x); e.State.ActionDiscard.Add(x); }
        e.EmitEvent("Discarded", p.PlayerId, detail: chosen.Count.ToString());
        e.DrawEpicsKeepOne(p, chosen.Count);
    }

    private static void PlainsAdvantage(GameEngine e, PlayerState p, CardDefinition c, Move m)
    {
        var plains = e.TerritoryOfKind("territory.plains");
        if (plains is null || plains.ClansOf(p.Color) == 0) return;
        MoveOut(e, p, plains, m, m.Amount > 0 ? m.Amount : Spare(plains, p));
    }

    // -------------------------------------------------------------- epic tales

    private static void Eriu(GameEngine e, PlayerState p, CardDefinition c, Move m)
    {
        var placed = 0;
        foreach (var t in Present(e, p).Where(t => t.Sanctuaries > 0).OrderBy(t => t.ClansOf(p.Color)).ToList())
        {
            if (placed >= 3) break;
            e.PlaceClans(p, t, 1);
            placed++;
        }
    }

    private static void KernunosSanctuary(GameEngine e, PlayerState p, CardDefinition c, Move m)
    {
        var t = Pick(e, m, x => x.IsPresent(p.Color) && x.Sanctuaries == 0, x => x.Chieftain() == p.Color ? 10 : 0);
        if (t is null) return;
        e.PlaceClans(p, t, 1);
        e.BuildSanctuary(t);
    }

    private static void TheOtherworld(GameEngine e, PlayerState p, CardDefinition c, Move m)
    {
        var t = Pick(e, m, x => x.IsPresent(p.Color) && x.Sanctuaries > 0, x => x.Sanctuaries * 10 + (HasOpponents(x, p) ? 5 : 0));
        if (t is null) return;
        var uses = Math.Min(3, t.Sanctuaries);
        for (var i = 0; i < uses; i++)
        {
            // Knock out the strongest rival first, else reinforce.
            var rival = t.Clans.Where(kv => kv.Key != p.Color && kv.Value > 0)
                .OrderByDescending(kv => kv.Value).Select(kv => (ClanColor?)kv.Key).FirstOrDefault();
            if (m.TargetColor is { } tc && t.ClansOf(tc) > 0 && tc != p.Color) rival = tc;
            if (rival is { } r) e.RemoveClan(t, r);
            else e.PlaceClans(p, t, 1);
        }
    }

    private static void BalorsEye(GameEngine e, PlayerState p, CardDefinition c, Move m)
    {
        // The tapped territory's strongest rival, else the rival lead you'd most like to break.
        var t = e.Territory(m.TerritoryId);
        if (t is null || t.TotalClans == 0 || (m.TargetColor is null && !HasOpponents(t, p)))
            t = All(e).Where(x => HasOpponents(x, p))
                .OrderByDescending(x => x.Chieftain() is { } ch && ch != p.Color ? 1 : 0)
                .ThenBy(x => x.Clans.Where(kv => kv.Key != p.Color).Max(kv => kv.Value))
                .FirstOrDefault() ?? t;
        if (t is null) return;
        var victim = m.TargetColor is { } tc && t.ClansOf(tc) > 0 ? tc
            : t.Clans.Where(kv => kv.Key != p.Color && kv.Value > 0).OrderByDescending(kv => kv.Value).Select(kv => (ClanColor?)kv.Key).FirstOrDefault();
        if (victim is { } v) e.RemoveClan(t, v);
    }

    private static void DeirdresBeauty(GameEngine e, PlayerState p, CardDefinition c, Move m)
    {
        // Each opponent reveals a random Epic Tale; keep the best, discard the rest.
        var revealed = new List<string>();
        foreach (var o in e.State.Players.Where(o => o != p))
        {
            var tales = o.Hand.Where(x => e.IsCardType(x, CardType.EpicTale)).ToList();
            if (tales.Count == 0) continue;
            var card = tales[e.NextRandom(tales.Count)];
            o.Hand.Remove(card);
            revealed.Add(card);
            e.EmitEvent("RevealedEpic", o.PlayerId, card);
        }
        if (revealed.Count > 0)
        {
            var keep = m.CardIds?.FirstOrDefault(revealed.Contains) ?? CardValue.BestOf(revealed)!;
            foreach (var x in revealed.Where(x => x != keep)) e.State.EpicDiscard.Add(x);
            p.Hand.Add(keep);
            e.EmitEvent("TookEpic", p.PlayerId, keep);
        }
        // Then lose one of your own clans (where it hurts least).
        var own = Pick(e, m, x => x.ClansOf(p.Color) > 0, x => x.ClansOf(p.Color) - (x.Chieftain() == p.Color ? 0 : 5),
            m.FromTerritoryId);
        if (own is not null) e.RemoveClan(own, p.Color);
    }

    private static void DagdasHarp(GameEngine e, PlayerState p, CardDefinition c, Move m)
    {
        var n = Math.Min(3, p.Hand.Count(x => e.IsCardType(x, CardType.EpicTale)));
        for (var i = 0; i < n; i++)
        {
            var t = e.Territory(m.TerritoryId) is { } x && x.IsPresent(p.Color) ? x : e.WeakestPresent(p);
            if (t is null) break;
            e.PlaceClans(p, t, 1);
        }
    }

    private static void TheMorrigan(GameEngine e, PlayerState p, CardDefinition c, Move m)
    {
        if (m.Amount == 1)
        {
            e.State.Direction = e.State.Direction == TurnDirection.Clockwise ? TurnDirection.CounterClockwise : TurnDirection.Clockwise;
            e.EmitEvent("TurnOrderReversed", p.PlayerId);
        }
        var t = Pick(e, m, x => x.Clans.Count(kv => kv.Value > 0) >= 2,
            x => (x.IsPresent(p.Color) ? 10 : 0) + x.ClansOf(p.Color) - x.Clans.Where(kv => kv.Key != p.Color).Sum(kv => kv.Value));
        if (t is null) return;
        var instigator = e.State.PlayerById(m.TargetPlayerId ?? "") is { } who && t.IsPresent(who.Color) ? who
            : t.IsPresent(p.Color) ? p : e.State.Players.First(x => t.IsPresent(x.Color));
        e.StartClash(t.InstanceId, instigator.PlayerId);
    }

    private static void ChampionsShare(GameEngine e, PlayerState p, CardDefinition c, Move m)
    {
        if (e.State.SetAsideActionCard is not { } aside) return;
        e.State.SetAsideActionCard = null;
        p.Hand.Add(aside);
        e.EmitEvent("TookSetAside", p.PlayerId, aside);
    }

    private static void StoneOfFal(GameEngine e, PlayerState p, CardDefinition c, Move m)
    {
        var capital = e.Territory(e.State.CapitalInstanceId);
        if (capital is not null) e.PlaceClans(p, capital, m.Amount is > 0 and <= 2 ? m.Amount : 2);
    }

    private static void TailtusLand(GameEngine e, PlayerState p, CardDefinition c, Move m)
    {
        var anchor = e.Territory(m.TerritoryId) ?? Present(e, p).OrderByDescending(t => t.ClansOf(p.Color)).FirstOrDefault() ?? All(e).FirstOrDefault();
        if (anchor is null) return;
        var tile = AddTile(e, anchor);
        if (tile is null) return;
        // Then you may move one clan in from a neighbour (one you can spare).
        var feeder = Adjacent(e, tile).Where(a => a.ClansOf(p.Color) >= 2).OrderByDescending(a => a.ClansOf(p.Color)).FirstOrDefault()
                     ?? Adjacent(e, tile).FirstOrDefault(a => a.ClansOf(p.Color) > 0);
        if (feeder is not null) e.MoveClans(p, feeder, tile, 1, startClash: false);
    }

    private static void BreasTyranny(GameEngine e, PlayerState p, CardDefinition c, Move m)
    {
        var t = Pick(e, m, x => x.IsPresent(p.Color) && HasOpponents(x, p) && x.Adjacent.Count > 0,
            x => x.Clans.Where(kv => kv.Key != p.Color).Max(kv => kv.Value) - x.ClansOf(p.Color), m.FromTerritoryId);
        if (t is null) return;
        var victim = m.TargetColor is { } tc && tc != p.Color && t.ClansOf(tc) > 0 ? tc
            : t.Clans.Where(kv => kv.Key != p.Color && kv.Value > 0).OrderByDescending(kv => kv.Value).First().Key;
        var to = e.Territory(m.ToTerritoryId) is { } d && t.Adjacent.Contains(d.InstanceId) ? d
            : Adjacent(e, t).OrderBy(x => x.IsPresent(p.Color) ? 1 : 0).ThenBy(x => x.TotalClans).First();
        t.AddClans(victim, -1);
        to.AddClans(victim, 1);
        e.EmitEvent("ClansMoved", e.State.PlayerByColor(victim)?.PlayerId, territoryId: to.InstanceId, detail: "1");
    }

    private static void ManannansHorses(GameEngine e, PlayerState p, CardDefinition c, Move m)
    {
        // Up to three clans from one territory to any other: the tapped territory is the destination.
        var to = e.Territory(m.ToTerritoryId ?? m.TerritoryId);
        var from = e.Territory(m.FromTerritoryId) is { } f && f.ClansOf(p.Color) > 0 ? f
            : Present(e, p).Where(x => x != to).OrderByDescending(x => Spare(x, p)).ThenByDescending(x => x.ClansOf(p.Color)).FirstOrDefault();
        if (from is null) return;
        to ??= All(e).Where(x => x != from).OrderByDescending(x => DestinationScore(x, p)).FirstOrDefault();
        if (to is null || to == from) return;
        var n = Math.Min(3, m.Amount > 0 ? m.Amount : Math.Max(1, Spare(from, p)));
        e.MoveClans(p, from, to, n);
    }

    private static void ChildrenOfDana(GameEngine e, PlayerState p, CardDefinition c, Move m)
    {
        var t = e.Territory(m.TerritoryId)
                ?? All(e).OrderByDescending(x => x.IsPresent(p.Color) ? 0 : 1).ThenBy(x => x.TotalClans).FirstOrDefault();
        if (t is not null) e.PlaceClans(p, t, 1);
    }

    private static void MaevesWealth(GameEngine e, PlayerState p, CardDefinition c, Move m)
    {
        var givers = new List<PlayerState>();
        foreach (var o in e.State.Players.Where(o => o != p))
        {
            var card = CardValue.Worst(e.ActionCardsOf(o));
            if (card is null) continue;
            e.GiveCard(o, p, card);
            givers.Add(o);
        }
        foreach (var o in givers)
        {
            var back = CardValue.Worst(e.ActionCardsOf(p));
            if (back is null) break;
            e.GiveCard(p, o, back);
        }
    }

    private static void NuadaSilverhand(GameEngine e, PlayerState p, CardDefinition c, Move m)
    {
        foreach (var t in All(e).Where(t => t.Chieftain() == p.Color).ToList())
        {
            var rivals = t.Clans.Count(kv => kv.Key != p.Color && kv.Value > 0);
            if (rivals > 0) e.PlaceClans(p, t, rivals);
        }
    }

    // ----------------------------------------------------------------- fallback

    private static void NoOp(GameEngine e, PlayerState p, CardDefinition c, Move m) { /* legal: played for no effect */ }
}
