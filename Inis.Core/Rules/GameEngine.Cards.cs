using Inis.Core.Data;
using Inis.Core.Effects;
using Inis.Core.Model;
using Inis.Core.Moves;

namespace Inis.Core.Rules;

/// <summary>
/// Card play: Season plays (with Geis / The Dagda counters), the optional Triskel windows
/// (<see cref="ReactionWindow"/>), Triskel cards inside clashes and attack responses, and the
/// small card verbs effect handlers use. See docs/rules.md, "Cards &amp; timing".
/// </summary>
public sealed partial class GameEngine
{
    // ------------------------------------------------------------ card lookups

    internal string? EffectOf(string cardId) => Data.TryGetCard(cardId, out var d) ? d.ResolvedEffectId : null;

    internal bool IsCardType(string cardId, CardType type) => Data.TryGetCard(cardId, out var d) && d.Type == type;

    internal List<string> ActionCardsOf(PlayerState p) => p.Hand.Where(c => IsCardType(c, CardType.Action)).ToList();

    /// <summary>The first card in <paramref name="p"/>'s hand whose effect is <paramref name="effectId"/>, or null.</summary>
    internal string? HeldCard(PlayerState p, string effectId) => p.Hand.FirstOrDefault(c => EffectOf(c) == effectId);

    internal TerritoryState? TerritoryOfKind(string definitionId)
        => State.Territories.Values.FirstOrDefault(t => t.DefinitionId == definitionId);

    internal void EmitEvent(string kind, string? playerId = null, string? cardId = null,
        string? territoryId = null, string? detail = null) => Emit(kind, playerId, cardId, territoryId, detail);

    /// <summary>True if the card may be played as <paramref name="p"/>'s Season turn right now.</summary>
    public bool CanPlayAsSeason(PlayerState p, string cardId)
    {
        if (!Data.TryGetCard(cardId, out var def) || !def.HasSeasonHalf) return false;
        return def.ResolvedEffectId switch
        {
            // Druid can't be your last Action card.
            "action.druid" => ActionCardsOf(p).Count > 1,
            // Deirdre's Beauty costs one of your clans on the board.
            "epic.deirdres_beauty" => State.Territories.Values.Any(t => t.IsPresent(p.Color)),
            _ => true,
        };
    }

    /// <summary>Moor can be played at any time on your own turn without using the turn.</summary>
    private bool CanPlayFreeLook(PlayerState p, string cardId)
        => EffectOf(cardId) == "advantage.moor" && State.Players.Any(o => o != p && o.Hand.Any(c => IsCardType(c, CardType.EpicTale)));

    /// <summary>Puts a played card where its type goes once it has been used.</summary>
    private void DiscardPlayed(string cardId)
    {
        if (!Data.TryGetCard(cardId, out var def)) return;
        switch (def.Type)
        {
            case CardType.Action: State.ActionDiscard.Add(cardId); break;
            case CardType.EpicTale: State.EpicDiscard.Add(cardId); break;
            case CardType.Advantage: State.PlayedAdvantages.Add(cardId); break;
        }
    }

    // ------------------------------------------------------------- season play

    private void PlayCard(PlayerState player, Move move)
    {
        var cid = move.CardId ?? throw new InvalidOperationException("PlayCard needs a card id.");
        Require(player.Hand.Contains(cid), "Card not in hand.");
        var def = Data.Card(cid);

        // Moor: a free look, the turn goes on.
        if (CanPlayFreeLook(player, cid))
        {
            player.Hand.Remove(cid);
            DiscardPlayed(cid);
            Emit("CardPlayed", player.PlayerId, cid);
            var target = State.PlayerById(move.TargetPlayerId ?? "") is { } t && t != player ? t
                : State.Players.Where(o => o != player).OrderByDescending(o => o.Hand.Count(c => IsCardType(c, CardType.EpicTale))).First();
            RevealHand(player, target, CardType.EpicTale);
            State.Pending = new PendingDecision { Kind = PendingKind.SeasonTurn, PlayerId = player.PlayerId };
            return;
        }

        Require(CanPlayAsSeason(player, cid), $"{def.Name} can't be played as your Season turn now.");
        State.ConsecutivePasses = 0;
        State.BrennHasOpened = true;
        player.Hand.Remove(cid);
        Emit("CardPlayed", player.PlayerId, cid);
        State.LastSeasonPlay = new SeasonPlayRecord(player.PlayerId, cid, false);

        var counters = CounterQueue(player, def);
        if (counters.Count > 0)
        {
            State.Reaction = new ReactionWindow
            {
                Trigger = ReactionTrigger.CounterPlay, Queue = counters, SubjectPlayerId = player.PlayerId,
                SubjectCardId = cid, HeldPlay = move with { PlayerId = player.PlayerId },
            };
            ContinueReaction();
            return;
        }
        ResolveSeasonPlay(player, def, move);
    }

