using Microsoft.Management.Infrastructure;
using APGeControl.Core.Models;

namespace APGeControl.Core.Wmi;

/// <summary>
/// Wrapper for the CPU overclocking subset of AcerGamingFunction:
/// <list type="bullet">
///   <item><c>GetCpuOverclockingCapability(Type: UInt8) → (OcData[512], ReturnCode)</c></item>
///   <item><c>GetCpuOverclockingProfile(TargetProfile: UInt8) → (OcData[512], Profile, ReturnCode, SettingsKept)</c></item>
///   <item><c>SetCpuOverclockingProfile(Profile, OcData[512], KeepSettings) → ReturnCode</c></item>
/// </list>
///
/// **Phase 1 (current):** read-only. Get* methods are invoked only when
/// the user explicitly clicks "Detect" in the UI; never on app start.
/// **Phase 2 (planned):** named-profile switching (passes empty OcData,
/// firmware loads its own validated tuning per slot) — gated behind a
/// confirmation dialog.
/// **Phase 3 (likely never via this UI):** writing custom OcData bytes —
/// would require RE'ing the byte layout from PredatorSense's OC dialog,
/// and rejected for the same safety reasons we rejected EC port writes.
/// </summary>
public sealed class CpuOverclocking
{
    private const string MethodGetCapability = "GetCpuOverclockingCapability";
    private const string MethodGetProfile = "GetCpuOverclockingProfile";
    private const string MethodSetProfile = "SetCpuOverclockingProfile";

    private readonly AcerWmiSession _session;
    private CimInstance? _instance;

    public CpuOverclocking(AcerWmiSession session)
    {
        _session = session;
    }

    /// <summary>
    /// Probe the OC WMI surface read-only. Calls
    /// <c>GetCpuOverclockingCapability(Type=0)</c> and
    /// <c>GetCpuOverclockingProfile(TargetProfile=0)</c>, returning what
    /// the firmware reports. Never writes anything.
    /// </summary>
    public CpuOcInfo Detect()
    {
        if (!TryResolveInstance())
        {
            return CpuOcInfo.MethodsMissing;
        }

        var capabilityRc = -1L;
        byte[]? capabilityData = null;
        try
        {
            using var r = _session.Session.InvokeMethod(
                AcerWmiSession.AcerNamespace,
                _instance!,
                MethodGetCapability,
                MethodInvoker.UInt8Arg("Type", 0));
            capabilityRc = r.TryGetInt("ReturnCode") ?? -1;
            capabilityData = r.TryGetBytes("OcData");
        }
        catch (CimException)
        {
            // Method exists in class but firmware rejected the call entirely.
        }

        var profileRc = -1L;
        var currentProfile = OcProfile.Unknown;
        var settingsKept = false;
        byte[]? profileData = null;
        try
        {
            using var r = _session.Session.InvokeMethod(
                AcerWmiSession.AcerNamespace,
                _instance!,
                MethodGetProfile,
                MethodInvoker.UInt8Arg("TargetProfile", 0));
            profileRc = r.TryGetInt("ReturnCode") ?? -1;
            var pByte = r.TryGetInt("Profile");
            if (pByte is >= 0 and <= 0xFF)
            {
                currentProfile = pByte switch
                {
                    0 => OcProfile.Normal,
                    1 => OcProfile.Faster,
                    2 => OcProfile.Turbo,
                    _ => OcProfile.Unknown,
                };
            }
            settingsKept = (r.TryGetInt("SettingsKept") ?? 0) != 0;
            profileData = r.TryGetBytes("OcData");
        }
        catch (CimException)
        {
        }

        var capOk = capabilityRc == 0;
        var profOk = profileRc == 0;

        var note = (capOk, profOk) switch
        {
            (true, true) => $"OC available. Current profile: {currentProfile}. " +
                            (settingsKept ? "Custom settings kept on top." : "Stock profile values."),
            (true, false) => "Capability read OK, profile read failed — firmware may not have a profile set.",
            (false, true) => "Capability read failed, profile read OK — unusual.",
            (false, false) => $"OC methods present but both reads failed " +
                              $"(cap rc={capabilityRc}, profile rc={profileRc}). " +
                              "Acer likely disabled OC for this SKU at the firmware level.",
        };

        return new CpuOcInfo(
            MethodsPresent: true,
            CapabilityReadOk: capOk,
            ProfileReadOk: profOk,
            CurrentProfile: currentProfile,
            SettingsKept: settingsKept,
            CapabilityDataLength: capabilityData?.Length ?? 0,
            ProfileDataLength: profileData?.Length ?? 0,
            Note: note);
    }

    /// <summary>
    /// Phase 2 — switch to a named profile (Normal / Faster / Turbo).
    /// Sends empty OcData so the firmware applies its own validated
    /// tuning for the slot. Not yet wired into the UI.
    /// </summary>
    public bool SetProfile(OcProfile profile, bool keepSettings = true)
    {
        if (profile is OcProfile.Unknown) return false;
        if (!TryResolveInstance()) return false;

        try
        {
            var args = new CimMethodParametersCollection
            {
                CimMethodParameter.Create("Profile", (byte)profile, CimType.UInt8, CimFlags.In),
                CimMethodParameter.Create("OcData", Array.Empty<byte>(), CimType.UInt8Array, CimFlags.In),
                CimMethodParameter.Create("KeepSettings", (byte)(keepSettings ? 1 : 0), CimType.UInt8, CimFlags.In),
            };

            using var result = _session.Session.InvokeMethod(
                AcerWmiSession.AcerNamespace,
                _instance!,
                MethodSetProfile,
                args);

            var rc = result.TryGetInt("ReturnCode");
            return rc is null or 0;
        }
        catch (CimException)
        {
            return false;
        }
    }

    private bool TryResolveInstance()
    {
        if (_instance is not null) return true;
        try
        {
            _instance = _session.Session
                .EnumerateInstances(AcerWmiSession.AcerNamespace, GamingFunction.ClassName)
                .FirstOrDefault();
            return _instance is not null;
        }
        catch (CimException)
        {
            return false;
        }
    }
}
