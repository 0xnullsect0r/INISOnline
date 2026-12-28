using Inis.Core.Data;
using Inis.Core.Effects;
using Inis.Core.Model;
using Inis.Core.Moves;
using Inis.Core.Util;

namespace Inis.Core.Rules;

/// <summary>
/// The authoritative INIS rules engine. Deterministic from its seed: it owns a
/// <see cref="GameState"/>, exposes the legal moves for whoever must act
/// (<see cref="Pending"/>), and mutates state only through <see cref="Apply"/>. Both the
/// server and the client's embedded host drive a game exclusively through this type, so
/// there is a single rules implementation. See docs/rules.md for the modeled rules and the
/// (documented) simplifications around Triskel reactive timing.
/// </summary>
public sealed partial class GameEngine
{
    public GameState State { get; }
    public GameData Data { get; }
    private readonly DeterministicRng _rng;
    private readonly List<GameEvent> _events = new();

    public GameEngine(GameState state, GameData? data = null)
    {
        State = state;
        Data = data ?? GameData.Default;
        // Resume the RNG at the persisted cursor so a reconstructed game (e.g. reloaded from
        // the database) keeps drawing the identical deterministic sequence.
        _rng = new DeterministicRng(state.Seed, state.RngCursor);
    }

    public PendingDecision? Pending => State.Pending;
    public IReadOnlyList<GameEvent> LastEvents => _events;

    // ------------------------------------------------------------------ setup

    /// <summary>Creates a fully set-up game and advances it to the first draft pick.</summary>
    public static GameEngine Create(string gameId, int seed, IReadOnlyList<SeatConfig> seats,
        GameData? data = null, GameOptions? options = null)
    {
        options ??= GameOptions.Base;
        if (seats.Count < 2 || seats.Count > options.MaxPlayers)
            throw new ArgumentOutOfRangeException(nameof(seats),
                $"{options.Label} supports 2–{options.MaxPlayers} players.");

        data ??= GameData.Default;
        var state = new GameState { GameId = gameId, Seed = seed, Options = options, PretendersRemaining = seats.Count };
        foreach (var s in seats)
            state.Players.Add(new PlayerState
            {
                PlayerId = s.PlayerId, DisplayName = s.DisplayName, Color = s.Color, IsAi = s.IsAi,
                ClanReserve = 12,
            });

        var engine = new GameEngine(state, data);
        engine.BuildEpicDeck();
        engine.SetupBoard(seats.Count);
        engine.BeginAssembly();
        engine.SyncRngCursor();
        return engine;
    }

    /// <summary>Writes the live RNG position back into the (persistable) state.</summary>
    private void SyncRngCursor() => State.RngCursor = _rng.Cursor;

    /// <summary>Seeded random draw for effects (e.g. Exploration drawing a territory tile).</summary>
    internal int NextRandom(int maxExclusive) { var v = _rng.Next(maxExclusive); SyncRngCursor(); return v; }

    private void BuildEpicDeck()
    {
        foreach (var c in Data.Cards.Where(c => c.Type == CardType.EpicTale))
            for (var i = 0; i < c.Count; i++) State.EpicDeck.Add(c.Id);
        _rng.Shuffle(State.EpicDeck);
    }

    private void SetupBoard(int playerCount)
    {
        // Initial tiles: one per player, laid out as a compact island where each new tile touches at
        // least two placed ones (adjacency follows the hex grid).
        var tilePool = Data.Territories.Select(t => t.Id).ToList();
        _rng.Shuffle(tilePool);
        var placed = new List<TerritoryState>();
        for (var i = 0; i < playerCount; i++)
        {
            var def = tilePool[i];
            var inst = new TerritoryState { InstanceId = $"T{i}", DefinitionId = def };
            HexGrid.Place(inst, HexGrid.PickFreeHex(placed), placed);
            State.Territories[inst.InstanceId] = inst;
            placed.Add(inst);
        }

        // Brenn chooses the Capital (deterministically the first placed tile) + a Sanctuary.
        var capital = placed.FirstOrDefault(t => t.DefinitionId != "territory.swamp") ?? placed[0];
        capital.HasCapital = true;
        State.CapitalInstanceId = capital.InstanceId;
        State.CitadelsRemaining--;            // the Capital is one of the 10 Citadels
        capital.Sanctuaries++;
        State.SanctuariesRemaining--;

        State.BrennIndex = _rng.Next(playerCount);
        State.Direction = _rng.Next(2) == 0 ? TurnDirection.Clockwise : TurnDirection.CounterClockwise;

        // Starting clans: each player places 2, spread deterministically over the tiles.
        for (var k = 0; k < 2; k++)
            for (var p = 0; p < playerCount; p++)
            {
                var seat = (State.BrennIndex + p) % playerCount;
                var player = State.Players[seat];
                var tile = placed[(seat + k) % placed.Count];
                tile.AddClans(player.Color, 1);
                player.ClanReserve--;
            }
    }

