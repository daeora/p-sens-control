namespace APGeControl.Core.Models;

/// <summary>
/// Named CPU OC profile slots the AcerGamingFunction firmware can switch
/// between. Per the PredatorSense INI configs and PredatorSense.exe RE:
/// 0=Normal, 1=Faster, 2=Turbo. PO5-650 firmware exposes the methods but
/// will likely reject Set calls (Acer disables OC at the SKU level on
/// non-K Predator desktops).
/// </summary>
public enum OcProfile : byte
{
    Normal = 0,
    Faster = 1,
    Turbo = 2,
    Unknown = 0xFF,
}

/// <summary>
/// What we learned from a manual "Detect" probe of the OC WMI surface.
/// Never populated automatically — always behind an explicit user action,
/// since each OC call sends a non-trivial input to firmware.
/// </summary>
public sealed record CpuOcInfo(
    bool MethodsPresent,        // class exposes Get/SetCpuOverclockingProfile
    bool CapabilityReadOk,      // GetCpuOverclockingCapability returned RC=0
    bool ProfileReadOk,         // GetCpuOverclockingProfile returned RC=0
    OcProfile CurrentProfile,   // from Profile out-param
    bool SettingsKept,          // from SettingsKept out-param
    int CapabilityDataLength,   // length of the OcData byte[] from capability
    int ProfileDataLength,      // length of the OcData byte[] from profile
    string Note)                // human-readable summary of state
{
    public static CpuOcInfo NotProbed { get; } =
        new(false, false, false, OcProfile.Unknown, false, 0, 0, "Not detected yet — click Detect");

    public static CpuOcInfo MethodsMissing { get; } =
        new(false, false, false, OcProfile.Unknown, false, 0, 0, "OC methods not exposed by this firmware");
}
