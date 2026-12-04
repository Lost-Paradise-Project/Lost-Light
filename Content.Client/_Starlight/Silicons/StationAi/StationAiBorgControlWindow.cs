using System.Linq;
using System.Numerics;
using Content.Shared._Starlight.StationAi;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;

namespace Content.Client._Starlight.Silicons.StationAi;

public sealed class StationAiBorgControlWindow : DefaultWindow
{
    public event Action? RefreshPressed;
    public event Action<StationAiBorgEntry>? WarpPressed;
    public event Action<StationAiBorgEntry>? ShuntPressed;
    public event Action<StationAiBorgEntry>? UnshuntPressed;
    public event Action<StationAiBorgEntry, string>? RenameRequested;

    private readonly BoxContainer _listContainer;
    private readonly Label _statusLabel;

    private List<StationAiBorgEntry> _borgs = new();
    private bool _isLoading;

    public StationAiBorgControlWindow()
    {
        Title = Loc.GetString("station-ai-borg-window-title");
        MinSize = new Vector2(520f, 420f);

        var root = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            HorizontalExpand = true,
            VerticalExpand = true,
            SeparationOverride = 6,
        };

        var header = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            HorizontalExpand = true,
            SeparationOverride = 6,
        };

        _statusLabel = new Label
        {
            HorizontalExpand = true,
            VerticalAlignment = VAlignment.Center,
        };
        header.AddChild(_statusLabel);

        var refreshButton = new Button
        {
            Text = Loc.GetString("station-ai-borg-refresh"),
        };
        refreshButton.OnPressed += _ => RefreshPressed?.Invoke();
        header.AddChild(refreshButton);
        root.AddChild(header);

        _listContainer = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            HorizontalExpand = true,
            VerticalExpand = true,
            SeparationOverride = 4,
        };

        var scroll = new ScrollContainer
        {
            VerticalExpand = true,
            HorizontalExpand = true,
        };
        scroll.AddChild(_listContainer);
        root.AddChild(scroll);

        Contents.AddChild(root);
        Populate();
    }

    public void SetLoading()
    {
        _isLoading = true;
        _borgs.Clear();
        Populate();
    }

    public void SetBorgs(IEnumerable<StationAiBorgEntry> borgs)
    {
        _borgs = borgs.ToList();
        _isLoading = false;
        Populate();
    }

    private void Populate()
    {
        _listContainer.DisposeAllChildren();
        _statusLabel.Text = Loc.GetString("station-ai-borg-count", ("count", _borgs.Count));

        if (_isLoading)
        {
            _listContainer.AddChild(new Label
            {
                Text = Loc.GetString("station-ai-borg-loading"),
                HorizontalAlignment = HAlignment.Center,
                Margin = new Thickness(0, 8),
            });
            return;
        }

        if (_borgs.Count == 0)
        {
            _listContainer.AddChild(new Label
            {
                Text = Loc.GetString("station-ai-borg-empty"),
                HorizontalAlignment = HAlignment.Center,
                Margin = new Thickness(0, 8),
            });
            return;
        }

        foreach (var borg in _borgs)
        {
            _listContainer.AddChild(CreateBorgRow(borg));
        }
    }

    private Control CreateBorgRow(StationAiBorgEntry borg)
    {
        var panel = new PanelContainer
        {
            Margin = new Thickness(0, 2),
            HorizontalExpand = true,
        };

        var box = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            HorizontalExpand = true,
            SeparationOverride = 4,
        };
        panel.AddChild(box);

        var header = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            HorizontalExpand = true,
            SeparationOverride = 8,
        };

        header.AddChild(new Label
        {
            Text = borg.Name,
            HorizontalExpand = true,
            VerticalAlignment = VAlignment.Center,
        });

        if (borg.Controlled)
        {
            header.AddChild(new Label
            {
                Text = Loc.GetString("station-ai-borg-controlled"),
                Modulate = Color.LightGreen,
                VerticalAlignment = VAlignment.Center,
            });
        }

        if (borg.HasBattery && borg.MaxCharge > 0f)
        {
            var fraction = Math.Clamp(borg.Charge / borg.MaxCharge, 0f, 1f);
            header.AddChild(new ProgressBar
            {
                MinValue = 0f,
                MaxValue = 1f,
                Value = fraction,
                MinWidth = 120f,
                VerticalAlignment = VAlignment.Center,
            });
            header.AddChild(new Label
            {
                Text = Loc.GetString("station-ai-borg-charge", ("charge", (int)MathF.Round(fraction * 100f))),
                VerticalAlignment = VAlignment.Center,
            });
        }
        else
        {
            header.AddChild(new Label
            {
                Text = Loc.GetString("station-ai-borg-no-battery"),
                Modulate = Color.LightGray,
                VerticalAlignment = VAlignment.Center,
            });
        }

        box.AddChild(header);

        var buttons = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            HorizontalExpand = true,
            SeparationOverride = 4,
        };

        buttons.AddChild(CreateButton("station-ai-borg-warp", () => WarpPressed?.Invoke(borg)));

        if (borg.Controlled)
        {
            buttons.AddChild(CreateButton("station-ai-borg-unshunt", () => UnshuntPressed?.Invoke(borg)));
        }
        else
        {
            var canShunt = borg.ShuntStatus == StationAiBorgShuntStatus.Available;
            buttons.AddChild(CreateButton(
                "station-ai-borg-shunt",
                () => ShuntPressed?.Invoke(borg),
                canShunt,
                canShunt ? null : Loc.GetString(borg.ShuntStatus.GetLocId())));
        }

        box.AddChild(buttons);

        if (borg.Controlled)
            box.AddChild(CreateRenameRow(borg));

        return panel;
    }

    private BoxContainer CreateRenameRow(StationAiBorgEntry borg)
    {
        var row = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            HorizontalExpand = true,
            SeparationOverride = 4,
        };

        var nameEdit = new LineEdit
        {
            Text = borg.Name,
            HorizontalExpand = true,
            PlaceHolder = Loc.GetString("station-ai-borg-rename-placeholder"),
        };

        void Rename()
        {
            var name = nameEdit.Text.Trim();
            if (name.Length > 0)
                RenameRequested?.Invoke(borg, name);
        }

        nameEdit.OnTextEntered += _ => Rename();
        row.AddChild(nameEdit);

        var renameButton = new Button
        {
            Text = Loc.GetString("station-ai-borg-rename"),
        };
        renameButton.OnPressed += _ => Rename();
        row.AddChild(renameButton);

        return row;
    }

    private static Button CreateButton(string locId, Action onPressed, bool enabled = true, string? tooltip = null)
    {
        var button = new Button
        {
            Text = Loc.GetString(locId),
            Disabled = !enabled,
            ToolTip = tooltip,
        };
        button.OnPressed += _ => onPressed();
        return button;
    }
}
