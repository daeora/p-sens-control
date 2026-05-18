using Microsoft.Management.Infrastructure;
using APGeControl.Core.Models;

namespace APGeControl.Core.Wmi;

/// <summary>
/// Probes the WMI surface to figure out which Acer provider classes are
/// available. Mirrors the PowerShell discovery script but runs in-process
/// so the app can surface the result in its status indicator.
/// </summary>
public sealed class WmiDiagnostic
{
    private static readonly string[] CandidateNamespaces =
    {
        @"root\WMI",
        @"root\CIMV2",
        @"root\ACER",
        @"root\Acer",
        @"root\OEM",
    };

    private static readonly string[] ClassNameKeywords =
    {
        "Acer", "Gaming", "Predator", "Hotkey", "Nitro", "GameZone",
    };

    private readonly AcerWmiSession _session;

    public WmiDiagnostic(AcerWmiSession session)
    {
        _session = session;
    }

    public DiagnosticReport Run()
    {
        var messages = new List<string>();
        var classes = new List<DiscoveredClass>();

        string? manufacturer = null, model = null, bios = null;
        try
        {
            var cs = _session.Session
                .EnumerateInstances(@"root\CIMV2", "Win32_ComputerSystem")
                .FirstOrDefault();
            manufacturer = cs?.CimInstanceProperties["Manufacturer"]?.Value as string;
            model = cs?.CimInstanceProperties["Model"]?.Value as string;

            var b = _session.Session
                .EnumerateInstances(@"root\CIMV2", "Win32_BIOS")
                .FirstOrDefault();
            bios = b?.CimInstanceProperties["SMBIOSBIOSVersion"]?.Value as string;
        }
        catch (CimException ex)
        {
            messages.Add($"SMBIOS query failed: {ex.Message}");
        }

        foreach (var ns in CandidateNamespaces)
        {
            List<CimClass> classList;
            try
            {
                // Materialise eagerly so CimException surfaces here, not mid-iteration.
                classList = _session.Session.EnumerateClasses(ns).ToList();
            }
            catch (CimException ex)
            {
                messages.Add($"Namespace {ns} inaccessible: {ex.Message}");
                continue;
            }

            foreach (var c in classList)
            {
                var name = c.CimSystemProperties.ClassName;
                // Case-sensitive substring match: Acer classes are PascalCase
                // ("AcerGamingFunction"), so case-sensitive avoids false positives
                // on lowercased fragments like "tracerecord" or "PacerFlow".
                if (!ClassNameKeywords.Any(k =>
                        name.IndexOf(k, StringComparison.Ordinal) >= 0))
                {
                    continue;
                }

                var methods = c.CimClassMethods
                    .Select(m => m.Name)
                    .OrderBy(s => s, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                classes.Add(new DiscoveredClass(ns, name, methods));
            }
        }

        var availability = (classes.Count, manufacturer) switch
        {
            (0, _) => WmiAvailability.ProviderMissing,
            _ when classes.Any(c => c.ClassName.Equals("AcerGamingFunction",
                StringComparison.OrdinalIgnoreCase)) => WmiAvailability.Available,
            _ => WmiAvailability.PartialMethodSet,
        };

        return new DiagnosticReport(
            availability,
            manufacturer,
            model,
            bios,
            classes,
            messages,
            DateTimeOffset.Now);
    }
}