    // --------------------------------------------------------------- assembly

    private void BeginAssembly()
    {
        State.Phase = GamePhase.Assembly;
        State.ConsecutivePasses = 0;
        State.BrennHasOpened = false;

        AssignBrenn();
        if (CheckForVictory()) return;     // sets GameOver if someone won
        TakeAdvantageCards();
        FlipFlockOfCrows();
        DealAndBeginDraft();
    }

    private void AssignBrenn()
    {
        if (State.CapitalInstanceId is null) return;
        var capital = State.Territories[State.CapitalInstanceId];
        var chief = capital.Chieftain();
        if (chief is { } color)
        {
            var idx = State.Players.FindIndex(p => p.Color == color);
            if (idx >= 0) State.BrennIndex = idx;
        }
    }

    /// <summary>Assembly step 2. Returns true if the game ended with a winner.</summary>
    private bool CheckForVictory()
    {
        var pretenders = State.Players.Where(p => p.HasPretenderToken).ToList();
        if (pretenders.Count > 0)
        {
            var best = pretenders
                .Select(p => (p, n: VictoryEvaluator.CountConditionsMet(State, p)))
                .Where(x => x.n >= 1)
                .ToList();
            if (best.Count > 0)
            {
                var max = best.Max(x => x.n);
                var tied = best.Where(x => x.n == max).Select(x => x.p).ToList();
                PlayerState? winner =
                    tied.Count == 1 ? tied[0] :
                    tied.Contains(State.Brenn) ? State.Brenn : null;
                if (winner is not null)
                {
                    State.WinnerId = winner.PlayerId;
                    State.Phase = GamePhase.GameOver;
                    State.Pending = new PendingDecision { Kind = PendingKind.GameOver, PlayerId = winner.PlayerId };
                    Emit("GameOver", winner.PlayerId);
                    return true;
                }
            }
        }
        foreach (var p in State.Players) p.HasPretenderToken = false;
        State.PretendersRemaining = State.Players.Count;
        return false;
    }

    private void TakeAdvantageCards()
    {
        // Advantage cards played last round come back; each chieftain takes their territory's card.
        State.PlayedAdvantages.Clear();
        foreach (var t in State.Territories.Values)
        {
            var chief = t.Chieftain();
            if (chief is not { } color) continue;
            var def = Data.Territory(t.DefinitionId);
            if (def.AdvantageCardId is not { } adv) continue;
            var player = State.PlayerByColor(color);
            if (player is null || player.Hand.Contains(adv)) continue;
            foreach (var other in State.Players) other.Hand.Remove(adv);
            player.Hand.Add(adv);
        }
    }

    private void FlipFlockOfCrows()
        => State.Direction = _rng.Next(2) == 0 ? TurnDirection.Clockwise : TurnDirection.CounterClockwise;

    private void DealAndBeginDraft()
    {
        State.AssemblyStep = AssemblyStep.Draft;
        var n = State.Players.Count;

        // Build the Action deck for this game's content set (base vs. Seasons of Inis) and player
        // count. In a Seasons game the expansion cards join the deck and their "updated" variants
        // replace the matching base cards; 4-player-only cards drop below four players.
        var seasons = State.Options.SeasonsOfInis;
        var replacedBaseIds = Data.Cards
            .Where(c => c.Expansion is not null && c.ResolvedEffectId != c.Id)
            .Select(c => c.ResolvedEffectId).ToHashSet();

        var copies = State.Options.DeckCopies;
        var deck = new List<string>();
        foreach (var c in Data.Cards.Where(c => c.Type == CardType.Action))
        {
            if (!IncludeAction(c, n, seasons, replacedBaseIds)) continue;
            for (var i = 0; i < c.Count * copies; i++) deck.Add(c.Id);
        }
        // Seasons of Inis with five players: only two of the expansion's four new Action cards are
        // modelled, so top the deck up with extra copies of base cards until every hand can be dealt.
        var perHandNeeded = (n == 2 ? 3 : 4) * n * (n == 2 ? 2 : 1) + 1;
        var baseCards = Data.Cards.Where(c => c.Type == CardType.Action && c.Expansion is null && !c.FourPlayerOnly)
            .Select(c => c.Id).ToList();
        for (var i = 0; deck.Count < perHandNeeded && baseCards.Count > 0; i++) deck.Add(baseCards[i % baseCards.Count]);
        _rng.Shuffle(deck);
        State.SetAsideActionCard = deck[0];
        deck.RemoveAt(0);

        var perHand = n == 2 ? 3 : 4;
        var keepCounts = n == 2 ? new[] { 1, 2 } : new[] { 1, 2, 3 };
        var hands = new List<string>[n];
        var held = new List<string>[n];
        var accumulated = new List<string>[n];
        for (var i = 0; i < n; i++)
        {
            hands[i] = new List<string>();
            held[i] = new List<string>();
            accumulated[i] = new List<string>();
        }
        DealHands(deck, hands, perHand);

        State.Draft = new DraftState
        {
            KeepCounts = keepCounts, Hands = hands, Held = held, Accumulated = accumulated,
            SubDraftCount = n == 2 ? 2 : 1, Round = 0, SubDraft = 0, PickerSeat = State.BrennIndex,
            // Stash the leftover deck for the 2-player second sub-draft (persisted in state).
            LeftoverDeck = deck,
        };
        State.Pending = new PendingDecision { Kind = PendingKind.Draft, PlayerId = State.Players[State.BrennIndex].PlayerId };
        EmitDraftRound();
    }

