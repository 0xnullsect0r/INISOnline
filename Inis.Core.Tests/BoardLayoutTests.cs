using Inis.Core.Model;
using Inis.Core.Moves;
using Inis.Core.Rules;
using Xunit;
using static Inis.Core.Tests.EngineTestHelpers;

namespace Inis.Core.Tests;

/// <summary>Tiles sit on a hex grid; adjacency is exactly "hexes touch" so the drawn island matches the rules.</summary>
public class BoardLayoutTests
{
    private static readonly ClanColor[] Colors = { ClanColor.Red, ClanColor.Blue, ClanColor.Green, ClanColor.Yellow, ClanColor.White };

    private static void AssertAdjacencyMatchesHexes(GameState s)
    {
        var tiles = s.Territories.Values.ToList();
        Assert.All(tiles, t => Assert.True(t.HasHex));
        Assert.Equal(tiles.Count, tiles.Select(t => (t.HexQ, t.HexR)).Distinct().Count());
        foreach (var a in tiles)
            foreach (var b in tiles)
            {
                if (a == b) continue;
                var touching = HexGrid.Distance((a.HexQ, a.HexR), (b.HexQ, b.HexR)) == 1;
                Assert.Equal(touching, a.Adjacent.Contains(b.InstanceId));
            }
    }

    [Theory]
    [InlineData(2)] [InlineData(3)] [InlineData(4)] [InlineData(5)]
    public void Setup_Places_A_Connected_Hex_Island(int players)
    {
        var seats = Enumerable.Range(0, players).Select(i => new SeatConfig($"p{i}", $"P{i}", Colors[i], IsAi: true)).ToList();
        var e = GameEngine.Create("g", 7, seats, options: players == 5 ? GameOptions.Base with { SeasonsOfInis = true } : null);
        AssertAdjacencyMatchesHexes(e.State);
        var minTouch = players >= 3 ? 2 : 1;
        Assert.All(e.State.Territories.Values, t => Assert.True(t.Adjacent.Count >= minTouch));
    }

    [Fact]
    public void Exploration_Adds_A_Tile_Touching_The_Chosen_Territory_And_Another()
    {
        var s = NewState(2);
        var placed = new List<TerritoryState>();
        foreach (var id in new[] { "T0", "T1", "T2" })
        {
            var t = AddTerritory(s, id, (ClanColor.Red, 1));
            HexGrid.Place(t, HexGrid.PickFreeHex(placed), placed);
            placed.Add(t);
        }
        s.Players[0].Hand.Add("action.exploration");
        var engine = SeasonEngine(s);
        engine.Apply(new Move { Type = MoveType.PlayCard, CardId = "action.exploration", TerritoryId = "T2" });

        Assert.Equal(4, s.Territories.Count);
        var added = s.Territories["T3"];
        Assert.Contains("T2", added.Adjacent);
        Assert.True(added.Adjacent.Count >= 2);
        Assert.Equal(1, added.ClansOf(ClanColor.Red));
        AssertAdjacencyMatchesHexes(s);
    }
}