    private void ResolveSeasonPlay(PlayerState player, CardDefinition def, Move move)
    {
        EffectRegistry.Resolve(this, player, def, move);
        DiscardPlayed(def.Id);
        if (State.Phase == GamePhase.GameOver || State.ActiveClash is not null) return; // the clash drives its own prompts
        FinishTurn();
    }

    /// <summary>Players (in turn order after the one who played) who could cancel this card.</summary>
    private List<string> CounterQueue(PlayerState subject, CardDefinition def)
    {
        var seat = State.Players.IndexOf(subject);
        return TurnOrderFrom(seat).Skip(1).Select(s => State.Players[s])
            .Where(p => CounterCard(p, def) is not null).Select(p => p.PlayerId).ToList();
    }

    private string? CounterCard(PlayerState p, CardDefinition played) => played.Type switch
    {
        CardType.Action => HeldCard(p, "action.geis"),
        CardType.EpicTale or CardType.Advantage => HeldCard(p, "epic.the_dagda"),
        _ => null,
    };

    // ---------------------------------------------------------------- turn end

    /// <summary>A Season turn's action is complete (including its clashes): offer end-of-turn Triskels, then move on.</summary>
    private void FinishTurn()
    {
        var subject = State.CurrentPlayer;
        var seat = State.CurrentPlayerIndex;
        var queue = TurnOrderFrom(seat).Select(s => State.Players[s].PlayerId).ToList();
        State.Reaction = new ReactionWindow
        {
            Trigger = ReactionTrigger.TurnEnd, Queue = queue, SubjectPlayerId = subject.PlayerId,
            SubjectCardId = State.LastSeasonPlay is { Countered: false } lp && lp.PlayerId == subject.PlayerId ? lp.CardId : null,
        };
        ContinueReaction();
    }

    private void EndTurn(string? nextPlayerId)
    {
        State.LastSeasonPlay = null;
        if (nextPlayerId is not null && State.PlayerById(nextPlayerId) is { } next)
        {
            // Oengus's Ploy: that player takes the next turn, even if the Season was about to end.
            State.ConsecutivePasses = 0;
            State.CurrentPlayerIndex = State.Players.IndexOf(next);
            StartTurn();
            return;
        }
        AdvanceSeasonTurn();
    }

    /// <summary>Prompts the current player's Season turn, applying the "no clans on the board" rule first.</summary>
    private void StartTurn()
    {
        var p = State.CurrentPlayer;
        if (!State.Territories.Values.Any(t => t.IsPresent(p.Color)) && p.ClanReserve > 0)
        {
            // A player with no clans on the island gives up a Deed (if any) and places two clans.
            if (p.Deeds > 0) { p.Deeds--; State.DeedsRemaining++; Emit("DeedLost", p.PlayerId); }
            var spot = State.Territories.Values.OrderBy(t => t.TotalClans).ThenBy(t => t.InstanceId, StringComparer.Ordinal).First();
            PlaceClans(p, spot, 2);
        }
        State.Pending = new PendingDecision { Kind = PendingKind.SeasonTurn, PlayerId = p.PlayerId };
    }

    // ----------------------------------------------------------- reaction windows

