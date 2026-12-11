using System.Security.Claims;
using InisServer.Game;

namespace InisServer.Endpoints;

/// <summary>
/// The authoritative game WebSocket. A connected, authenticated client streams intents and
/// receives per-player redacted <c>StateSync</c>/<c>Event</c>/<c>TurnPrompt</c> messages from
/// its <see cref="GameSession"/>. Reconnection replays a full StateSync; users without a seat
/// connect as spectators. See docs/protocol.md.
/// </summary>
public static class GameEndpoints
{
    private static readonly System.Text.Json.JsonSerializerOptions WebJson = new(System.Text.Json.JsonSerializerDefaults.Web);

    public static void MapGameEndpoints(this IEndpointRouteBuilder app)
    {
        // Authoritative game WebSocket. Authenticated via ?access_token=... (see Program.cs).
        app.Map("/ws/game/{id:guid}", async (HttpContext ctx, Guid id, GameSessionManager mgr) =>
        {
            if (!ctx.WebSockets.IsWebSocketRequest)
            {
                ctx.Response.StatusCode = StatusCodes.Status400BadRequest;
                return;
            }
            if (ctx.User.Identity?.IsAuthenticated != true ||
                ctx.User.FindFirstValue("sub") is not { } sub || !Guid.TryParse(sub, out var userId))
            {
                ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return;
            }

            var session = await mgr.GetSessionAsync(id, ctx.RequestAborted);
            if (session is null)
            {
                ctx.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }

            using var socket = await ctx.WebSockets.AcceptWebSocketAsync();
            await session.RunConnectionAsync(socket, userId, ctx.RequestAborted);
        });

        // Lobby push: the lobby view (same JSON as GET /lobbies/{id}) is sent on connect and
        // whenever it changes, until the game starts (the last message carries gameId) or the
        // client goes away. Replaces REST polling; clients fall back to polling if it fails.
        app.Map("/ws/lobby/{id:guid}", async (HttpContext ctx, Guid id, GameSessionManager mgr) =>
        {
            if (!ctx.WebSockets.IsWebSocketRequest) { ctx.Response.StatusCode = 400; return; }
            if (ctx.User.FindFirstValue("sub") is not { } sub || !Guid.TryParse(sub, out var userId))
            { ctx.Response.StatusCode = 401; return; }
            if (mgr.Get(id) is null) { ctx.Response.StatusCode = 404; return; }

            using var socket = await ctx.WebSockets.AcceptWebSocketAsync();
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ctx.RequestAborted);
            // Drain client frames so a close is noticed promptly.
            var reader = Task.Run(async () =>
            {
                var buf = new byte[1024];
                try
                {
                    while (socket.State == System.Net.WebSockets.WebSocketState.Open)
                    {
                        var r = await socket.ReceiveAsync(buf, cts.Token);
                        if (r.MessageType == System.Net.WebSockets.WebSocketMessageType.Close) break;
                    }
                }
                catch { }
                cts.Cancel();
            });

            string? last = null;
            try
            {
                while (!cts.IsCancellationRequested && socket.State == System.Net.WebSockets.WebSocketState.Open)
                {
                    var lobby = mgr.Get(id);
                    if (lobby is null) break;
                    var json = System.Text.Json.JsonSerializer.Serialize(LobbyEndpoints.View(lobby, userId), WebJson);
                    if (json != last)
                    {
                        await socket.SendAsync(System.Text.Encoding.UTF8.GetBytes(json),
                            System.Net.WebSockets.WebSocketMessageType.Text, true, cts.Token);
                        last = json;
                    }
                    if (lobby.GameId is not null) break;
                    await Task.Delay(250, cts.Token);
                }
                if (socket.State == System.Net.WebSockets.WebSocketState.Open)
                    await socket.CloseAsync(System.Net.WebSockets.WebSocketCloseStatus.NormalClosure, "done", CancellationToken.None);
            }
            catch (OperationCanceledException) { }
            catch (System.Net.WebSockets.WebSocketException) { }
            cts.Cancel();
            await reader;
        });
    }
}
