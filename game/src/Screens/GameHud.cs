using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using INISOnline.App;
using INISOnline.Audio;
using INISOnline.Board;
using INISOnline.Game;
using INISOnline.Theme;
using Inis.Core.Model;
using Inis.Core.Moves;

namespace INISOnline.Screens;

/// <summary>
/// The in-game HUD. It renders whatever <see cref="IGameSource"/> drives the game — the embedded
/// engine (offline/hotseat) or a server connection (online) — showing phase/turn, player banners,
/// action log and the 2.5D board, and presenting the pending player's legal moves as buttons. The
/// source is pumped each frame to advance AI locally or apply incoming server updates.
/// </summary>
public partial class GameHud : Screen
{
    private readonly IGameSource _source;

    private Label _phaseLabel = null!;
    private VBoxContainer _banners = null!;
    private Label _logLabel = null!;
    private ScrollContainer _logScroll = null!;
    private VBoxContainer _actions = null!;
    private BoardView _board = null!;
    private string? _selectedTerritory;
    private bool _renderedOnce;

    public GameHud(IGameSource source) => _source = source;

    public override void _Ready()
    {
        AddChild(Ui.Background());

        var margin = new MarginContainer();
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        foreach (var side in new[] { "left", "right", "top", "bottom" })
            margin.AddThemeConstantOverride($"margin_{side}", 24);
        AddChild(margin);

        var root = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        root.AddThemeConstantOverride("separation", 12);
        margin.AddChild(root);

        var top = new PanelContainer();
        var topRow = new HBoxContainer();
        topRow.AddThemeConstantOverride("separation", 12);
        top.AddChild(topRow);
        _phaseLabel = Ui.Heading("Connecting…");
        _phaseLabel.HorizontalAlignment = HorizontalAlignment.Left;
        _phaseLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        topRow.AddChild(_phaseLabel);
        var gear = new Button { Text = "☰ Menu" };
        gear.Pressed += OpenGearMenu;
        topRow.AddChild(gear);
        root.AddChild(top);

        var middle = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        middle.AddThemeConstantOverride("separation", 12);
        root.AddChild(middle);

        middle.AddChild(BuildBannerPanel());
        middle.AddChild(BuildBoardPanel());
        middle.AddChild(BuildLogPanel());

        var actionPanel = new PanelContainer();
        _actions = new VBoxContainer();
        _actions.AddThemeConstantOverride("separation", 8);
        actionPanel.AddChild(_actions);
        root.AddChild(actionPanel);

        if (_source.Ready) Refresh();
    }

    public override void _Process(double delta)
    {
        var changed = _source.Poll(delta);
        if (_source.Ready && (changed || !_renderedOnce)) Refresh();
    }

