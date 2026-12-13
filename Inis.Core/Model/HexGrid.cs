namespace Inis.Core.Model;

/// <summary>
/// Axial hex coordinates for island tiles. Territories are adjacent exactly when their hexes touch,
/// so the client can draw the real island shape and the engine's adjacency matches what players see.
/// </summary>
public static class HexGrid
{
    /// <summary>The six axial neighbour offsets, in a fixed order (deterministic placement).</summary>
    public static readonly (int Q, int R)[] Directions = { (1, 0), (1, -1), (0, -1), (-1, 0), (-1, 1), (0, 1) };

    public static IEnumerable<(int Q, int R)> Neighbours(int q, int r) => Directions.Select(d => (q + d.Q, r + d.R));

    public static int Distance((int Q, int R) a, (int Q, int R) b)
    {
        var dq = a.Q - b.Q; var dr = a.R - b.R;
        return (Math.Abs(dq) + Math.Abs(dr) + Math.Abs(dq + dr)) / 2;
    }

    /// <summary>
    /// Picks a free hex for a new tile: it must touch at least two placed tiles when the island has two or
    /// more (the INIS placement rule), must touch <paramref name="anchor"/> when given, and otherwise prefers
    /// hexes touching more tiles and closest to the island's centre. Fully deterministic.
    /// </summary>
    public static (int Q, int R) PickFreeHex(IReadOnlyCollection<TerritoryState> placed, TerritoryState? anchor = null)
    {
        if (placed.Count == 0) return (0, 0);
        var occupied = placed.Select(t => (t.HexQ, t.HexR)).ToHashSet();
        var candidates = new HashSet<(int Q, int R)>();
        foreach (var t in anchor is null ? placed : new[] { anchor })
            foreach (var n in Neighbours(t.HexQ, t.HexR))
                if (!occupied.Contains(n)) candidates.Add(n);

        int Touching((int Q, int R) h) => Neighbours(h.Q, h.R).Count(occupied.Contains);
        var need = placed.Count >= 2 ? 2 : 1;
        var ranked = candidates
            .OrderByDescending(h => Touching(h) >= need)
            .ThenByDescending(h => Math.Min(Touching(h), 3))
            .ThenBy(h => Distance(h, (0, 0)))
            .ThenBy(h => h.Q).ThenBy(h => h.R)
            .ToList();
        return ranked.Count > 0 ? ranked[0] : (0, 0);
    }

    /// <summary>Puts <paramref name="tile"/> at (q, r) and links it to every placed tile whose hex touches it.</summary>
    public static void Place(TerritoryState tile, (int Q, int R) at, IEnumerable<TerritoryState> placed)
    {
        tile.HexQ = at.Q; tile.HexR = at.R; tile.HasHex = true;
        foreach (var other in placed)
        {
            if (other == tile || !other.HasHex) continue;
            if (Distance((other.HexQ, other.HexR), at) != 1) continue;
            tile.Adjacent.Add(other.InstanceId);
            other.Adjacent.Add(tile.InstanceId);
        }
    }
}
