namespace APGeControl.Core.Models;

/// <summary>
/// Fan/thermal mode as PredatorSense names it on PO5 desktops.
/// Integer values match the HKLM\SOFTWARE\OEM\PredatorSense\FanControl\CurrentFanMode
/// registry encoding so we can read that key as a fallback "last selected" hint.
/// </summary>
public enum ThermalMode
{
    Unknown = -1,
    Auto = 0,
    Max = 1,
    Custom = 2,
}