    /// <summary>The Triskel cards <paramref name="p"/> may play in the open window right now.</summary>
    public List<string> ReactionCards(PlayerState p)
    {
        var w = State.Reaction;
        var list = new List<string>();
        if (w is null) return list;
        void Offer(string effectId, bool when = true)
        {
            if (!when) return;
            var c = p.Hand.FirstOrDefault(x => EffectOf(x) == effectId && !w.Used.Contains(x));
            if (c is not null && !list.Contains(c)) list.Add(c);
        }
        var subject = State.PlayerById(w.SubjectPlayerId ?? "");
        var subjectCard = w.SubjectCardId;
        var subjectType = subjectCard is not null && Data.TryGetCard(subjectCard, out var sd) ? sd.Type : (CardType?)null;

        switch (w.Trigger)
        {
            case ReactionTrigger.CounterPlay:
                if (p != subject && !w.Countered && subjectCard is not null && CounterCard(p, Data.Card(subjectCard)) is { } counter)
                    list.Add(counter);
                break;

            case ReactionTrigger.TurnEnd:
                if (p == subject && subjectCard is not null)
                {
                    Offer("advantage.valley", p.ClanReserve > 0 && State.Territories.Values.Any(t => t.IsPresent(p.Color)));
                    Offer("advantage.cove", State.SetAsideActionCard is not null);
                    Offer("advantage.salt_mine", State.Players.Any(o => o != p && ActionCardsOf(o).Count > 0));
                    Offer("advantage.lost_vale", LostValeSource(p, null) is not null);
                    if (subjectType == CardType.EpicTale && State.EpicDiscard.Contains(subjectCard))
                    {
                        Offer("advantage.forest");
                        Offer("advantage.stone_circle", TerritoryOfKind("territory.stone_circle") is { } sc && sc.IsPresent(p.Color));
                        Offer("action.master_craftsman");
                    }
                    else if (subjectType == CardType.EpicTale) Offer("advantage.forest");
                }
                if (p != subject && subject is not null)
                {
                    Offer("epic.lug_samildanach", subjectType == CardType.Action && subjectCard is not null && State.ActionDiscard.Contains(subjectCard));
                    Offer("epic.oengus_ploy", w.NextTurnPlayerId is null);
                }
                break;

            case ReactionTrigger.AfterAttack:
                if (p == subject)
                {
                    Offer("epic.strengs_resolve", State.DeedsRemaining > 0);
                    Offer("action.raid");
                    Offer("action.bard", w.RemovedOpposing && State.DeedsRemaining > 0);
                }
                break;

            case ReactionTrigger.ResolutionStart:
                if (State.ActiveClash is { NoTriskels: false } clash && State.Territories[clash.TerritoryId].DefinitionId == "territory.highlands")
                    Offer("advantage.highlands");
                break;

            case ReactionTrigger.DraftEnd:
                Offer("epic.cathbads_word", State.SetAsideActionCard is not null && ActionCardsOf(p).Count > 0);
                break;
        }
        return list;
    }

    /// <summary>Asks the next player in the open window who has something to play, or closes it.</summary>
    private void ContinueReaction()
    {
        var w = State.Reaction!;
        while (w.Queue.Count > 0 && ReactionCards(State.PlayerById(w.Queue[0])!).Count == 0)
            w.Queue.RemoveAt(0);
        if (w.Queue.Count > 0)
        {
            State.Pending = new PendingDecision { Kind = PendingKind.Reaction, PlayerId = w.Queue[0] };
            return;
        }
        State.Reaction = null;
        CloseReaction(w);
    }

    private void CloseReaction(ReactionWindow w)
    {
        switch (w.Trigger)
        {
            case ReactionTrigger.CounterPlay:
            {
                var subject = State.PlayerById(w.SubjectPlayerId!)!;
                var def = Data.Card(w.SubjectCardId!);
                if (w.Countered)
                {
                    DiscardPlayed(def.Id);
                    State.LastSeasonPlay = State.LastSeasonPlay! with { Countered = true };
                    Emit("Cancelled", subject.PlayerId, def.Id);
                    FinishTurn();
                }
                else ResolveSeasonPlay(subject, def, w.HeldPlay!);
                break;
            }
            case ReactionTrigger.TurnEnd: EndTurn(w.NextTurnPlayerId); break;
            case ReactionTrigger.AfterAttack: AfterManeuver(); break;
            case ReactionTrigger.ResolutionStart: PromptNextManeuver(); break;
            case ReactionTrigger.DraftEnd: BeginSeason(); break;
        }
    }

    private void ApplyReaction(Move move)
    {
        var w = State.Reaction ?? throw new InvalidOperationException("No reaction window is open.");
        var player = State.PlayerById(w.Queue[0])!;
        if (move.Type == MoveType.Pass)
        {
            w.Queue.RemoveAt(0);
            ContinueReaction();
            return;
        }
        Require(move.Type == MoveType.PlayCard && move.CardId is not null, "Play one of the offered cards or pass.");
        var cid = move.CardId!;
        Require(ReactionCards(player).Contains(cid), "That card can't be played now.");
        player.Hand.Remove(cid);
        w.Used.Add(cid);
        Emit("CardPlayed", player.PlayerId, cid, Detail: "Triskel");
        ApplyWindowTriskel(player, EffectOf(cid)!, move, w);
        DiscardPlayed(cid);
        if (w.Trigger == ReactionTrigger.CounterPlay) w.Queue.Clear(); // one cancel is enough
        if (State.Phase == GamePhase.GameOver) return;
        ContinueReaction();
    }