    /// <summary>Decides whether an Action card belongs in the deck for this game's content set.</summary>
    private static bool IncludeAction(CardDefinition card, int playerCount, bool seasons,
        HashSet<string> replacedBaseIds)
    {
        var isExpansion = card.Expansion is not null;
        if (!seasons)
            // Base game: expansion cards never appear; 4-player-only cards only with four+ players.
            return !isExpansion && (playerCount >= 4 || !card.FourPlayerOnly);

        // Seasons of Inis: add the expansion cards; drop the base cards their variants replace.
        if (isExpansion) return true;
        return !replacedBaseIds.Contains(card.Id) && (playerCount >= 4 || !card.FourPlayerOnly);
    }

    private static void DealHands(List<string> deck, List<string>[] hands, int perHand)
    {
        for (var c = 0; c < perHand; c++)
            for (var i = 0; i < hands.Length; i++)
                hands[i].Add(deck.TakeFirst());
    }

    // ------------------------------------------------------------ draft logic

    private void ApplyDraftPick(Move move)
    {
        var d = State.Draft!;
        var seat = d.PickerSeat;
        var hand = d.Hands[seat];
        var card = move.CardId ?? hand.FirstOrDefault()
            ?? throw new InvalidOperationException("No card to draft.");
        if (!hand.Remove(card)) throw new InvalidOperationException("Card not available to draft.");
        d.Held[seat].Add(card);
        // Which card was kept is private to the picker (PlayerView.RedactEvent).
        Emit("DraftKept", State.Players[seat].PlayerId, card);

        var keep = d.KeepCounts[d.Round];
        if (d.Held[seat].Count < keep)
        {
            // Same seat keeps picking until they have held the round's quota.
            State.Pending = DraftPending(seat);
            return;
        }
        // Seat done for this round; move to the next seat that still needs to pick.
        AdvanceDraftSeat();
    }

    private void AdvanceDraftSeat()
    {
        var d = State.Draft!;
        var keep = d.KeepCounts[d.Round];
        // Find the next seat (in turn order) that has not yet held this round's quota.
        foreach (var seat in TurnOrderFrom(State.BrennIndex))
            if (d.Held[seat].Count < keep)
            {
                d.PickerSeat = seat;
                State.Pending = DraftPending(seat);
                return;
            }
        // Everyone finished the round: pass the leftover hands and combine.
        RotateAndCombine();
    }

    private void RotateAndCombine()
    {
        var d = State.Draft!;
        var n = State.Players.Count;
        var passed = new List<string>[n];
        for (var i = 0; i < n; i++) passed[i] = d.Hands[i]; // remaining = pass pile

        var newHands = new List<string>[n];
        for (var i = 0; i < n; i++) newHands[i] = new List<string>();
        // Pass each seat's leftover to the next seat in turn direction.
        for (var i = 0; i < n; i++)
        {
            var dest = NextSeat(i);
            newHands[dest].AddRange(passed[i]);
            // Public: how many cards went to whom (never which).
            if (passed[i].Count > 0)
                Emit("DraftPassed", State.Players[i].PlayerId, Detail: $"{passed[i].Count}|{State.Players[dest].PlayerId}");
        }
        // Combine received cards with the cards held this round.
        for (var i = 0; i < n; i++)
        {
            newHands[i].AddRange(d.Held[i]);
            d.Hands[i] = newHands[i];
            d.Held[i].Clear();
        }

        d.Round++;
        if (d.Round >= d.KeepCounts.Length)
        {
            FinishSubDraft();
            return;
        }
        d.PickerSeat = State.BrennIndex;
        State.Pending = DraftPending(State.BrennIndex);
        EmitDraftRound();
    }

    /// <summary>Public "draft round N: each player keeps K" line (Detail = "round|keep", 1-based).</summary>
    private void EmitDraftRound()
    {
        var d = State.Draft!;
        Emit("DraftRound", Detail: $"{d.Round + 1}|{d.KeepCounts[d.Round]}");
    }

