using Microsoft.Management.Infrastructure;

namespace APGeControl.Core.Wmi;

/// <summary>
/// Owns a CimSession to the local machine. Cheap to keep open for the app
/// lifetime; do NOT create one per call.
/// </summary>
public sealed class AcerWmiSession : IDisposable
{
    public const string AcerNamespace = @"root\WMI";

    public CimSession Session { get; }

    public AcerWmiSession()
    {
        Session = CimSession.Create(computerName: null);
    }

    public void Dispose() => Session.Dispose();
}
