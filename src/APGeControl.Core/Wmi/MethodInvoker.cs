using Microsoft.Management.Infrastructure;

namespace APGeControl.Core.Wmi;

/// <summary>
/// Helpers around CimMethodParametersCollection / InvokeMethod. The CIM API
/// is verbose; these collapse the common shapes we need.
/// </summary>
internal static class MethodInvoker
{
    public static CimMethodParametersCollection NoArgs() => new();

    public static CimMethodParametersCollection UInt32Arg(string name, uint value)
    {
        return new CimMethodParametersCollection
        {
            CimMethodParameter.Create(name, value, CimType.UInt32, CimFlags.In),
        };
    }

    public static CimMethodParametersCollection UInt64Arg(string name, ulong value)
    {
        return new CimMethodParametersCollection
        {
            CimMethodParameter.Create(name, value, CimType.UInt64, CimFlags.In),
        };
    }

    public static CimMethodParametersCollection UInt8Arg(string name, byte value)
    {
        return new CimMethodParametersCollection
        {
            CimMethodParameter.Create(name, value, CimType.UInt8, CimFlags.In),
        };
    }

    public static long? TryGetInt(this CimMethodResult result, string paramName)
    {
        var p = result.OutParameters.SingleOrDefault(o => o.Name == paramName);
        if (p?.Value is null) return null;
        try { return Convert.ToInt64(p.Value); }
        catch { return null; }
    }

    public static byte[]? TryGetBytes(this CimMethodResult result, string paramName)
    {
        var p = result.OutParameters.SingleOrDefault(o => o.Name == paramName);
        return p?.Value as byte[];
    }
}