    private void FinishSubDraft()
    {
        var d = State.Draft!;
        var n = State.Players.Count;
        // The final hands (held + last received) are the drafted cards for this sub-draft.
        for (var i = 0; i < n; i++) d.Accumulated[i].AddRange(d.Hands[i]);

        d.SubDraft++;
        if (d.SubDraft < d.SubDraftCount)
        {
            // 2-player: deal a fresh set of 3 and run the second sub-draft.
            for (var i = 0; i < n; i++) { d.Hands[i].Clear(); d.Held[i].Clear(); }
            DealHands(d.LeftoverDeck, d.Hands, 3);
            d.Round = 0;
            d.PickerSeat = State.BrennIndex;
            State.Pending = DraftPending(State.BrennIndex);
            EmitDraftRound();
            return;
        }

        // Draft complete: drafted action cards go into hands; begin the Season.
        for (var i = 0; i < n; i++) State.Players[i].Hand.AddRange(d.Accumulated[i]);
        Emit("DraftEnded", Detail: d.Accumulated[0].Count.ToString());
        State.Draft = null;
        // Cathbad's Word may swap a card with the set-aside one before the Season starts.
        State.Reaction = new ReactionWindow
        {
            Trigger = ReactionTrigger.DraftEnd,
            Queue = TurnOrderFrom(State.BrennIndex).Select(i => State.Players[i].PlayerId).ToList(),
        };
        ContinueReaction();
    }

    private PendingDecision DraftPending(int seat)
        => new() { Kind = PendingKind.Draft, PlayerId = State.Players[seat].PlayerId };

    // ----------------------------------------------------------- season phase

    private void BeginSeason()
    {
        State.Phase = GamePhase.Season;
        State.RoundNumber = State.RoundNumber; // unchanged here; bumped at end of season
        State.ConsecutivePasses = 0;
        State.BrennHasOpened = false;
        State.CurrentPlayerIndex = State.BrennIndex;
        foreach (var p in State.Players) p.HasPassed = false;
        StartTurn();
    }

    private void AdvanceSeasonTurn()
    {
        if (State.ConsecutivePasses >= State.Players.Count)
        {
            EndSeason();
            return;
        }
        State.CurrentPlayerIndex = NextSeat(State.CurrentPlayerIndex);
        StartTurn();
    }

    private void EndSeason()
    {
        // Discard Action cards; keep Epic Tales; return unplayed non-chieftain advantages.
        foreach (var p in State.Players)
        {
            var keep = new List<string>();
            foreach (var cid in p.Hand)
            {
                if (!Data.TryGetCard(cid, out var def)) { keep.Add(cid); continue; }
                if (def.Type == CardType.Action) State.ActionDiscard.Add(cid);
                else if (def.Type == CardType.Advantage) { /* returned face-up to the supply */ }
                else keep.Add(cid); // Epic Tales stay
            }
            p.Hand.Clear();
            p.Hand.AddRange(keep);
        }
        foreach (var t in State.Territories.Values) t.HasFestival = false;
        State.RoundNumber++;
        BeginAssembly();
    }

    // ------------------------------------------------------------------- API

    /// <summary>Applies a move from the pending player (or <see cref="Move.PlayerId"/>).</summary>
    public IReadOnlyList<GameEvent> Apply(Move move)
    {
        _events.Clear();
        if (State.Phase == GamePhase.GameOver) throw new InvalidOperationException("The game is over.");
        var pending = State.Pending ?? throw new InvalidOperationException("No pending decision.");
        var actor = move.PlayerId ?? pending.PlayerId;

        State.IntentLog.Add($"{actor}:{move.Type}:{move.CardId}:{move.TerritoryId}");

        switch (pending.Kind)
        {
            case PendingKind.Draft:
                Require(move.Type == MoveType.DraftPick, "Expected a draft pick.");
                RequireActor(actor, pending);
                ApplyDraftPick(move);
                break;
            case PendingKind.SeasonTurn:
                RequireActor(actor, pending);
                ApplySeasonMove(move);
                break;
            case PendingKind.ClashShelter:
                RequireActor(actor, pending);
                ApplyShelter(move);
                break;
            case PendingKind.ClashManeuver:
                RequireActor(actor, pending);
                ApplyManeuver(move);
                break;
            case PendingKind.AttackResponse:
                RequireActor(actor, pending);
                ApplyAttackResponse(move);
                break;
            case PendingKind.Reaction:
                RequireActor(actor, pending);
                ApplyReaction(move);
                break;
            default:
                throw new InvalidOperationException($"Cannot act during {pending.Kind}.");
        }
        SyncRngCursor();
        return _events;
    }

