using APGeControl.Core.Models;

namespace APGeControl.Core.Power;

public interface IPowerPlanService
{
    /// <summary>Read current boost mode + max frequency on the active scheme.</summary>
    Task<PowerPlanState> ReadAsync(CancellationToken ct = default);

    Task<bool> SetBoostModeAsync(BoostMode mode, CancellationToken ct = default);

    /// <summary>
    /// Set max processor frequency in MHz. Pass <see cref="PowerPlanState.NoCap"/>
    /// (0) to remove the cap. The frequency attribute is auto-unhidden first
    /// if needed.
    /// </summary>
    Task<bool> SetMaxFrequencyAsync(uint mhz, CancellationToken ct = default);

    /// <summary>Apply a combined boost+freq preset in one call.</summary>
    Task<bool> ApplyPresetAsync(PowerPreset preset, CancellationToken ct = default);
}

/// <summary>
/// Windows power-plan helper for CPU boost mode and max frequency. Sits
/// next to the Acer WMI service but is otherwise independent — these are
/// stock Windows knobs, not Predator-specific.
/// </summary>
public sealed class PowerPlanService : IPowerPlanService
{
    private static readonly Guid SubProcessor = new("54533251-82be-4824-96c1-47b60b740d00");
    private static readonly Guid PerfBoostMode = new("be337238-0d82-4146-a960-4f3749d470c7");
    private static readonly Guid MaxFrequency = new("75b0ae3f-bce0-45a7-8c89-c9611c25e100");

    public Task<PowerPlanState> ReadAsync(CancellationToken ct = default)
        => Task.Run(() =>
        {
            var boostRaw = PowerCfgRunner.ReadAcIndex(SubProcessor, PerfBoostMode);
            var freqRaw  = PowerCfgRunner.ReadAcIndex(SubProcessor, MaxFrequency);

            var boost = boostRaw is { } b && b <= 6 ? (BoostMode)b : BoostMode.Unknown;
            return new PowerPlanState(boost, freqRaw ?? PowerPlanState.NoCap);
        }, ct);

    public Task<bool> SetBoostModeAsync(BoostMode mode, CancellationToken ct = default)
        => Task.Run(() =>
        {
            if (mode is BoostMode.Unknown) return false;
            if (!PowerCfgRunner.WriteAcIndex(SubProcessor, PerfBoostMode, (uint)mode)) return false;
            return ReactivateActiveScheme();
        }, ct);

    public Task<bool> SetMaxFrequencyAsync(uint mhz, CancellationToken ct = default)
        => Task.Run(() =>
        {
            // The max-freq setting is hidden by default; unhide on first use.
            // Idempotent — safe to call every time.
            PowerCfgRunner.MakeSettingVisible(SubProcessor, MaxFrequency);

            if (!PowerCfgRunner.WriteAcIndex(SubProcessor, MaxFrequency, mhz)) return false;
            return ReactivateActiveScheme();
        }, ct);

    /// <summary>
    /// Apply both boost mode and max frequency atomically (one scheme
    /// reactivation at the end). Values per preset are documented in the
    /// PowerPreset enum.
    /// </summary>
    public Task<bool> ApplyPresetAsync(PowerPreset preset, CancellationToken ct = default)
        => Task.Run(() =>
        {
            // Values calibrated against the actual 13700F + PO5-650 stock
            // cooler. Boost-off floors the clock around 1700 MHz (Windows
            // seems to drop below the 2.1 GHz spec base when boost is
            // disabled) — slow but fully stable. With boost on, the safe
            // ceiling is BELOW the ~4.1 GHz V/F step where Raptor Lake
            // jumps VID to ~1.35 V — 4200 was tested and overheated, so
            // we stay at 3800.
            var (boost, freqMHz) = preset switch
            {
                PowerPreset.Cool       => (BoostMode.Disabled, PowerPlanState.NoCap),
                PowerPreset.SafeGaming => (BoostMode.EfficientEnabled, 3800u),
                PowerPreset.Default    => (BoostMode.Aggressive, PowerPlanState.NoCap),
                _ => throw new ArgumentOutOfRangeException(nameof(preset)),
            };

            PowerCfgRunner.MakeSettingVisible(SubProcessor, MaxFrequency);
            var b = PowerCfgRunner.WriteAcIndex(SubProcessor, PerfBoostMode, (uint)boost);
            var f = PowerCfgRunner.WriteAcIndex(SubProcessor, MaxFrequency, freqMHz);
            if (!b || !f) return false;

            return ReactivateActiveScheme();
        }, ct);

    private static bool ReactivateActiveScheme()
    {
        var g = PowerCfgRunner.GetActiveSchemeGuid();
        return g is not null && PowerCfgRunner.ActivateScheme(g.Value);
    }
}
