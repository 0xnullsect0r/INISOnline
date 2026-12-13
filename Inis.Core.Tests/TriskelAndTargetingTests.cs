using Inis.Core.Ai;
using Inis.Core.Model;
using Inis.Core.Moves;
using Inis.Core.Rules;
using Xunit;
using static Inis.Core.Tests.EngineTestHelpers;

namespace Inis.Core.Tests;

/// <summary>One-tap card plays (the engine fills open choices) and the Triskel windows.</summary>
public class TriskelAndTargetingTests
{
    private static Move Play(string card, string? territory = null) =>
        new() { Type = MoveType.PlayCard, CardId = card, TerritoryId = territory };

    [Fact]
    public void Conquest_With_Only_A_Tapped_Destination_Moves_Clans_In()
    {
        var s = NewState(2);
        var home = AddTerritory(s, "T0", (ClanColor.Red, 3));
        var target = AddTerritory(s, "T1");
        Link(home, target);
        s.Players[0].Hand.Add("action.conquest");
        SeasonEngine(s).Apply(Play("action.conquest", "T1"));
        Assert.Equal(2, target.ClansOf(ClanColor.Red));   // all but one where you stand alone
        Assert.Equal(1, home.ClansOf(ClanColor.Red));
    }

    [Fact]
    public void Migration_With_Only_A_Tapped_Source_Spreads_Out()
    {
        var s = NewState(2);
        var home = AddTerritory(s, "T0", (ClanColor.Red, 3));
        var a = AddTerritory(s, "T1");
        var b = AddTerritory(s, "T2");
        Link(home, a); Link(home, b);
        s.Players[0].Hand.Add("action.migration");
        SeasonEngine(s).Apply(Play("action.migration", "T0"));
        Assert.Equal(1, home.ClansOf(ClanColor.Red));
        Assert.True(a.IsPresent(ClanColor.Red) && b.IsPresent(ClanColor.Red));
    }

    [Fact]
    public void Triskel_Only_Cards_Are_Not_Season_Plays()
    {
        var s = NewState(2);
        AddTerritory(s, "T0", (ClanColor.Red, 1));
        s.Players[0].Hand.AddRange(new[] { "action.geis", "epic.ogmas_eloquence", "action.new_clans" });
        var legal = SeasonEngine(s).LegalMoves().Where(m => m.Type == MoveType.PlayCard).Select(m => m.CardId).ToList();
        Assert.Equal(new[] { "action.new_clans" }, legal);
    }

    [Fact]
    public void Geis_Cancels_An_Opponents_Action_Card()
    {
        var s = NewState(2);
        var t = AddTerritory(s, "T0", (ClanColor.Red, 1), (ClanColor.Blue, 1));
        s.Players[0].Hand.Add("action.new_clans");
        s.Players[1].Hand.Add("action.geis");
        var e = SeasonEngine(s);
        e.Apply(Play("action.new_clans", "T0"));
        Assert.Equal(PendingKind.Reaction, e.Pending!.Kind);
        Assert.Equal("p1", e.Pending.PlayerId);
        e.Apply(new Move { Type = MoveType.PlayCard, CardId = "action.geis", PlayerId = "p1" });
        Assert.Equal(1, t.ClansOf(ClanColor.Red));                 // no clans placed
        Assert.Contains("action.new_clans", s.ActionDiscard);
        Assert.Contains("action.geis", s.ActionDiscard);
    }

    [Fact]
    public void Declining_A_Counter_Lets_The_Card_Resolve()
    {
        var s = NewState(2);
        var t = AddTerritory(s, "T0", (ClanColor.Red, 1));
        s.Players[0].Hand.Add("action.new_clans");
        s.Players[1].Hand.Add("action.geis");
        var e = SeasonEngine(s);
        e.Apply(Play("action.new_clans", "T0"));
        e.Apply(Move.Pass("p1"));
        Assert.Equal(3, t.ClansOf(ClanColor.Red));
        Assert.Contains("action.geis", s.Players[1].Hand);
    }

    [Fact]
    public void Valley_Is_Offered_After_Your_Season_Card()
    {
        var s = NewState(2);
        var t = AddTerritory(s, "T0", (ClanColor.Red, 1));
        s.Players[0].Hand.AddRange(new[] { "action.new_clans", "advantage.valley" });
        var e = SeasonEngine(s);
        e.Apply(Play("action.new_clans", "T0"));
        Assert.Equal(PendingKind.Reaction, e.Pending!.Kind);
        Assert.Equal("p0", e.Pending.PlayerId);
        e.Apply(new Move { Type = MoveType.PlayCard, CardId = "advantage.valley" });
        Assert.Equal(4, t.ClansOf(ClanColor.Red));
        Assert.Contains("advantage.valley", s.PlayedAdvantages);
        Assert.Equal(PendingKind.SeasonTurn, e.Pending!.Kind);
        Assert.Equal("p1", e.Pending.PlayerId);
    }