    private void ApplySeasonMove(Move move)
    {
        var player = State.CurrentPlayer;
        switch (move.Type)
        {
            case MoveType.Pass:
                Require(!(player == State.Brenn && !State.BrennHasOpened), "The Brenn must open the Season.");
                player.HasPassed = true;
                State.ConsecutivePasses++;
                Emit("Pass", player.PlayerId);
                FinishTurn();
                break;

            case MoveType.TakePretender:
                Require(!(player == State.Brenn && !State.BrennHasOpened), "The Brenn must open the Season.");
                Require(!player.HasPretenderToken, "You already hold a Pretender token.");
                Require(State.PretendersRemaining > 0, "No Pretender tokens left.");
                Require(VictoryEvaluator.MeetsAny(State, player), "You meet no victory condition.");
                player.HasPretenderToken = true;
                State.PretendersRemaining--;
                State.ConsecutivePasses = 0;
                Emit("TakePretender", player.PlayerId);
                FinishTurn();
                break;

            case MoveType.PlayCard:
                PlayCard(player, move);
                break;

            case MoveType.Resign:
                player.HasPassed = true;
                Emit("Resign", player.PlayerId);
                AdvanceSeasonTurn();
                break;

            default:
                throw new InvalidOperationException($"Illegal Season move: {move.Type}.");
        }
    }

    // ------------------------------------------------------- effect mutators
    // These are the verbs that card handlers call. They are deliberately small and
    // side-effect-explicit so behaviour is easy to test and reason about.

    public void GainDeed(PlayerState player)
    {
        if (State.DeedsRemaining <= 0) return;
        player.Deeds++;
        State.DeedsRemaining--;
        Emit("DeedGained", player.PlayerId);
    }

    public void PlaceClans(PlayerState player, TerritoryState territory, int amount)
    {
        amount = Math.Min(amount, player.ClanReserve);
        if (amount <= 0) return;
        territory.AddClans(player.Color, amount);
        player.ClanReserve -= amount;
        Emit("ClansPlaced", player.PlayerId, TerritoryId: territory.InstanceId, Detail: amount.ToString());
    }

    public void RemoveClan(TerritoryState territory, ClanColor color)
    {
        if (territory.ClansOf(color) <= 0) return;
        territory.AddClans(color, -1);
        var owner = State.PlayerByColor(color);
        if (State.ActiveClash is { } clash && clash.TerritoryId == territory.InstanceId && clash.CauldronColor == color)
        {
            // Dagda's Cauldron keeps it until the clash ends.
            clash.CauldronCount++;
            if (clash.Sheltered.GetValueOrDefault(color) > territory.ClansOf(color)) clash.Sheltered[color] = territory.ClansOf(color);
            Emit("ClanRemoved", owner?.PlayerId, TerritoryId: territory.InstanceId, Detail: "cauldron");
            return;
        }
        if (owner is not null) owner.ClanReserve++;
        // A sheltered clan count can never exceed the clans actually there.
        if (State.ActiveClash is { } c && c.TerritoryId == territory.InstanceId && c.Sheltered.GetValueOrDefault(color) > territory.ClansOf(color))
            c.Sheltered[color] = territory.ClansOf(color);
        Emit("ClanRemoved", owner?.PlayerId, TerritoryId: territory.InstanceId);
    }

    public void BuildCitadel(TerritoryState territory)
    {
        if (State.CitadelsRemaining <= 0 || territory.DefinitionId == "territory.swamp") return;
        territory.Citadels++;
        State.CitadelsRemaining--;
        Emit("BuildingPlaced", TerritoryId: territory.InstanceId, Detail: "Citadel");
    }

    public void BuildSanctuary(TerritoryState territory)
    {
        if (State.SanctuariesRemaining <= 0) return;
        territory.Sanctuaries++;
        State.SanctuariesRemaining--;
        Emit("BuildingPlaced", TerritoryId: territory.InstanceId, Detail: "Sanctuary");
    }

    /// <summary>Moves clans between territories; starts a clash if opponents are present at the destination.</summary>
    public void MoveClans(PlayerState player, TerritoryState from, TerritoryState to, int amount, bool startClash = true)
    {
        amount = Math.Min(amount, from.ClansOf(player.Color));
        if (amount <= 0 || from == to) return;
        from.AddClans(player.Color, -amount);
        to.AddClans(player.Color, amount);
        Emit("ClansMoved", player.PlayerId, TerritoryId: to.InstanceId, Detail: amount.ToString());
        MountainsToll(player, to, amount);
        if (startClash && to.IsPresent(player.Color) && to.Clans.Any(kv => kv.Key != player.Color && kv.Value > 0))
            StartClash(to.InstanceId, player.PlayerId);
    }

