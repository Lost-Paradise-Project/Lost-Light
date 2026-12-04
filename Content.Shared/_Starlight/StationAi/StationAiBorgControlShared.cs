using Content.Shared.Actions;
using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.StationAi;

/// <summary>
/// Raised when the station AI presses the borg control action.
/// </summary>
public sealed partial class StationAiOpenBorgControlActionEvent : InstantActionEvent;

/// <summary>
/// Sent by the client to request the current list of cyborgs.
/// </summary>
[Serializable, NetSerializable]
public sealed partial class StationAiBorgControlRequestEvent : EntityEventArgs;

/// <summary>
/// Sent by the server with the current list of cyborgs.
/// </summary>
[Serializable, NetSerializable]
public sealed partial class StationAiBorgControlListEvent : EntityEventArgs
{
    public List<StationAiBorgEntry> Borgs { get; }

    public StationAiBorgControlListEvent(List<StationAiBorgEntry> borgs)
    {
        Borgs = borgs;
    }
}

/// <summary>
/// A single cyborg shown in the station AI borg control window.
/// </summary>
[Serializable, NetSerializable]
public readonly record struct StationAiBorgEntry(
    NetEntity Entity,
    string Name,
    bool Controlled,
    bool HasBattery,
    float Charge,
    float MaxCharge,
    StationAiBorgShuntStatus ShuntStatus);

/// <summary>
/// Why a station AI can or cannot shunt into a cyborg.
/// </summary>
[Serializable, NetSerializable]
public enum StationAiBorgShuntStatus : byte
{
    Available,
    AlreadyControlled,
    BorgNotShuntable,
    BorgOccupied,
    NoBrain,
    BrainNotShuntable,
    BrainOccupied,
}

public static class StationAiBorgShuntStatusExtensions
{
    /// <summary>
    /// Locale key explaining a non-available shunt status.
    /// </summary>
    public static string GetLocId(this StationAiBorgShuntStatus status) => status switch
    {
        StationAiBorgShuntStatus.AlreadyControlled => "station-ai-borg-shunt-unavailable-controlled",
        StationAiBorgShuntStatus.BorgNotShuntable => "station-ai-borg-shunt-unavailable-borg",
        StationAiBorgShuntStatus.BorgOccupied => "station-ai-borg-shunt-unavailable-borg-occupied",
        StationAiBorgShuntStatus.NoBrain => "station-ai-borg-shunt-unavailable-no-brain",
        StationAiBorgShuntStatus.BrainNotShuntable => "station-ai-borg-shunt-unavailable-brain",
        StationAiBorgShuntStatus.BrainOccupied => "station-ai-borg-shunt-unavailable-brain-occupied",
        _ => "station-ai-borg-shunt",
    };
}

/// <summary>
/// Sent by the client when the station AI performs an action on a cyborg.
/// </summary>
[Serializable, NetSerializable]
public sealed partial class StationAiBorgControlActionEvent : EntityEventArgs
{
    public NetEntity Borg { get; }
    public StationAiBorgAction Action { get; }
    public string? Name { get; }

    public StationAiBorgControlActionEvent(NetEntity borg, StationAiBorgAction action, string? name = null)
    {
        Borg = borg;
        Action = action;
        Name = name;
    }
}

[Serializable, NetSerializable]
public enum StationAiBorgAction : byte
{
    Warp,
    Shunt,
    Unshunt,
    Rename,
}
