namespace APGeControl.Core.Models;

/// <summary>
/// PO5-650 has two independent fan groups in the WMI surface. PredatorSense
/// always sets both together with the same mode; we do the same.
/// </summary>
public enum FanGroup
{
    Group1 = 1,  // front
    Group2 = 2,  // rear
}
