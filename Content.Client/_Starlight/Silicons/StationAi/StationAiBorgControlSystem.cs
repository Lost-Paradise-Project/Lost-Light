using Content.Shared._Starlight.StationAi;
using Content.Shared.Silicons.StationAi;
using Robust.Client.Player;
using Robust.Shared.Player;

namespace Content.Client._Starlight.Silicons.StationAi;

/// <summary>
/// Opens and drives the station AI borg control window.
/// </summary>
public sealed class StationAiBorgControlSystem : EntitySystem
{
    [Dependency] private IPlayerManager _player = default!;

    private StationAiBorgControlWindow? _window;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<StationAiHeldComponent, StationAiOpenBorgControlActionEvent>(OnOpenAction);
        SubscribeNetworkEvent<StationAiBorgControlListEvent>(OnBorgList);
    }

    public override void Shutdown()
    {
        base.Shutdown();

        _window?.Close();
        _window = null;
    }

    private void OnOpenAction(Entity<StationAiHeldComponent> ent, ref StationAiOpenBorgControlActionEvent args)
    {
        if (_player.LocalEntity != ent.Owner)
            return;

        args.Handled = true;

        EnsureWindow();
        _window!.SetLoading();
        RaiseNetworkEvent(new StationAiBorgControlRequestEvent());
    }

    private void OnBorgList(StationAiBorgControlListEvent msg, EntitySessionEventArgs args)
    {
        _window?.SetBorgs(msg.Borgs);
    }

    private void EnsureWindow()
    {
        if (_window != null)
        {
            if (!_window.IsOpen)
                _window.OpenCentered();
            return;
        }

        _window = new StationAiBorgControlWindow();
        _window.RefreshPressed += RequestList;
        _window.WarpPressed += borg => SendAction(borg, StationAiBorgAction.Warp, close: true);
        _window.ShuntPressed += borg => SendAction(borg, StationAiBorgAction.Shunt, close: true);
        _window.UnshuntPressed += borg => SendAction(borg, StationAiBorgAction.Unshunt);
        _window.RenameRequested += (borg, name) => SendAction(borg, StationAiBorgAction.Rename, name);
        _window.OpenCentered();
    }

    private void RequestList()
    {
        _window?.SetLoading();
        RaiseNetworkEvent(new StationAiBorgControlRequestEvent());
    }

    private void SendAction(StationAiBorgEntry borg, StationAiBorgAction action, string? name = null, bool close = false)
    {
        RaiseNetworkEvent(new StationAiBorgControlActionEvent(borg.Entity, action, name));

        if (close)
            _window?.Close();
    }
}