    private void ApplyWindowTriskel(PlayerState p, string effect, Move m, ReactionWindow w)
    {
        switch (effect)
        {
            case "action.geis":
            case "epic.the_dagda":
                w.Countered = true;
                break;

            case "advantage.valley":
            {
                var t = Territory(m.TerritoryId) is { } x && x.IsPresent(p.Color) ? x : WeakestPresent(p);
                if (t is not null) PlaceClans(p, t, 1);
                break;
            }
            case "advantage.cove":
                SwapSetAside(p, m.CardIds?.FirstOrDefault());
                break;
            case "advantage.salt_mine":
            {
                var victim = State.PlayerById(m.TargetPlayerId ?? "") is { } v && v != p && ActionCardsOf(v).Count > 0 ? v
                    : State.Players.Where(o => o != p && ActionCardsOf(o).Count > 0).OrderByDescending(o => ActionCardsOf(o).Count).First();
                var taken = TakeRandomActionCard(p, victim);
                var give = m.CardIds?.FirstOrDefault(c => p.Hand.Contains(c) && IsCardType(c, CardType.Action))
                           ?? CardValue.Worst(ActionCardsOf(p));
                if (give is not null) GiveCard(p, victim, give);
                _ = taken;
                break;
            }
            case "advantage.lost_vale":
            {
                var vale = TerritoryOfKind("territory.lost_vale")!;
                var (from, color) = LostValeSource(p, m) ?? default;
                if (from is not null)
                {
                    from.AddClans(color, -1);
                    vale.AddClans(color, 1);
                    Emit("ClansMoved", State.PlayerByColor(color)?.PlayerId, TerritoryId: vale.InstanceId, Detail: "1");
                }
                break;
            }
            case "advantage.forest":
                DrawEpic(p);
                break;
            case "advantage.stone_circle":
            {
                var sc = TerritoryOfKind("territory.stone_circle")!;
                RemoveClan(sc, p.Color);
                if (w.SubjectCardId is { } epic && State.EpicDiscard.Remove(epic)) { p.Hand.Add(epic); Emit("TookBack", p.PlayerId, epic); }
                break;
            }
            case "action.master_craftsman":
            {
                if (w.SubjectCardId is { } epic && State.EpicDiscard.Remove(epic))
                {
                    var to = State.PlayerById(m.TargetPlayerId ?? "") is { } t && t != p ? t : State.Players[NextSeat(State.Players.IndexOf(p))];
                    to.Hand.Add(epic);
                    Emit("CardGiven", p.PlayerId, epic, Detail: to.PlayerId);
                }
                GainDeed(p);
                break;
            }
            case "epic.lug_samildanach":
                if (w.SubjectCardId is { } action && State.ActionDiscard.Remove(action)) { p.Hand.Add(action); Emit("TookBack", p.PlayerId, action); }
                break;
            case "epic.oengus_ploy":
                w.NextTurnPlayerId = p.PlayerId;
                break;
            case "epic.strengs_resolve":
                GainDeed(p);
                break;
            case "action.bard":
                GainDeed(p);
                break;
            case "action.raid":
            {
                var victim = State.PlayerById(w.TargetPlayerId ?? "");
                if (victim is null) break;
                if (ActionCardsOf(victim).Count > 0) TakeRandomActionCard(p, victim);
                else if (State.ActiveClash is { } clash && Exposed(clash, victim.Color) > 0)
                    RemoveClan(State.Territories[clash.TerritoryId], victim.Color);
                break;
            }
            case "advantage.highlands":
            {
                var clash = State.ActiveClash!;
                var chosen = State.PlayerById(m.TargetPlayerId ?? "") is { } t && Exposed(clash, t.Color) > 0 ? t
                    : Exposed(clash, p.Color) > 0 ? p : State.Players.First(x => Exposed(clash, x.Color) > 0);
                clash.NextManeuverPlayerId = chosen.PlayerId;
                Emit("FirstManeuver", chosen.PlayerId, TerritoryId: clash.TerritoryId);
                break;
            }
            case "epic.cathbads_word":
                SwapSetAside(p, m.CardIds?.FirstOrDefault());
                break;
        }
    }

