using Godot;
using INISOnline.App;
using INISOnline.Screens;
using INISOnline.Theme;
using Inis.Core.Data;

namespace INISOnline;

/// <summary>
/// Application root. Applies the shared theme, installs the <see cref="ScreenManager"/>, and
/// shows the main menu. Games are driven offline/hotseat through the embedded
/// <c>Inis.Core</c> engine (online play arrives in Phase 6).
/// </summary>
public partial class Main : Control
{
    public override void _Ready()
    {
        // Confirm the shared engine + content catalogue are linked.
        var data = GameData.Default;
        GD.Print($"INIS engine linked. Cards: {data.Cards.Count}, Territories: {data.Territories.Count}");

        Net.Session.InitFromProject(); // per-build server endpoint
        Theme = UiTheme.Build();

        var screens = new ScreenManager();
        AddChild(screens);
        screens.Show(new MainMenu());

        // Phones draw edge to edge: keep the UI out of the status/navigation bars and cutouts.
        if (OS.HasFeature("mobile"))
        {
            _screens = screens;
            GetViewport().SizeChanged += ApplySafeArea;
            CallDeferred(nameof(ApplySafeArea));
        }
    }

    private ScreenManager? _screens;

    private void ApplySafeArea()
    {
        if (_screens is null) return;
        var window = DisplayServer.WindowGetSize();
        var safe = DisplayServer.GetDisplaySafeArea();
        if (window.X <= 0 || window.Y <= 0 || safe.Size.X <= 0 || safe.Size.Y <= 0) return;
        var view = GetViewportRect().Size;
        var sx = view.X / window.X;
        var sy = view.Y / window.Y;
        _screens.OffsetLeft = safe.Position.X * sx;
        _screens.OffsetTop = safe.Position.Y * sy;
        _screens.OffsetRight = -(window.X - safe.End.X) * sx;
        _screens.OffsetBottom = -(window.Y - safe.End.Y) * sy;
    }
}