    public void TakeAdvantage(PlayerState player, string advantageId)
    {
        if (!player.Hand.Contains(advantageId)) player.Hand.Add(advantageId);
        Emit("AdvantageTaken", player.PlayerId, advantageId);
    }

    public TerritoryState? Territory(string? instanceId)
        => instanceId is not null && State.Territories.TryGetValue(instanceId, out var t) ? t : null;

    // ------------------------------------------------------------- clash flow

    /// <summary>Begins (or queues) a clash in a territory, instigated by a player.</summary>
    public void StartClash(string territoryId, string instigatorId)
    {
        if (State.ActiveClash is not null)
        {
            if (territoryId != State.ActiveClash.TerritoryId &&
                !State.ActiveClash.QueuedTerritories.Contains(territoryId))
                State.ActiveClash.QueuedTerritories.Add(territoryId);
            return;
        }
        var order = TurnOrderFrom(State.Players.FindIndex(p => p.PlayerId == instigatorId))
            .Select(s => State.Players[s].PlayerId).ToList();
        var clash = new ClashState { TerritoryId = territoryId, InstigatorId = instigatorId, Order = order };
        State.ActiveClash = clash;
        State.Phase = GamePhase.Clash;
        Emit("ClashStarted", instigatorId, TerritoryId: territoryId);

        var territory = State.Territories[territoryId];
        if (territory.HasFestival && !clash.FestivalApplied)
        {
            clash.FestivalApplied = true;
            RemoveClan(territory, State.PlayerById(instigatorId)!.Color);
        }
        BeginCitadelStep();
    }

    private void BeginCitadelStep()
    {
        var clash = State.ActiveClash!;
        clash.InResolution = false;
        clash.Cursor = 0;
        PromptNextShelter();
    }

    private void PromptNextShelter()
    {
        var clash = State.ActiveClash!;
        var territory = State.Territories[clash.TerritoryId];
        // Other players (not the instigator), in turn order, may shelter while citadels remain.
        while (clash.Cursor < clash.Order.Count)
        {
            var pid = clash.Order[clash.Cursor];
            if (pid != clash.InstigatorId && clash.ShelteredTotal < territory.TotalCitadels)
            {
                var pl = State.PlayerById(pid)!;
                var exposed = territory.ClansOf(pl.Color) - clash.Sheltered.GetValueOrDefault(pl.Color);
                if (exposed > 0)
                {
                    State.Pending = new PendingDecision { Kind = PendingKind.ClashShelter, PlayerId = pid };
                    return;
                }
            }
            clash.Cursor++;
        }
        BeginResolution();
    }

    private void ApplyShelter(Move move)
    {
        var clash = State.ActiveClash!;
        var territory = State.Territories[clash.TerritoryId];
        var player = State.PlayerById(move.PlayerId ?? State.Pending!.PlayerId)!;
        if (move.Type == MoveType.ClashShelter && clash.ShelteredTotal < territory.TotalCitadels)
        {
            clash.Sheltered[player.Color] = clash.Sheltered.GetValueOrDefault(player.Color) + 1;
            Emit("ClanSheltered", player.PlayerId, TerritoryId: territory.InstanceId);
            // The same player may shelter again if citadels and clans remain.
            PromptNextShelter();
        }
        else
        {
            clash.Cursor++;
            PromptNextShelter();
        }
    }

    private void BeginResolution()
    {
        var clash = State.ActiveClash!;
        clash.InResolution = true;
        clash.Cursor = 0;
        clash.AgreedToEnd.Clear();
        // The Highlands advantage may choose who maneuvers first.
        State.Reaction = new ReactionWindow
        {
            Trigger = ReactionTrigger.ResolutionStart,
            Queue = TurnOrderFrom(State.Players.FindIndex(p => p.PlayerId == clash.InstigatorId)).Select(i => State.Players[i].PlayerId).ToList(),
        };
        ContinueReaction();
    }

    private int Exposed(ClashState clash, ClanColor color)
    {
        var t = State.Territories[clash.TerritoryId];
        return t.ClansOf(color) - clash.Sheltered.GetValueOrDefault(color);
    }

    private void PromptNextManeuver()
    {
        var clash = State.ActiveClash!;
        // End the clash if no exposed clans remain at all.
        var anyExposed = State.Players.Any(p => Exposed(clash, p.Color) > 0);
        if (!anyExposed) { EndClash(); return; }

        // Highlands / Warlord / own Triskels: a chosen player makes the next maneuver.
        if (clash.NextManeuverPlayerId is { } forced)
        {
            clash.NextManeuverPlayerId = null;
            var fp = State.PlayerById(forced);
            if (fp is not null && Exposed(clash, fp.Color) > 0)
            {
                clash.Cursor = Math.Max(0, clash.Order.IndexOf(forced));
                State.Pending = new PendingDecision { Kind = PendingKind.ClashManeuver, PlayerId = forced };
                return;
            }
        }

        // Find the next player (in order, cycling) who has exposed clans.
        for (var step = 0; step < clash.Order.Count; step++)
        {
            var idx = (clash.Cursor + step) % clash.Order.Count;
            var pid = clash.Order[idx];
            var pl = State.PlayerById(pid)!;
            if (Exposed(clash, pl.Color) > 0)
            {
                clash.Cursor = idx;
                State.Pending = new PendingDecision { Kind = PendingKind.ClashManeuver, PlayerId = pid };
                return;
            }
        }
        EndClash();
    }

