namespace APGeControl.Core.Models;

public enum WmiAvailability
{
    NotChecked,
    Available,
    PartialMethodSet,
    ProviderMissing,
    AccessDenied,
}

public sealed record DiscoveredClass(string Namespace, string ClassName, IReadOnlyList<string> MethodNames);

public sealed record DiagnosticReport(
    WmiAvailability Availability,
    string? Manufacturer,
    string? Model,
    string? BiosVersion,
    IReadOnlyList<DiscoveredClass> Classes,
    IReadOnlyList<string> Messages,
    DateTimeOffset Timestamp);