    /// <summary>Lost Vale: a territory next to it holding a clan to pull in (prefers the move's choice, then one of yours).</summary>
    private (TerritoryState From, ClanColor Color)? LostValeSource(PlayerState p, Move? m)
    {
        var vale = TerritoryOfKind("territory.lost_vale");
        if (vale is null) return null;
        var near = vale.Adjacent.Select(id => State.Territories[id]).ToList();
        if (m is not null && Territory(m.FromTerritoryId) is { } f && near.Contains(f))
        {
            var c = m.TargetColor is { } tc && f.ClansOf(tc) > 0 ? tc : f.ClansOf(p.Color) > 0 ? p.Color : f.Clans.Keys.FirstOrDefault();
            if (f.ClansOf(c) > 0) return (f, c);
        }
        var mine = near.Where(t => t.ClansOf(p.Color) >= 2).OrderByDescending(t => t.ClansOf(p.Color)).FirstOrDefault()
                   ?? near.FirstOrDefault(t => t.ClansOf(p.Color) > 0);
        if (mine is not null) return (mine, p.Color);
        return null;
    }

    private void SwapSetAside(PlayerState p, string? giveBack)
    {
        if (State.SetAsideActionCard is not { } aside) return;
        p.Hand.Add(aside);
        Emit("TookSetAside", p.PlayerId, aside);
        var back = giveBack is not null && p.Hand.Contains(giveBack) && IsCardType(giveBack, CardType.Action) ? giveBack
            : CardValue.Worst(ActionCardsOf(p));
        if (back is null) { State.SetAsideActionCard = null; return; }
        p.Hand.Remove(back);
        State.SetAsideActionCard = back;
        Emit("SetAside", p.PlayerId, back);
    }

    // --------------------------------------------------------------- card verbs

    internal string? TakeRandomActionCard(PlayerState taker, PlayerState from)
    {
        var cards = ActionCardsOf(from);
        if (cards.Count == 0) return null;
        var card = cards[NextRandom(cards.Count)];
        from.Hand.Remove(card);
        taker.Hand.Add(card);
        Emit("CardTaken", taker.PlayerId, card, Detail: from.PlayerId);
        return card;
    }

    internal void GiveCard(PlayerState giver, PlayerState to, string card)
    {
        if (!giver.Hand.Remove(card)) return;
        to.Hand.Add(card);
        Emit("CardGiven", giver.PlayerId, card, Detail: to.PlayerId);
    }

    /// <summary>Shows <paramref name="viewer"/> the cards of one type in <paramref name="target"/>'s hand (private event).</summary>
    internal void RevealHand(PlayerState viewer, PlayerState target, CardType type)
    {
        var names = target.Hand.Where(c => IsCardType(c, type)).Select(c => Data.Card(c).Name).ToList();
        Emit("Revealed", viewer.PlayerId, Detail: $"{target.PlayerId}|{(names.Count == 0 ? "nothing" : string.Join(", ", names))}");
    }

    internal TerritoryState? WeakestPresent(PlayerState p)
        => State.Territories.Values.Where(t => t.IsPresent(p.Color))
            .OrderBy(t => t.ClansOf(p.Color)).ThenBy(t => t.InstanceId, StringComparer.Ordinal).FirstOrDefault();

    /// <summary>Draws one Epic Tale card id off the deck (reshuffling the discard if needed), or null.</summary>
    private string? DrawEpicCard()
    {
        if (State.EpicDeck.Count == 0)
        {
            if (State.EpicDiscard.Count == 0) return null;
            State.EpicDeck.AddRange(State.EpicDiscard);
            State.EpicDiscard.Clear();
            _rng.Shuffle(State.EpicDeck);
        }
        return State.EpicDeck.TakeFirst();
    }

