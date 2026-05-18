using APGeControl.Core.Models;
using APGeControl.Core.Services;

// Quick in-process diagnostic — mirrors scripts/discover-predator-wmi.ps1 at
// a higher level. Use this to sanity-check that the C# library can see what
// PowerShell sees. For full discovery output, run the PS script.

Console.WriteLine("PredatorControl Discovery — in-process diagnostic");
Console.WriteLine("(For full WMI dump, run scripts/discover-predator-wmi.ps1 instead.)");
Console.WriteLine();

using var service = new PredatorService();
var report = await service.DiagnoseAsync();

Console.WriteLine($"Timestamp:    {report.Timestamp:O}");
Console.WriteLine($"Manufacturer: {report.Manufacturer ?? "(unknown)"}");
Console.WriteLine($"Model:        {report.Model ?? "(unknown)"}");
Console.WriteLine($"BIOS:         {report.BiosVersion ?? "(unknown)"}");
Console.WriteLine($"Availability: {report.Availability}");
Console.WriteLine();

if (report.Messages.Count > 0)
{
    Console.WriteLine("Messages:");
    foreach (var m in report.Messages) Console.WriteLine($"  - {m}");
    Console.WriteLine();
}

if (report.Classes.Count == 0)
{
    Console.WriteLine("No Acer/Gaming/Predator WMI classes were found.");
    Console.WriteLine("Likely cause: Acer WMI provider driver not installed on this machine.");
    return 1;
}

Console.WriteLine($"Discovered classes ({report.Classes.Count}):");
foreach (var c in report.Classes)
{
    Console.WriteLine($"  [{c.Namespace}] {c.ClassName}");
    foreach (var m in c.MethodNames) Console.WriteLine($"      .{m}()");
}
Console.WriteLine();

if (report.Availability != WmiAvailability.Available)
{
    Console.WriteLine("AcerGamingFunction not found — skipping live read.");
    return 0;
}

Console.WriteLine("Attempting live mode + sensor read...");
try
{
    var mode = await service.GetModeAsync();
    Console.WriteLine($"  Current mode: {mode}");

    var reading = await service.ReadAsync();
    Console.WriteLine($"  CPU temp:    {reading.CpuTempC?.ToString("0.0") ?? "—"} °C");
    Console.WriteLine($"  GPU temp:    {reading.GpuTempC?.ToString("0.0") ?? "—"} °C");
    Console.WriteLine($"  Sys temp:    {reading.SystemTempC?.ToString("0.0") ?? "—"} °C");
    foreach (var fan in reading.Fans)
    {
        Console.WriteLine($"  Fan {fan.Name}: {fan.Rpm?.ToString() ?? "—"} RPM");
    }
}
catch (Exception ex)
{
    Console.Error.WriteLine($"Live read failed: {ex.Message}");
    return 2;
}

return 0;
