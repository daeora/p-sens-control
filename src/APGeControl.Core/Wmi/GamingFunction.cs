using Microsoft.Management.Infrastructure;
using Microsoft.Win32;
using APGeControl.Core.Models;

namespace APGeControl.Core.Wmi;

/// <summary>
/// Typed wrapper around the AcerGamingFunction WMI provider on PO5 desktops.
///
/// Class GUID: {7A4DDFE7-5B5D-40B4-8595-4408E0CC7F56}
/// Instance:   ACPI\PNP0C14\APGe_0  (lives in BIOS ACPI tables — no Acer
///             driver install required, the provider is firmware-resident).
///
/// Method names, signatures, and parameter names were confirmed by running
/// scripts/discover-predator-wmi.ps1 on a real PO5-650 (BIOS R01-B3). The
/// PredatorSense binary uses longer friendly names like
/// "SetAcerGamingSystemConfiguration"; the actual WMI methods are the
/// shorter forms below.
/// </summary>
public sealed class GamingFunction
{
    public const string ClassName = "AcerGamingFunction";

    // SetGamingSysConfig(input: UInt64) -> output: UInt32 (return code)
    private const string MethodSetConfig = "SetGamingSysConfig";

    // GetGamingSysConfig(input: UInt32) -> output: UInt64  — current config readback
    private const string MethodGetConfig = "GetGamingSysConfig";

    // GetGamingSysInfo(input: UInt32) -> output: UInt64  — sensor data (input
    // encoding unknown; do not auto-probe per safety contract)
    private const string MethodGetInfo = "GetGamingSysInfo";

    private const string ParamIn = "input";
    private const string ParamOut = "output";

    // PredatorSense UI registry cache (UI state, doesn't control fans).
    private const string RegPath = @"SOFTWARE\OEM\PredatorSense\FanControl";
    private const string RegValue = "CurrentFanMode";

    private readonly AcerWmiSession _session;
    private CimInstance? _instance;

    public GamingFunction(AcerWmiSession session)
    {
        _session = session;
    }

    public bool TryResolveInstance()
    {
        try
        {
            _instance = _session.Session
                .EnumerateInstances(AcerWmiSession.AcerNamespace, ClassName)
                .FirstOrDefault();
            return _instance is not null;
        }
        catch (CimException)
        {
            _instance = null;
            return false;
        }
    }

    /// <summary>
    /// Read the last mode the user (or PredatorSense) selected. Comes from
    /// the registry cache, not from the WMI provider — the GET input
    /// encoding for fan mode is not yet known and probing for it is part
    /// of the safety contract we won't violate. On a machine where
    /// PredatorSense was never installed this key likely doesn't exist;
    /// the value will read as Unknown until SetThermalMode runs once and
    /// writes it.
    /// </summary>
    public ThermalMode GetThermalMode()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(RegPath);
            if (key?.GetValue(RegValue) is int raw)
            {
                return raw switch
                {
                    0 => ThermalMode.Auto,
                    1 => ThermalMode.Max,
                    2 => ThermalMode.Custom,
                    _ => ThermalMode.Unknown,
                };
            }
        }
        catch
        {
            // fall through
        }
        return ThermalMode.Unknown;
    }

    /// <summary>
    /// Set the fan mode on both fan groups (PredatorSense always pairs them).
    /// For Custom, <paramref name="customSpeedPercent"/> (0–100) is applied
    /// to both groups.
    /// </summary>
    public bool SetThermalMode(ThermalMode mode, byte customSpeedPercent = 50)
    {
        if (mode is ThermalMode.Unknown) return false;
        var inst = RequireInstance();

        var ok1 = InvokeSetConfig(inst, FanModeEncoding.Encode(FanGroup.Group1, mode, customSpeedPercent));
        var ok2 = InvokeSetConfig(inst, FanModeEncoding.Encode(FanGroup.Group2, mode, customSpeedPercent));

        if (ok1 && ok2)
        {
            TryPersistRegistry(mode);
            return true;
        }
        return false;
    }

    private bool InvokeSetConfig(CimInstance inst, ulong packed)
    {
        try
        {
            using var result = _session.Session.InvokeMethod(
                AcerWmiSession.AcerNamespace,
                inst,
                MethodSetConfig,
                MethodInvoker.UInt64Arg(ParamIn, packed));

            // SetGamingSysConfig returns UInt32 in `output`. Convention is
            // 0 = success. Accept anything that didn't throw as best-effort
            // until we can verify what the provider actually emits.
            var rc = result.TryGetInt(ParamOut);
            return rc is null or 0;
        }
        catch (CimException)
        {
            return false;
        }
    }

    private static void TryPersistRegistry(ThermalMode mode)
    {
        try
        {
            // Try opening writable; fall back to creating the subkey if it
            // doesn't exist (PredatorSense was never installed on this box).
            using var key = Registry.LocalMachine.OpenSubKey(RegPath, writable: true)
                            ?? Registry.LocalMachine.CreateSubKey(RegPath, writable: true);
            key?.SetValue(RegValue, (int)mode, RegistryValueKind.DWord);
        }
        catch
        {
            // Registry write is best-effort.
        }
    }

    /// <summary>
    /// Read sensor values (temps + fan RPMs).
    ///
    /// Currently a no-op. The discovery dump confirmed
    /// <c>GetGamingSysInfo(UInt32 input) -> UInt64 output</c> exists, but
    /// the input-word encoding isn't known and we agreed not to probe
    /// blindly (a prior probe session crashed the machine).
    ///
    /// To wire this up safely we need either: (a) more RE of PredatorSense
    /// to extract the exact input values it passes for each sensor, or
    /// (b) a guarded UI affordance that lets the user manually try
    /// specific input values one at a time with logging.
    /// </summary>
    public SystemReading ReadSystem()
    {
        _ = RequireInstance(); // surface "provider missing" early
        return SystemReading.Empty with { Timestamp = DateTimeOffset.Now };
    }

    private CimInstance RequireInstance()
    {
        if (_instance is not null) return _instance;
        if (!TryResolveInstance())
        {
            throw new InvalidOperationException(
                $"WMI class {ClassName} not available in {AcerWmiSession.AcerNamespace}. " +
                "Run scripts/discover-predator-wmi.ps1 to confirm provider state.");
        }
        return _instance!;
    }
}