    /// <summary>Draws an Epic Tale into <paramref name="player"/>'s hand (Meadows: draw two, keep the better).</summary>
    public void DrawEpic(PlayerState player)
    {
        var card = DrawEpicCard();
        if (card is null) return;
        if (HeldCard(player, "advantage.meadows") is { } meadows && State.ActiveClash?.NoTriskels != true)
        {
            player.Hand.Remove(meadows);
            DiscardPlayed(meadows);
            Emit("CardPlayed", player.PlayerId, meadows, Detail: "Triskel");
            if (DrawEpicCard() is { } second)
            {
                var keep = CardValue.BestOf(new[] { card, second })!;
                var drop = keep == card ? second : card;
                State.EpicDiscard.Add(drop);
                Emit("DiscardedEpic", player.PlayerId, drop);
                card = keep;
            }
        }
        player.Hand.Add(card);
        Emit("DrewEpic", player.PlayerId, card);
    }

    /// <summary>Draws <paramref name="n"/> Epic Tales, keeps the best one, discards the rest (Tuan's Memory, Misty Lands).</summary>
    internal void DrawEpicsKeepOne(PlayerState player, int n, string? preferred = null)
    {
        var drawn = new List<string>();
        for (var i = 0; i < n; i++) if (DrawEpicCard() is { } c) drawn.Add(c);
        if (drawn.Count == 0) return;
        var keep = preferred is not null && drawn.Contains(preferred) ? preferred : CardValue.BestOf(drawn)!;
        foreach (var c in drawn.Where(c => c != keep)) { State.EpicDiscard.Add(c); Emit("DiscardedEpic", player.PlayerId, c); }
        player.Hand.Add(keep);
        Emit("DrewEpic", player.PlayerId, keep);
    }

    /// <summary>The Mountains: moving clans in costs one of them or an Action card (the Mountains advantage ignores it).</summary>
    private void MountainsToll(PlayerState mover, TerritoryState to, int moved)
    {
        if (to.DefinitionId != "territory.mountains" || moved <= 0) return;
        if (HeldCard(mover, "advantage.mountains") is { } adv && State.ActiveClash?.NoTriskels != true)
        {
            mover.Hand.Remove(adv);
            DiscardPlayed(adv);
            Emit("CardPlayed", mover.PlayerId, adv, Detail: "Triskel");
            return;
        }
        var actions = ActionCardsOf(mover);
        if (moved >= 2 || actions.Count == 0) RemoveClan(to, mover.Color);
        else
        {
            var card = CardValue.Worst(actions)!;
            mover.Hand.Remove(card);
            State.ActionDiscard.Add(card);
            Emit("DiscardedToMountains", mover.PlayerId, card);
        }
    }

    // ------------------------------------------------------------ clash Triskels

    /// <summary>Triskel cards <paramref name="p"/> may play at their maneuver prompt.</summary>
    private List<string> ManeuverTriskels(PlayerState p, ClashState clash)
    {
        var list = new List<string>();
        if (clash.NoTriskels) return list;
        var territory = State.Territories[clash.TerritoryId];
        void Offer(string effectId, bool when = true)
        {
            if (!when) return;
            if (HeldCard(p, effectId) is { } c && !list.Contains(c)) list.Add(c);
        }
        var opponentsExposed = State.Players.Any(o => o != p && Exposed(clash, o.Color) > 0);
        Offer("epic.ogmas_eloquence");
        Offer("epic.tale_of_cuchulain", Exposed(clash, p.Color) == 1 && opponentsExposed);
        Offer("epic.battle_of_moytura", territory.Adjacent.Any(id => State.Territories[id].ClansOf(p.Color) > 0) || p.ClanReserve > 0);
        Offer("epic.the_fianna", territory.ClansOf(p.Color) > 0 && territory.Adjacent.Count > 0);
        Offer("action.warlord", p.ClanReserve > 0);
        Offer("epic.battle_frenzy", clash.ShelteredTotal > 0);
        Offer("epic.lugs_spear");
        return list;
    }