    private void ApplyManeuver(Move move)
    {
        var clash = State.ActiveClash!;
        var player = State.PlayerById(move.PlayerId ?? State.Pending!.PlayerId)!;
        var territory = State.Territories[clash.TerritoryId];

        switch (move.Type)
        {
            case MoveType.EndClash:
                // A player may offer to end; the clash ends only if everyone with exposed clans agrees.
                clash.AgreedToEnd.Add(player.PlayerId);
                var involved = State.Players.Where(p => Exposed(clash, p.Color) > 0).Select(p => p.PlayerId);
                if (involved.All(clash.AgreedToEnd.Contains)) { EndClash(); return; }
                clash.Cursor = (clash.Cursor + 1) % clash.Order.Count;
                PromptNextManeuver();
                break;

            case MoveType.Attack:
                DeclareAttack(player, move);
                break;

            case MoveType.PlayCard:
                ApplyClashTriskel(player, move);
                break;

            case MoveType.Withdraw:
            {
                var dests = AdjacentChieftainTerritories(player, territory);
                Require(dests.Count > 0, "Cannot Withdraw: you are chieftain of no adjacent territory.");
                var to = Territory(move.ToTerritoryId) ?? dests[0];
                var amount = move.Amount > 0 ? move.Amount : Exposed(clash, player.Color);
                amount = Math.Min(amount, Exposed(clash, player.Color));
                territory.AddClans(player.Color, -amount);
                to.AddClans(player.Color, amount);
                if (clash.Sheltered.GetValueOrDefault(player.Color) > territory.ClansOf(player.Color))
                    clash.Sheltered[player.Color] = territory.ClansOf(player.Color);
                Emit("Withdraw", player.PlayerId, TerritoryId: to.InstanceId, Detail: amount.ToString());
                MountainsToll(player, to, amount);
                clash.ManeuversMade++;
                AfterManeuver();
                break;
            }

            default:
                throw new InvalidOperationException($"Illegal maneuver: {move.Type}.");
        }
    }

    private void AfterManeuver()
    {
        var clash = State.ActiveClash!;
        clash.Cursor = (clash.Cursor + 1) % clash.Order.Count;
        PromptNextManeuver();
    }

    private void EndClash()
    {
        var clash = State.ActiveClash!;
        if (clash.CauldronColor is { } cc && clash.CauldronCount > 0)
        {
            // Dagda's Cauldron: up to three kept clans return to the territory, the rest to their owner.
            var owner = State.PlayerByColor(cc);
            var back = Math.Min(3, clash.CauldronCount);
            State.Territories[clash.TerritoryId].AddClans(cc, back);
            if (owner is not null) owner.ClanReserve += clash.CauldronCount - back;
            Emit("ClansPlaced", owner?.PlayerId, TerritoryId: clash.TerritoryId, Detail: back.ToString());
        }
        Emit("ClashEnded", TerritoryId: clash.TerritoryId);
        State.ActiveClash = null;

        // Resolve any queued clashes (e.g. from Migration) before returning to the Season.
        while (clash.QueuedTerritories.Count > 0)
        {
            var next = clash.QueuedTerritories[0];
            clash.QueuedTerritories.RemoveAt(0);
            var t = State.Territories[next];
            if (t.Clans.Count(kv => kv.Value > 0) > 1)
            {
                StartClash(next, clash.InstigatorId);
                return;
            }
        }

        State.Phase = GamePhase.Season;
        FinishTurn();
    }

    // ---------------------------------------------------------- legal moves

