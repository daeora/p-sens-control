using APGeControl.Core.Models;
using APGeControl.Core.Wmi;

namespace APGeControl.Core.Services;

/// <summary>
/// Facade the UI talks to. Owns a single CIM session for the app lifetime
/// and a single resolved CimInstance for AcerGamingFunction. All WMI calls
/// are pushed onto the threadpool so the UI thread never blocks on the
/// CIM RPC.
/// </summary>
public sealed class PredatorService : IPredatorService, IDisposable
{
    private readonly AcerWmiSession _session = new();
    private readonly GamingFunction _gaming;
    private readonly WmiDiagnostic _diagnostic;
    private readonly CpuOverclocking _oc;

    public PredatorService()
    {
        _gaming = new GamingFunction(_session);
        _diagnostic = new WmiDiagnostic(_session);
        _oc = new CpuOverclocking(_session);
    }

    public Task<bool> IsAvailableAsync(CancellationToken ct = default)
        => Task.Run(() => _gaming.TryResolveInstance(), ct);

    public Task<DiagnosticReport> DiagnoseAsync(CancellationToken ct = default)
        => Task.Run(() => _diagnostic.Run(), ct);

    public Task<ThermalMode> GetModeAsync(CancellationToken ct = default)
        => Task.Run(() => _gaming.GetThermalMode(), ct);

    public Task<bool> SetModeAsync(ThermalMode mode, byte customSpeedPercent = 50, CancellationToken ct = default)
        => Task.Run(() => _gaming.SetThermalMode(mode, customSpeedPercent), ct);

    public Task<SystemReading> ReadAsync(CancellationToken ct = default)
        => Task.Run(() => _gaming.ReadSystem(), ct);

    public Task<CpuOcInfo> DetectOcAsync(CancellationToken ct = default)
        => Task.Run(() => _oc.Detect(), ct);

    public void Dispose() => _session.Dispose();
}
