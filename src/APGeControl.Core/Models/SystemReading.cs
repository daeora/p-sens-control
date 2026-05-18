namespace APGeControl.Core.Models;

public sealed record FanReading(string Name, int? Rpm);

public sealed record SystemReading(
    double? CpuTempC,
    double? GpuTempC,
    double? SystemTempC,
    IReadOnlyList<FanReading> Fans,
    DateTimeOffset Timestamp)
{
    public static SystemReading Empty { get; } =
        new(null, null, null, Array.Empty<FanReading>(), DateTimeOffset.MinValue);
}