    private PanelContainer BuildBannerPanel()
    {
        var panel = new PanelContainer { CustomMinimumSize = new Vector2(280, 0) };
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 10);
        panel.AddChild(col);
        col.AddChild(Ui.Body("Players", Palette.Gold));
        _banners = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        _banners.AddThemeConstantOverride("separation", 10);
        col.AddChild(_banners);
        return panel;
    }

    private PanelContainer BuildBoardPanel()
    {
        var panel = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _board = new BoardView();
        _board.TerritoryPicked += OnTerritoryPicked;
        panel.AddChild(_board);
        return panel;
    }

    private PanelContainer BuildLogPanel()
    {
        var panel = new PanelContainer { CustomMinimumSize = new Vector2(320, 0) };
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 8);
        panel.AddChild(col);
        col.AddChild(Ui.Body("Action Log", Palette.Gold));

        _logScroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        _logLabel = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        _logLabel.AddThemeColorOverride("font_color", Palette.Cream);
        _logScroll.AddChild(_logLabel);
        col.AddChild(_logScroll);
        return panel;
    }

    private void OpenGearMenu() => AddChild(new MenuOverlay("Menu",
        ("Settings", () => AddChild(new SettingsPanel())),
        ("Debug Code", () => AddChild(new DebugPanel(_source, Refresh))),
        ("Leave Game", () => Nav.Show(new MainMenu()))));

    private void OnTerritoryPicked(string instanceId)
    {
        if (!_source.CanLocalAct) return;
        _selectedTerritory = _selectedTerritory == instanceId ? null : instanceId;
        _board.SetSelected(_selectedTerritory);
        RefreshActions();
    }

    private bool _wasGameOver;
    private bool _wasMyTurn;

    private void Refresh()
    {
        _renderedOnce = true;
        _board.Sync(_source.State);
        RefreshPhase();
        RefreshBanners();
        RefreshLog();
        RefreshActions();
        PlayCues();
    }

    private void PlayCues()
    {
        var audio = AudioManager.Instance;
        if (_source.IsGameOver && !_wasGameOver) audio?.PlaySfx("victory");
        else if (_source.CanLocalAct && !_wasMyTurn) audio?.PlaySfx("chime");
        _wasGameOver = _source.IsGameOver;
        _wasMyTurn = _source.CanLocalAct;
    }

    private void RefreshPhase()
    {
        var s = _source.State;
        _phaseLabel.Text = _source.IsGameOver
            ? $"Game over — {_source.StatusLine}"
            : $"Round {s.RoundNumber} · {s.Phase} · {_source.StatusLine}";
    }

    private void RefreshBanners()
    {
        foreach (var child in _banners.GetChildren()) child.QueueFree();

        var s = _source.State;
        foreach (var player in s.Players)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 8);
            row.AddChild(new ColorRect
            {
                Color = Palette.Clan(player.Color),
                CustomMinimumSize = new Vector2(18, 18),
            });

            var isCurrent = _source.Pending?.PlayerId == player.PlayerId;
            var marks = string.Concat(
                player == s.Brenn ? " ♚" : "",
                player.HasPretenderToken ? " ✦" : "");
            var info = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            info.AddThemeConstantOverride("separation", 0);
            var name = Ui.Body($"{_source.SeatName(player.PlayerId)}{marks}", isCurrent ? Palette.GoldBright : Palette.Cream);
            name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            info.AddChild(name);
            var stats = new Label
            {
                Text = $"clans {player.ClanReserve} · deeds {player.Deeds} · hand {HandCount(player)}",
                ClipText = true,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
            };
            stats.AddThemeFontSizeOverride("font_size", 15);
            stats.AddThemeColorOverride("font_color", isCurrent ? Palette.GoldBright : Palette.Muted);
            info.AddChild(stats);
            row.AddChild(info);
            _banners.AddChild(row);
        }
    }

    /// <summary>Cards a player holds; during the draft that is what they have kept so far.</summary>
    private int HandCount(PlayerState player)
    {
        var s = _source.State;
        if (s.Draft is not { } d) return player.Hand.Count;
        var seat = s.Players.IndexOf(player);
        if (seat < 0) return 0;
        // Cards kept in earlier rounds are folded back into the working hand, so count the
        // larger of this round's picks and the previous round's quota.
        var previous = d.Round > 0 ? d.KeepCounts[Math.Min(d.Round - 1, d.KeepCounts.Length - 1)] : 0;
        return Math.Max(d.Held[seat].Count, previous) + d.Accumulated[seat].Count;
    }

    /// <summary>The log, with runs of the same line folded into "line ×n".</summary>
    private static IEnumerable<string> FoldRepeats(IEnumerable<string> lines)
    {
        string? last = null; var n = 0;
        foreach (var line in lines)
        {
            if (line == last) { n++; continue; }
            if (last is not null) yield return n > 1 ? $"{last} ×{n}" : last;
            last = line; n = 1;
        }
        if (last is not null) yield return n > 1 ? $"{last} ×{n}" : last;
    }

    private void RefreshLog()
    {
        _logLabel.Text = string.Join("\n", FoldRepeats(_source.Log).TakeLast(40));
        CallDeferred(nameof(ScrollLogToEnd));
    }

    private void ScrollLogToEnd() =>
        _logScroll.ScrollVertical = (int)_logScroll.GetVScrollBar().MaxValue;

    /// <summary>The acting player's own hand (outside the draft).
    /// Only ever called for the seat that is acting locally, so nothing hidden is shown.</summary>
    private string YourCards(string playerId)
    {
        var s = _source.State;
        var seat = s.Players.FindIndex(pl => pl.PlayerId == playerId);
        if (seat < 0) return "";
        if (s.Draft is not null) return ""; // the draft buttons already show what can be taken
        IEnumerable<string> ids = s.Players[seat].Hand;
        var names = ids.Where(id => id != "?")
            .Select(id => Inis.Core.Data.GameData.Default.TryGetCard(id, out var def) ? def.Name : id)
            .ToList();
        return string.Join(", ", names);
    }

    private void RefreshActions()
    {
        foreach (var child in _actions.GetChildren()) child.QueueFree();

        if (_source.IsGameOver)
        {
            var back = Ui.MenuButton("Back to Menu");
            back.Pressed += () => Nav.Show(new MainMenu());
            _actions.AddChild(back);
            return;
        }

        if (!_source.CanLocalAct)
        {
            _actions.AddChild(Ui.Body(_source.StatusLine, Palette.Muted));
            return;
        }

        var pendingName = _source.Pending is { } p ? _source.SeatName(p.PlayerId) : "";
        var possessive = pendingName == "You" ? "Your" : $"{pendingName}'s";
        if (_source.Pending is { } pend && YourCards(pend.PlayerId) is { Length: > 0 } cards)
            _actions.AddChild(Ui.Body($"{possessive} cards: {cards}", Palette.Cream));

        var moves = _source.LegalMoves();
        var hint = ActionHint(moves);
        _actions.AddChild(Ui.Body(hint is null ? $"{pendingName} — choose an action:" : $"{pendingName} — {hint}", Palette.Gold));

        if (_selectedTerritory is not null)
        {
            var targetRow = new HBoxContainer();
            targetRow.AddThemeConstantOverride("separation", 8);
            var target = Ui.Body($"Target: {_source.TerritoryName(_selectedTerritory)}", Palette.GoldBright);
            // A wrapping label in an HBox collapses to one glyph per line unless it expands.
            target.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            targetRow.AddChild(target);
            var clear = new Button { Text = "Clear" };
            clear.Pressed += () => { _selectedTerritory = null; _board.SetSelected(null); RefreshActions(); };
            targetRow.AddChild(clear);
            _actions.AddChild(targetRow);
        }

        var flow = new HFlowContainer();
        flow.AddThemeConstantOverride("h_separation", 8);
        flow.AddThemeConstantOverride("v_separation", 8);
        _actions.AddChild(flow);

        foreach (var move in moves)
        {
            var captured = move;
            var button = new Button { Text = _source.Describe(move), TooltipText = CardText(move.CardId) ?? "" };
            button.Pressed += () => Submit(captured);
            flow.AddChild(button);
        }

        // What each offered card does (no hover on phones, so it is written out).
        var texts = moves.Where(m => m.Type is MoveType.DraftPick or MoveType.PlayCard && m.CardId is not null)
            .Select(m => m.CardId!).Distinct()
            .Select(id => (Name: CardName(id), Text: CardText(id)))
            .Where(c => !string.IsNullOrEmpty(c.Text))
            .Select(c => $"[b]{c.Name}[/b] — {c.Text}")
            .ToList();
        if (texts.Count > 0)
        {
            // Capped height (scrolls) so the board keeps most of the screen.
            var rules = new RichTextLabel
            {
                BbcodeEnabled = true, ScrollActive = true,
                CustomMinimumSize = new Vector2(0, 96),
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                Text = string.Join("\n", texts),
            };
            rules.AddThemeFontSizeOverride("normal_font_size", 15);
            rules.AddThemeFontSizeOverride("bold_font_size", 15);
            rules.AddThemeColorOverride("default_color", Palette.Muted);
            _actions.AddChild(rules);
        }
    }

    private static string CardName(string id) =>
        Inis.Core.Data.GameData.Default.TryGetCard(id, out var def) ? def.Name : id;

    private static string? CardText(string? id) =>
        id is not null && Inis.Core.Data.GameData.Default.TryGetCard(id, out var def) ? def.Text : null;

    /// <summary>A one-line explanation of the decision in front of the player, or null.</summary>
    private string? ActionHint(IReadOnlyList<Move> moves)
    {
        var s = _source.State;
        if (s.Draft is { } d && moves.Any(m => m.Type == MoveType.DraftPick))
        {
            var seat = s.Players.FindIndex(pl => pl.PlayerId == _source.Pending!.PlayerId);
            var keep = d.KeepCounts[Mathf.Clamp(d.Round, 0, d.KeepCounts.Length - 1)];
            var left = seat >= 0 ? keep - d.Held[seat].Count : keep;
            var kept = seat >= 0 ? d.Held[seat].Count : 0;
            var picks = left == 1 ? "1 card" : $"{left} cards";
            return $"draft round {d.Round + 1} of {d.KeepCounts.Length}: pick {picks} to keep (you will hold {keep}). "
                 + (d.Round > 0 && kept == 0 ? "Cards you kept last round are back in this pile, so you can swap them. " : "")
                 + "The rest pass to the next player.";
        }
        if (_source.Pending is { Kind: PendingKind.Reaction } && s.Reaction is { } w)
        {
            var who = w.SubjectPlayerId is { } sp ? _source.SeatName(sp) : "";
            var what = CardName(w.SubjectCardId ?? "");
            return w.Trigger switch
            {
                ReactionTrigger.CounterPlay => $"{who} is playing {what}. Cancel it with a Triskel card?",
                ReactionTrigger.TurnEnd when w.SubjectPlayerId == _source.Pending.PlayerId => "your turn is ending: play a Triskel card now, or don't.",
                ReactionTrigger.TurnEnd => $"{who}'s turn is ending: play a Triskel card now, or don't.",
                ReactionTrigger.AfterAttack => "after your Attack: play a Triskel card now, or don't.",
                ReactionTrigger.ResolutionStart => "the clash in the Highlands is starting: take the first maneuver?",
                ReactionTrigger.DraftEnd => "swap one of your Action cards for the set-aside one?",
                _ => "play a Triskel card now, or don't.",
            };
        }
        if (_source.Pending is { Kind: PendingKind.AttackResponse })
            return "you are attacked: lose a clan, discard an Action card, or answer with a card.";
        if (_source.Pending is { Kind: PendingKind.ClashManeuver })
            return "your maneuver: Attack, Withdraw, offer to end the clash, or play a Triskel card.";
        if (_selectedTerritory is null && moves.Any(m => m.Type == MoveType.PlayCard))
            return "play a card or pass. Tap a territory on the board first to choose where it acts; otherwise the game picks the best spot.";
        return null;
    }

    private void Submit(Move move)
    {
        if (move.Type == MoveType.PlayCard && _selectedTerritory is not null)
            move = move with { TerritoryId = _selectedTerritory };

        _source.Submit(move);
        _selectedTerritory = null;
        _board.SetSelected(null);
        if (_source.Ready) Refresh();
    }
}