    private void ApplyClashTriskel(PlayerState p, Move m)
    {
        var clash = State.ActiveClash!;
        var cid = m.CardId!;
        Require(ManeuverTriskels(p, clash).Contains(cid), "That card can't be played now.");
        var territory = State.Territories[clash.TerritoryId];
        p.Hand.Remove(cid);
        DiscardPlayed(cid);
        Emit("CardPlayed", p.PlayerId, cid, Detail: "Triskel");

        switch (EffectOf(cid))
        {
            case "epic.ogmas_eloquence":
                EndClash();
                return;

            case "epic.tale_of_cuchulain":
            {
                // Remove up to two opposing exposed clans (the named player first, then the most exposed).
                for (var k = 0; k < 2; k++)
                {
                    var victim = State.PlayerById(m.TargetPlayerId ?? "") is { } t && t != p && Exposed(clash, t.Color) > 0 ? t
                        : State.Players.Where(o => o != p && Exposed(clash, o.Color) > 0).OrderByDescending(o => Exposed(clash, o.Color)).FirstOrDefault();
                    if (victim is null) break;
                    RemoveClan(territory, victim.Color);
                }
                clash.ManeuversMade++;
                AfterManeuver();
                return;
            }

            case "epic.battle_of_moytura":
            {
                foreach (var adj in territory.Adjacent.Select(id => State.Territories[id]).OrderBy(t => t.InstanceId, StringComparer.Ordinal))
                {
                    if (m.FromTerritoryId is not null && adj.InstanceId != m.FromTerritoryId) continue;
                    var have = adj.ClansOf(p.Color);
                    // Leave one behind where you lead, so the move doesn't cost you that territory outright.
                    var n = adj.Chieftain() == p.Color ? have - 1 : have;
                    if (n <= 0) continue;
                    adj.AddClans(p.Color, -n);
                    territory.AddClans(p.Color, n);
                    Emit("ClansMoved", p.PlayerId, TerritoryId: territory.InstanceId, Detail: n.ToString());
                }
                PlaceClans(p, territory, 1);
                clash.ManeuversMade++;
                AfterManeuver();
                return;
            }

            case "epic.the_fianna":
            {
                var dest = Territory(m.ToTerritoryId) is { } d && territory.Adjacent.Contains(d.InstanceId) ? d
                    : territory.Adjacent.Select(id => State.Territories[id])
                        .OrderByDescending(t => t.Chieftain() == p.Color).ThenByDescending(t => t.ClansOf(p.Color))
                        .ThenBy(t => t.InstanceId, StringComparer.Ordinal).First();
                var n = territory.ClansOf(p.Color);
                territory.AddClans(p.Color, -n);
                dest.AddClans(p.Color, n);
                clash.Sheltered.Remove(p.Color);
                Emit("ClansMoved", p.PlayerId, TerritoryId: dest.InstanceId, Detail: n.ToString());
                clash.ManeuversMade++;
                AfterManeuver();
                return;
            }

            case "action.warlord":
                PlaceClans(p, territory, 1);
                clash.NextManeuverPlayerId = State.PlayerById(m.TargetPlayerId ?? "") is { } next && Exposed(clash, next.Color) > 0
                    ? next.PlayerId : p.PlayerId;
                PromptNextManeuver();
                return;

            case "epic.battle_frenzy":
                clash.Sheltered.Clear();
                Emit("ShelterBroken", p.PlayerId, TerritoryId: territory.InstanceId);
                clash.NextManeuverPlayerId = p.PlayerId;
                PromptNextManeuver();
                return;

            case "epic.lugs_spear":
                clash.NoTriskels = true;
                clash.NextManeuverPlayerId = p.PlayerId;
                PromptNextManeuver();
                return;
        }
    }

    // ------------------------------------------------------------------ attacks

    /// <summary>Defensive Triskels the attacked player may answer an Attack with.</summary>
    private List<string> DefenceTriskels(PlayerState target, ClashState clash)
    {
        var list = new List<string>();
        if (clash.NoTriskels) return list;
        var territory = State.Territories[clash.TerritoryId];
        if (territory.DefinitionId == "territory.hills" && HeldCard(target, "advantage.hills") is { } hills) list.Add(hills);
        if (HeldCard(target, "epic.dagdas_club") is { } club) list.Add(club);
        if (HeldCard(target, "epic.diarmuid_grainne") is { } dg &&
            State.Territories.Values.Any(t => t != territory && t.IsPresent(target.Color))) list.Add(dg);
        if (HeldCard(target, "epic.dagdas_cauldron") is { } cauldron && clash.CauldronColor is null) list.Add(cauldron);
        return list;
    }

