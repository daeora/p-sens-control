using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace APGeControl.Core.Power;

/// <summary>
/// Thin wrapper around <c>powercfg.exe</c>. The app already runs elevated,
/// which is what powercfg needs for /setacvalueindex and /attributes. We
/// shell out rather than P/Invoke <c>powrprof.dll</c> because the command
/// surface is stable, well-documented, and easy to verify in a terminal
/// when something goes wrong.
/// </summary>
internal static class PowerCfgRunner
{
    public sealed record Result(int ExitCode, string Stdout, string Stderr)
    {
        public bool Ok => ExitCode == 0;
    }

    public static Result Run(params string[] args)
    {
        var psi = new ProcessStartInfo("powercfg.exe")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (var a in args) psi.ArgumentList.Add(a);

        using var p = Process.Start(psi)!;
        var stdout = p.StandardOutput.ReadToEnd();
        var stderr = p.StandardError.ReadToEnd();
        p.WaitForExit();
        return new Result(p.ExitCode, stdout, stderr);
    }

    /// <summary>Returns the active power scheme GUID (e.g. "381b4222-…").</summary>
    public static Guid? GetActiveSchemeGuid()
    {
        var r = Run("/getactivescheme");
        if (!r.Ok) return null;
        var m = Regex.Match(r.Stdout,
            @"GUID:\s*([0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})");
        return m.Success && Guid.TryParse(m.Groups[1].Value, out var g) ? g : null;
    }

    /// <summary>Apply the named scheme (re-activates current settings).</summary>
    public static bool ActivateScheme(Guid schemeGuid)
        => Run("/setactive", schemeGuid.ToString()).Ok;

    /// <summary>
    /// Read the AC-power index for the given subgroup/setting on the active
    /// scheme. Auto-unhides the setting first (otherwise hidden settings are
    /// suppressed from /query output). Returns null if the setting still
    /// isn't present.
    /// </summary>
    public static uint? ReadAcIndex(Guid subgroupGuid, Guid settingGuid)
    {
        // Hidden settings don't appear in /query output at all, so unhide
        // before reading. Idempotent.
        MakeSettingVisible(subgroupGuid, settingGuid);

        // Query the whole subgroup, then locate our setting's block.
        // (Querying a single setting GUID returns only the scheme header
        // on some Windows builds — querying the subgroup is more reliable.)
        var r = Run("/query", "SCHEME_CURRENT", subgroupGuid.ToString());
        if (!r.Ok) return null;

        var pattern = $@"Power Setting GUID:\s*{Regex.Escape(settingGuid.ToString())}.*?" +
                      @"Current AC Power Setting Index:\s*0x([0-9a-fA-F]+)";
        var m = Regex.Match(r.Stdout, pattern, RegexOptions.Singleline | RegexOptions.IgnoreCase);
        if (!m.Success) return null;
        return uint.TryParse(m.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var v)
            ? v
            : null;
    }

    /// <summary>Write AC index. Caller must subsequently re-activate the scheme.</summary>
    public static bool WriteAcIndex(Guid subgroupGuid, Guid settingGuid, uint value)
        => Run("/setacvalueindex", "SCHEME_CURRENT",
               subgroupGuid.ToString(), settingGuid.ToString(), value.ToString(CultureInfo.InvariantCulture)).Ok;

    /// <summary>
    /// Remove the "hidden" attribute so the setting is editable. Idempotent —
    /// powercfg toggles only on no-sign; we always pass <c>-ATTRIB_HIDE</c>
    /// which removes the hide flag.
    /// </summary>
    public static bool MakeSettingVisible(Guid subgroupGuid, Guid settingGuid)
        => Run("/attributes", subgroupGuid.ToString(), settingGuid.ToString(), "-ATTRIB_HIDE").Ok;
}
