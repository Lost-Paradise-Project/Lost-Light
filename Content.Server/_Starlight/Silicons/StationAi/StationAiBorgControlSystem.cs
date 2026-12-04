using Content.Server.Administration.Logs;
using Content.Server.Silicons.StationAi;
using Content.Shared._Starlight.Silicons.Borgs;
using Content.Shared._Starlight.StationAi;
using Content.Shared.CCVar;
using Content.Shared.Database;
using Content.Shared.Mind;
using Content.Shared.NPC.Prototypes;
using Content.Shared.NPC.Systems;
using Content.Shared.Popups;
using Content.Shared.Power.EntitySystems;
using Content.Shared.PowerCell;
using Content.Shared.Silicons.Borgs;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.Silicons.StationAi;
using Robust.Server.GameObjects;
using Robust.Shared.Configuration;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server._Starlight.Silicons.StationAi;

/// <summary>
/// Handles the station AI borg control window: lists cyborgs and performs actions on them.
/// </summary>
public sealed partial class StationAiBorgControlSystem : EntitySystem
{
    [Dependency] private Content.Server.Silicons.StationAi.StationAiSystem _stationAi = default!;
    [Dependency] private PowerCellSystem _powerCell = default!;
    [Dependency] private SharedBatterySystem _battery = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private MetaDataSystem _metaData = default!;
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private NpcFactionSystem _npcFaction = default!;