    /// <summary>The legal moves available to the pending player (menu-level; targets filled by caller).</summary>
    public IReadOnlyList<Move> LegalMoves()
    {
        var pending = State.Pending;
        if (pending is null) return Array.Empty<Move>();
        var player = State.PlayerById(pending.PlayerId)!;
        var list = new List<Move>();
        switch (pending.Kind)
        {
            case PendingKind.Draft:
                foreach (var c in State.Draft!.Hands[State.Players.IndexOf(player)].Distinct())
                    list.Add(new Move { Type = MoveType.DraftPick, PlayerId = player.PlayerId, CardId = c });
                break;

            case PendingKind.SeasonTurn:
                foreach (var c in player.Hand.Distinct())
                    if (CanPlayAsSeason(player, c) || CanPlayFreeLook(player, c))
                        list.Add(new Move { Type = MoveType.PlayCard, PlayerId = player.PlayerId, CardId = c });
                if (!(player == State.Brenn && !State.BrennHasOpened))
                {
                    list.Add(Move.Pass(player.PlayerId));
                    if (!player.HasPretenderToken && State.PretendersRemaining > 0 && VictoryEvaluator.MeetsAny(State, player))
                        list.Add(new Move { Type = MoveType.TakePretender, PlayerId = player.PlayerId });
                }
                break;

            case PendingKind.ClashShelter:
                list.Add(new Move { Type = MoveType.ClashShelter, PlayerId = player.PlayerId });
                list.Add(new Move { Type = MoveType.ClashSkipShelter, PlayerId = player.PlayerId });
                break;

            case PendingKind.ClashManeuver:
                var clash = State.ActiveClash!;
                var territory = State.Territories[clash.TerritoryId];
                var ironMine = clash.NoTriskels ? null : HeldCard(player, "advantage.iron_mine");
                foreach (var opp in State.Players.Where(p => p != player && Exposed(clash, p.Color) > 0))
                {
                    list.Add(new Move { Type = MoveType.Attack, PlayerId = player.PlayerId, TargetPlayerId = opp.PlayerId });
                    if (ironMine is not null)
                        list.Add(new Move { Type = MoveType.Attack, PlayerId = player.PlayerId, TargetPlayerId = opp.PlayerId, CardId = ironMine });
                }
                foreach (var c in ManeuverTriskels(player, clash))
                    list.Add(new Move { Type = MoveType.PlayCard, PlayerId = player.PlayerId, CardId = c });
                if (AdjacentChieftainTerritories(player, territory).Count > 0)
                    list.Add(new Move { Type = MoveType.Withdraw, PlayerId = player.PlayerId });
                list.Add(new Move { Type = MoveType.EndClash, PlayerId = player.PlayerId });
                break;

            case PendingKind.AttackResponse:
            {
                var c2 = State.ActiveClash!;
                list.Add(new Move { Type = MoveType.AttackRemoveClan, PlayerId = player.PlayerId });
                if (!c2.PendingAttackIronMine && HasPlayableActionCard(player))
                    list.Add(new Move { Type = MoveType.AttackDiscardCard, PlayerId = player.PlayerId });
                foreach (var c in DefenceTriskels(player, c2))
                    list.Add(new Move { Type = MoveType.PlayCard, PlayerId = player.PlayerId, CardId = c });
                break;
            }

            case PendingKind.Reaction:
                foreach (var c in ReactionCards(player))
                    list.Add(new Move { Type = MoveType.PlayCard, PlayerId = player.PlayerId, CardId = c });
                list.Add(Move.Pass(player.PlayerId));
                break;
        }
        return list;
    }

    // ----------------------------------------------------------- small helpers

    private List<TerritoryState> AdjacentChieftainTerritories(PlayerState player, TerritoryState from)
        => from.Adjacent.Select(id => State.Territories[id])
            .Where(t => t.Chieftain() == player.Color).ToList();

    private bool HasPlayableActionCard(PlayerState p)
        => p.Hand.Any(c => Data.TryGetCard(c, out var d) && d.Type == CardType.Action);

    private string? FirstActionCard(PlayerState p)
        => p.Hand.FirstOrDefault(c => Data.TryGetCard(c, out var d) && d.Type == CardType.Action);

    private int Direction() => State.Direction == TurnDirection.Clockwise ? 1 : -1;
    private static int Mod(int a, int n) => ((a % n) + n) % n;
    private int NextSeat(int seat) => Mod(seat + Direction(), State.Players.Count);

    /// <summary>Seat indices in turn order starting at <paramref name="startSeat"/>.</summary>
    private List<int> TurnOrderFrom(int startSeat)
    {
        var n = State.Players.Count;
        var order = new List<int>(n);
        var s = startSeat;
        for (var i = 0; i < n; i++) { order.Add(s); s = NextSeat(s); }
        return order;
    }

    private void Emit(string kind, string? playerId = null, string? cardId = null,
        string? TerritoryId = null, string? Detail = null)
        => _events.Add(new GameEvent(kind, playerId, cardId, TerritoryId, Detail));

    private static void Require(bool cond, string message)
    {
        if (!cond) throw new InvalidOperationException(message);
    }

    private void RequireActor(string actor, PendingDecision pending)
        => Require(actor == pending.PlayerId, $"It is not {actor}'s turn.");
}

internal static class ListExtensions
{
    public static string TakeFirst(this List<string> list)
    {
        var v = list[0];
        list.RemoveAt(0);
        return v;
    }
}