    private void DeclareAttack(PlayerState attacker, Move move)
    {
        var clash = State.ActiveClash!;
        var territory = State.Territories[clash.TerritoryId];
        var target = State.PlayerById(move.TargetPlayerId ?? "");
        Require(target is not null && target != attacker && Exposed(clash, target.Color) > 0, "Invalid Attack target.");
        if (move.CardId is { } ironMine)
        {
            Require(EffectOf(ironMine) == "advantage.iron_mine" && attacker.Hand.Contains(ironMine) && !clash.NoTriskels, "That card can't be used with an Attack.");
            attacker.Hand.Remove(ironMine);
            DiscardPlayed(ironMine);
            Emit("CardPlayed", attacker.PlayerId, ironMine, Detail: "Triskel");
            clash.PendingAttackIronMine = true;
        }
        clash.AgreedToEnd.Clear();
        clash.PendingAttackerId = attacker.PlayerId;
        clash.PendingTargetId = target!.PlayerId;
        Emit("Attack", attacker.PlayerId, TerritoryId: territory.InstanceId, Detail: target.PlayerId);

        var hasChoice = (!clash.PendingAttackIronMine && HasPlayableActionCard(target)) || DefenceTriskels(target, clash).Count > 0;
        if (hasChoice)
        {
            State.Pending = new PendingDecision { Kind = PendingKind.AttackResponse, PlayerId = target.PlayerId };
            return;
        }
        ResolveAttack(new Move { Type = MoveType.AttackRemoveClan, PlayerId = target.PlayerId });
    }

    private void ApplyAttackResponse(Move move) => ResolveAttack(move);

    private void ResolveAttack(Move move)
    {
        var clash = State.ActiveClash!;
        var territory = State.Territories[clash.TerritoryId];
        var target = State.PlayerById(clash.PendingTargetId!)!;
        var attacker = State.PlayerById(clash.PendingAttackerId!)!;
        var ironMine = clash.PendingAttackIronMine;
        var removed = false;

        void LoseClan() { RemoveClan(territory, target.Color); removed = true; }
        void DiscardAction(string? preferred)
        {
            var card = preferred is not null && target.Hand.Contains(preferred) && IsCardType(preferred, CardType.Action)
                ? preferred : CardValue.Worst(ActionCardsOf(target));
            if (card is null) return;
            target.Hand.Remove(card);
            State.ActionDiscard.Add(card);
            Emit("DiscardedToAttack", target.PlayerId, card);
        }

        switch (move.Type)
        {
            case MoveType.PlayCard when move.CardId is { } cid:
            {
                Require(DefenceTriskels(target, clash).Contains(cid), "That card can't answer this Attack.");
                target.Hand.Remove(cid);
                DiscardPlayed(cid);
                Emit("CardPlayed", target.PlayerId, cid, Detail: "Triskel");
                switch (EffectOf(cid))
                {
                    case "advantage.hills":
                    case "epic.dagdas_club":
                        Emit("AttackIgnored", target.PlayerId, TerritoryId: territory.InstanceId);
                        break;
                    case "epic.diarmuid_grainne":
                    {
                        var dest = Territory(move.TerritoryId) is { } d && d != territory && d.IsPresent(target.Color) ? d
                            : State.Territories.Values.Where(t => t != territory && t.IsPresent(target.Color))
                                .OrderByDescending(t => t.ClansOf(target.Color)).ThenBy(t => t.InstanceId, StringComparer.Ordinal).First();
                        territory.AddClans(target.Color, -1);
                        dest.AddClans(target.Color, 1);
                        removed = true;
                        Emit("ClansMoved", target.PlayerId, TerritoryId: dest.InstanceId, Detail: "1");
                        if (ironMine) DiscardAction(null);
                        break;
                    }
                    case "epic.dagdas_cauldron":
                        clash.CauldronColor = target.Color;
                        LoseClan();
                        if (ironMine) DiscardAction(null);
                        break;
                }
                break;
            }
            case MoveType.AttackDiscardCard when !ironMine:
                Require(HasPlayableActionCard(target), "No Action card to discard.");
                DiscardAction(move.CardId);
                break;
            default: // AttackRemoveClan (Iron Mine: and an Action card too)
                LoseClan();
                if (ironMine) DiscardAction(move.CardId);
                break;
        }

        clash.PendingAttackerId = null;
        clash.PendingTargetId = null;
        clash.PendingAttackIronMine = false;
        clash.ManeuversMade++;

        var window = new ReactionWindow
        {
            Trigger = ReactionTrigger.AfterAttack, Queue = new List<string> { attacker.PlayerId },
            SubjectPlayerId = attacker.PlayerId, RemovedOpposing = removed, TargetPlayerId = target.PlayerId,
        };
        if (clash.NoTriskels) { AfterManeuver(); return; }
        State.Reaction = window;
        ContinueReaction();
    }
}
