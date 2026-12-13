using System.Runtime.InteropServices.JavaScript;
using System.Text.Json;
using Inis.Core.Ai;
using Inis.Core.Model;
using Inis.Core.Moves;
using Inis.Core.Net;
using Inis.Core.Rules;

namespace Inis.Wasm;

/// <summary>
/// The JS-facing engine API. Every value crosses the boundary as JSON (the same shapes the
/// server sends over the WebSocket, via <see cref="InisJson"/>), so the client renders local
/// and online games with one code path. Games are kept by handle.
/// </summary>
public static partial class EngineHost
{
    private static readonly Dictionary<int, GameEngine> Games = new();
    private static int _next = 1;

    public static void Main() { }

    private sealed record SeatIn(string PlayerId, string DisplayName, ClanColor Color, bool IsAi);
    private sealed record CreateIn(int Seed, List<SeatIn> Seats, bool Seasons, bool Extended);

    /// <summary>Creates a game; returns its handle.</summary>
    [JSExport]
    public static int Create(string json)
    {
        var req = JsonSerializer.Deserialize<CreateIn>(json, InisJson.Options)!;
        var seats = req.Seats.Select(s => new SeatConfig(s.PlayerId, s.DisplayName, s.Color, s.IsAi)).ToList();
        var engine = GameEngine.Create("local", req.Seed, seats, options: new GameOptions(req.Seasons, req.Extended));
        var id = _next++;
        Games[id] = engine;
        return id;
    }

    /// <summary>Restores a game from <see cref="Save"/>'s JSON; returns its handle.</summary>
    [JSExport]
    public static int Load(string stateJson)
    {
        var id = _next++;
        Games[id] = new GameEngine(InisJson.DeserializeState(stateJson));
        return id;
    }

    [JSExport] public static string Save(int game) => InisJson.SerializeState(Games[game].State);

    /// <summary>The state as <paramref name="viewer"/> may see it (null/empty = public view only).</summary>
    [JSExport]
    public static string View(int game, string? viewer)
        => JsonSerializer.Serialize(PlayerView.Redact(Games[game].State, string.IsNullOrEmpty(viewer) ? null : viewer), InisJson.Options);

    [JSExport]
    public static string LegalMoves(int game) => JsonSerializer.Serialize(Games[game].LegalMoves(), InisJson.Options);

    /// <summary>Applies a move; returns the events (unredacted: the caller redacts per viewer) or {"error"}.</summary>
    [JSExport]
    public static string Apply(int game, string moveJson)
    {
        try
        {
            var move = JsonSerializer.Deserialize<Move>(moveJson, InisJson.Options)!;
            return JsonSerializer.Serialize(Games[game].Apply(move), InisJson.Options);
        }
        catch (Exception ex) { return JsonSerializer.Serialize(new { error = ex.Message }); }
    }

    /// <summary>Lets the AI choose and apply a move for the pending (AI) seat; returns [move, events].</summary>
    [JSExport]
    public static string AiStep(int game)
    {
        var e = Games[game];
        var move = HeuristicAi.ChooseMove(e);
        var events = e.Apply(move);
        return JsonSerializer.Serialize(new { move, events }, InisJson.Options);
    }

    /// <summary>An event as <paramref name="viewer"/> may see it.</summary>
    [JSExport]
    public static string RedactEvents(string eventsJson, string? viewer)
    {
        var events = JsonSerializer.Deserialize<List<GameEvent>>(eventsJson, InisJson.Options)!;
        return JsonSerializer.Serialize(events.Select(ev => PlayerView.RedactEvent(ev, viewer)), InisJson.Options);
    }

    /// <summary>The static card/territory catalogue, for the client's card faces and names.</summary>
    [JSExport]
    public static string Catalogue()
        => JsonSerializer.Serialize(new { cards = Inis.Core.Data.GameData.Default.Cards, territories = Inis.Core.Data.GameData.Default.Territories }, InisJson.Options);

    [JSExport] public static void Dispose(int game) => Games.Remove(game);
}
