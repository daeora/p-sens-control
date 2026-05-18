using APGeControl.Core.Models;

namespace APGeControl.Core.Wmi;

/// <summary>
/// 64-bit packed payload for the WMI method
/// <c>SetAcerGamingSystemConfiguration(UInt64)</c> on PO5 desktops.
///
/// Bit layout (read high → low, hex digits):  HH HH HH HH MM SS SS 04
/// <list type="bullet">
///   <item>HH HH HH HH (bits 40+) — fan group: 0x100 = Group 1 (front), 0x200 = Group 2 (rear)</item>
///   <item>MM (bits 31-24) — mode/speed byte: 0xFF=Auto, 0xFD=Max, else custom speed (0–100)</item>
///   <item>0x04 (bits 0-7) — fan subsystem ID</item>
/// </list>
///
/// Source: reverse-engineering of FanControl_PO5s.Set_WMI_FanMode in
/// PredatorSense.exe. See memory/project_predatorsense_re.md.
/// </summary>
public static class FanModeEncoding
{
    private const ulong GroupBitShift = 40;
    private const ulong ModeByteShift = 24;
    private const byte AutoFlag = 0xFF;
    private const byte MaxFlag = 0xFD;
    private const ulong SubsystemFan = 0x04;

    public static ulong Encode(FanGroup group, ThermalMode mode, byte customSpeed = 50)
    {
        var modeByte = mode switch
        {
            ThermalMode.Auto => AutoFlag,
            ThermalMode.Max => MaxFlag,
            ThermalMode.Custom => Math.Clamp(customSpeed, (byte)0, (byte)100),
            _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown mode"),
        };

        return ((ulong)group << (int)GroupBitShift)
             | ((ulong)modeByte << (int)ModeByteShift)
             | SubsystemFan;
    }
}