    /// <summary>
    /// Cyborgs belonging to this faction are considered station-controlled and may be seen and controlled by the AI.
    /// </summary>
    private static readonly ProtoId<NpcFactionPrototype> StationBorgFaction = "NanoTrasenSilicon";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeNetworkEvent<StationAiBorgControlRequestEvent>(OnRequest);
        SubscribeNetworkEvent<StationAiBorgControlActionEvent>(OnAction);
        SubscribeLocalEvent<BorgChassisComponent, StationAIOpenChassisActionEvent>(OnOpenChassis);
    }

    private void OnRequest(StationAiBorgControlRequestEvent msg, EntitySessionEventArgs args)
    {
        if (!TryGetAi(args, out var ai))
            return;

        SendBorgList(ai, args.SenderSession.Channel);
    }

    private void OnAction(StationAiBorgControlActionEvent msg, EntitySessionEventArgs args)
    {
        if (!TryGetAi(args, out var ai))
            return;

        var borg = GetEntity(msg.Borg);
        if (TerminatingOrDeleted(borg) || !TryComp<BorgChassisComponent>(borg, out var chassis))
            return;

        if (!IsBorgAccessible(borg))
        {
            Log.Debug(
                $"Station AI {ToPrettyString(ai)} ignored BorgControl action {msg.Action} on inaccessible borg {ToPrettyString(borg)}.");
            return;
        }

        var controlled = TryComp<StationAIShuntComponent>(borg, out var shunt) && shunt.Return == ai;

        switch (msg.Action)
        {
            case StationAiBorgAction.Warp:
                _stationAi.TryWarpEyeToEntity((ai, null), borg);
                break;
            case StationAiBorgAction.Shunt:
                var shuntStatus = GetShuntStatus(borg, chassis, ai);
                if (shuntStatus != StationAiBorgShuntStatus.Available)
                {
                    Log.Debug(
                        $"Station AI {ToPrettyString(ai)} cannot shunt into {ToPrettyString(borg)}: {shuntStatus}.");
                    _popup.PopupEntity(
                        Loc.GetString(shuntStatus.GetLocId()),
                        borg,
                        args.SenderSession,
                        PopupType.MediumCaution);
                    break;
                }

                var shuntEvent = new AIShuntActionEvent
                {
                    Target = borg,
                    Performer = ai,
                    IgnoreCameraView = true,
                };
                RaiseLocalEvent(ai, shuntEvent);
                break;
            case StationAiBorgAction.Unshunt:
                if (!TryComp<StationAIShuntableComponent>(ai, out var shuntable)
                    || shuntable.Inhabited is not { } inhabited
                    || !TryComp<StationAIShuntComponent>(inhabited, out var bodyShunt)
                    || bodyShunt.Return != ai)
                    break;

                RaiseLocalEvent(inhabited, new AIUnShuntActionEvent { Performer = inhabited });
                break;
            case StationAiBorgAction.Rename:
                if (!controlled || msg.Name is not { } name)
                    break;

                RenameBorg(borg, chassis, name, ai);
                break;
        }

        // The AI can lose its held component after shunting, so only refresh while it is still in a core.
        if (HasComp<StationAiHeldComponent>(ai))
            SendBorgList(ai, args.SenderSession.Channel);
    }

    private void OnOpenChassis(Entity<BorgChassisComponent> ent, ref StationAIOpenChassisActionEvent args)
    {
        if (args.Handled || args.Performer != ent.Owner)
            return;

        if (!TryComp<StationAIShuntComponent>(ent, out var shunt) || shunt.Return == null)
            return;

        args.Handled = _ui.TryOpenUi(ent.Owner, BorgUiKey.Key, args.Performer);
    }

    /// <summary>
    /// Returns whether the station AI may see and control this cyborg.
    /// </summary>
    /// <remarks>
    /// Only cyborgs belonging to the station's silicon faction are controllable. Syndicate and xenoborg
    /// chassis are deliberately excluded, even when they share a grid with the AI core.
    /// </remarks>
    public bool IsBorgAccessible(EntityUid borg)
    {
        return _npcFaction.IsMember((borg, null), StationBorgFaction.Id);
    }

    /// <summary>
    /// Builds the list of cyborgs shown to the station AI.
    /// </summary>
    public List<StationAiBorgEntry> BuildBorgList(EntityUid ai)
    {
        var borgs = new List<StationAiBorgEntry>();

        var query = EntityQueryEnumerator<BorgChassisComponent>();
        while (query.MoveNext(out var uid, out var chassis))
        {
            if (TerminatingOrDeleted(uid) || !IsBorgAccessible(uid))
                continue;

            var controlled = TryComp<StationAIShuntComponent>(uid, out var shunt) && shunt.Return == ai;

            var hasBattery = _powerCell.TryGetBatteryFromSlot(uid, out var battery);
            var charge = 0f;
            var maxCharge = 0f;
            if (hasBattery && battery is { } batteryEnt)
            {
                charge = _battery.GetCharge(batteryEnt.Owner);
                maxCharge = batteryEnt.Comp.MaxCharge;
            }

            borgs.Add(new StationAiBorgEntry(
                GetNetEntity(uid),
                Name(uid),
                controlled,
                hasBattery,
                charge,
                maxCharge,
                GetShuntStatus(uid, chassis, ai)));
        }

        borgs.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));
        return borgs;
    }

    private void SendBorgList(EntityUid ai, INetChannel channel)
    {
        RaiseNetworkEvent(new StationAiBorgControlListEvent(BuildBorgList(ai)), channel);
    }

    private StationAiBorgShuntStatus GetShuntStatus(EntityUid borg, BorgChassisComponent chassis, EntityUid ai)
    {
        if (!TryComp<StationAIShuntComponent>(borg, out var shunt))
            return StationAiBorgShuntStatus.BorgNotShuntable;

        if (shunt.Return == ai)
            return StationAiBorgShuntStatus.AlreadyControlled;

        if (shunt.Return != null || _mind.TryGetMind(borg, out _, out _))
            return StationAiBorgShuntStatus.BorgOccupied;

        if (chassis.BrainEntity is not { } brain)
            return StationAiBorgShuntStatus.NoBrain;

        if (!TryComp<StationAIShuntComponent>(brain, out var brainShunt))
            return StationAiBorgShuntStatus.BrainNotShuntable;

        if (brainShunt.Return != null || _mind.TryGetMind(brain, out _, out _))
            return StationAiBorgShuntStatus.BrainOccupied;

        return StationAiBorgShuntStatus.Available;
    }

    private void RenameBorg(EntityUid borg, BorgChassisComponent chassis, string rawName, EntityUid actor)
    {
        var name = rawName.Trim();
        if (name.Length == 0 || name.Length > _cfg.GetCVar(CCVars.MaxNameLength))
            return;

        _adminLog.Add(LogType.Action, LogImpact.High,
            $"{ToPrettyString(actor):player} renamed borg {ToPrettyString(borg)} to: {name}");

        _metaData.SetEntityName(borg, name, MetaData(borg));

        if (chassis.BrainEntity is { } brain)
            _metaData.SetEntityName(brain, name);
    }

    private bool TryGetAi(EntitySessionEventArgs args, out EntityUid ai)
    {
        ai = default;

        if (args.SenderSession.AttachedEntity is not { Valid: true } attached)
            return false;

        if (!HasComp<StationAiHeldComponent>(attached) || !HasComp<StationAIShuntableComponent>(attached))
            return false;

        ai = attached;
        return true;
    }
}