    private static (GameState s, GameEngine e, TerritoryState t) ClashIn(string territoryDef)
    {
        var s = NewState(2);
        var t = AddTerritory(s, "T0", (ClanColor.Red, 2), (ClanColor.Blue, 2));
        s.Territories["T0"] = new TerritoryState { InstanceId = "T0", DefinitionId = territoryDef, Clans = t.Clans };
        var e = SeasonEngine(s);
        e.StartClash("T0", "p0");
        // no Citadels: straight to maneuvers, instigator first
        return (s, e, s.Territories["T0"]);
    }

    [Fact]
    public void Hills_Ignores_An_Attack_In_The_Hills()
    {
        var (s, e, t) = ClashIn("territory.hills");
        s.Players[1].Hand.Add("advantage.hills");
        Assert.Equal(PendingKind.ClashManeuver, e.Pending!.Kind);
        e.Apply(new Move { Type = MoveType.Attack, TargetPlayerId = "p1" });
        Assert.Equal(PendingKind.AttackResponse, e.Pending!.Kind);
        e.Apply(new Move { Type = MoveType.PlayCard, CardId = "advantage.hills", PlayerId = "p1" });
        Assert.Equal(2, t.ClansOf(ClanColor.Blue));
    }

    [Fact]
    public void Ogmas_Eloquence_Ends_The_Clash_As_A_Maneuver()
    {
        var (s, e, _) = ClashIn("territory.plains");
        s.Players[0].Hand.Add("epic.ogmas_eloquence");
        Assert.Contains(e.LegalMoves(), m => m.CardId == "epic.ogmas_eloquence");
        e.Apply(new Move { Type = MoveType.PlayCard, CardId = "epic.ogmas_eloquence" });
        Assert.Null(s.ActiveClash);
        Assert.Contains("epic.ogmas_eloquence", s.EpicDiscard);
    }

    [Fact]
    public void Dagdas_Cauldron_Returns_Lost_Clans_When_The_Clash_Ends()
    {
        var (s, e, t) = ClashIn("territory.plains");
        s.Players[1].Hand.Add("epic.dagdas_cauldron");
        e.Apply(new Move { Type = MoveType.Attack, TargetPlayerId = "p1" });
        e.Apply(new Move { Type = MoveType.PlayCard, CardId = "epic.dagdas_cauldron", PlayerId = "p1" });
        Assert.Equal(1, t.ClansOf(ClanColor.Blue));
        // Close the after-attack window if one opened, then everybody agrees to stop.
        var guard = 0;
        while (s.ActiveClash is not null && guard++ < 10)
            e.Apply(e.LegalMoves().FirstOrDefault(m => m.Type == MoveType.EndClash) ?? Move.Pass(e.Pending!.PlayerId));
        Assert.Null(s.ActiveClash);
        Assert.Equal(2, t.ClansOf(ClanColor.Blue));
        Assert.Equal(10, s.Players[1].ClanReserve);
    }

    [Fact]
    public void Moving_Into_The_Mountains_Costs_A_Clan_Or_A_Card()
    {
        var s = NewState(2);
        var home = AddTerritory(s, "T0", (ClanColor.Red, 4));
        var mountains = new TerritoryState { InstanceId = "T1", DefinitionId = "territory.mountains" };
        s.Territories["T1"] = mountains;
        Link(home, mountains);
        s.Players[0].Hand.Add("action.conquest");
        SeasonEngine(s).Apply(Play("action.conquest", "T1"));
        Assert.Equal(2, mountains.ClansOf(ClanColor.Red));   // moved 3, lost 1 to the Mountains
        Assert.Equal(12, home.ClansOf(ClanColor.Red) + mountains.ClansOf(ClanColor.Red) + s.Players[0].ClanReserve);
    }

    [Fact]
    public void A_Player_With_No_Clans_On_The_Island_Places_Two()
    {
        var s = NewState(2);
        var t = AddTerritory(s, "T0", (ClanColor.Red, 1));
        s.Players[0].Hand.Add("action.bard");
        s.EpicDeck.Add("epic.eriu");
        s.Players[1].Deeds = 1;
        var e = SeasonEngine(s);
        e.Apply(Play("action.bard"));          // p0's turn ends; p1 (no clans) starts theirs
        Assert.Equal("p1", e.Pending!.PlayerId);
        Assert.Equal(2, s.Territories.Values.Sum(x => x.ClansOf(ClanColor.Blue)));
        Assert.Equal(0, s.Players[1].Deeds);
    }

    [Theory]
    [InlineData(2)] [InlineData(3)] [InlineData(4)]
    public void Ai_Games_Use_Triskel_Cards(int players)
    {
        var colors = new[] { ClanColor.Red, ClanColor.Blue, ClanColor.Green, ClanColor.Yellow };
        var triskels = 0;
        for (var seed = 0; seed < 20; seed++)
        {
            var e = GameEngine.Create("g", seed, Enumerable.Range(0, players)
                .Select(i => new SeatConfig($"p{i}", $"P{i}", colors[i], IsAi: true)).ToList());
            var moves = 0;
            while (e.State.Phase != GamePhase.GameOver && moves++ < 4000)
                triskels += e.Apply(HeuristicAi.ChooseMove(e)).Count(ev => ev.Kind == "CardPlayed" && ev.Detail == "Triskel");
        }
        Assert.True(triskels > 0, "No Triskel card was ever played in AI games.");
    }
}
