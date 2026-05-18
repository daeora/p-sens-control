using APGeControl.Core.Models;

namespace APGeControl.Core.Services;

public interface IPredatorService
{
    Task<bool> IsAvailableAsync(CancellationToken ct = default);
    Task<DiagnosticReport> DiagnoseAsync(CancellationToken ct = default);
    Task<ThermalMode> GetModeAsync(CancellationToken ct = default);

    /// <summary>
    /// Set fan mode on both fan groups. <paramref name="customSpeedPercent"/>
    /// is only honored when <paramref name="mode"/> is <see cref="ThermalMode.Custom"/>.
    /// </summary>
    Task<bool> SetModeAsync(ThermalMode mode, byte customSpeedPercent = 50, CancellationToken ct = default);

    Task<SystemReading> ReadAsync(CancellationToken ct = default);

    /// <summary>
    /// Manually probe the CPU overclocking surface. Never called automatically
    /// — only on explicit user action — because OC method inputs aren't well
    /// characterised yet.
    /// </summary>
    Task<CpuOcInfo> DetectOcAsync(CancellationToken ct = default);
}
