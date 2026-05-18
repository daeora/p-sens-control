namespace APGeControl.Core.Models;

/// <summary>
/// Windows processor performance boost mode.
/// Maps to power setting GUID PERFBOOSTMODE
/// (be337238-0d82-4146-a960-4f3749d470c7).
/// </summary>
public enum BoostMode
{
    Unknown = -1,
    Disabled = 0,
    Enabled = 1,
    Aggressive = 2,
    EfficientEnabled = 3,
    EfficientAggressive = 4,
    AggressiveAtGuaranteed = 5,
    EfficientAggressiveAtGuaranteed = 6,
}

public sealed record PowerPlanState(
    BoostMode BoostMode,
    uint MaxFrequencyMHz)
{
    public const uint NoCap = 0;
    public static PowerPlanState Unknown { get; } = new(BoostMode.Unknown, NoCap);
}

/// <summary>
/// Combined boost + frequency presets aimed at the 13700F on PO5-650.
/// Each preset is one-click; the underlying boost mode and max frequency
/// are still individually editable after the fact.
/// </summary>
public enum PowerPreset
{
    /// <summary>Boost off, freq capped at 4000 MHz — coolest and most stable.</summary>
    Cool,

    /// <summary>Boost Efficient-Enabled, freq capped at 4200 MHz — gaming with headroom but bounded heat.</summary>
    SafeGaming,

    /// <summary>Boost Aggressive, no freq cap — stock Windows behavior.</summary>
    Default,
}
