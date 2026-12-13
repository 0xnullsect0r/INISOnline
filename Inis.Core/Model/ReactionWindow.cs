using Inis.Core.Moves;

namespace Inis.Core.Model;

/// <summary>What opened a <see cref="ReactionWindow"/> (and therefore which Triskel cards it offers).</summary>
public enum ReactionTrigger
{
    /// <summary>A Season card was declared; others may cancel it (Geis, The Dagda) before it resolves.</summary>
    CounterPlay,
    /// <summary>A Season turn ended: the player's "after you play a Season card" cards, then others' (Lug Samildanach, Oengus's Ploy).</summary>
    TurnEnd,
    /// <summary>An Attack was resolved: the attacker's after-Attack cards (Streng's Resolve, Raid, Bard).</summary>
    AfterAttack,
    /// <summary>A clash in the Highlands reached its maneuvers (Highlands advantage).</summary>
    ResolutionStart,
    /// <summary>The Action draft finished (Cathbad's Word).</summary>
    DraftEnd,
}

/// <summary>
/// An optional Triskel window. Players in <see cref="Queue"/> are asked in order; each may play one
/// of the eligible cards (and is asked again while they have more) or decline with Pass. When the
/// queue empties, the engine resumes the flow the trigger interrupted.
/// </summary>
public sealed class ReactionWindow
{
    public required ReactionTrigger Trigger { get; init; }

    /// <summary>Player ids still to be asked, in order. The head is the one being asked now.</summary>
    public List<string> Queue { get; init; } = new();

    /// <summary>The player whose play/turn/attack opened the window.</summary>
    public string? SubjectPlayerId { get; init; }

    /// <summary>The card that opened the window (the Season card played, for TurnEnd/CounterPlay).</summary>
    public string? SubjectCardId { get; init; }

    /// <summary>CounterPlay: the declared Season play, resolved when the window closes uncancelled.</summary>
    public Move? HeldPlay { get; init; }

    /// <summary>CounterPlay: set when Geis/The Dagda cancelled the held play.</summary>
    public bool Countered { get; set; }

    /// <summary>AfterAttack: true when the attack actually removed an opposing clan (Bard's Triskel half).</summary>
    public bool RemovedOpposing { get; init; }

    /// <summary>AfterAttack: the attacked player (Raid takes from them).</summary>
    public string? TargetPlayerId { get; init; }

    /// <summary>TurnEnd: set by Oengus's Ploy: this player takes the next turn.</summary>
    public string? NextTurnPlayerId { get; set; }

    /// <summary>Cards already used in this window (one use each).</summary>
    public List<string> Used { get; init; } = new();
}

/// <summary>The Season card just played this turn (for "after you play a Season card" triggers).</summary>
public sealed record SeasonPlayRecord(string PlayerId, string CardId, bool Countered);
