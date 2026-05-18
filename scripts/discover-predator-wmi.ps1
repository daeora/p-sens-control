#requires -Version 5.1
<#
.SYNOPSIS
    Read-only discovery of Acer Predator WMI surface on this machine.

.DESCRIPTION
    Run this on the Predator Orion 5000 PO5-650 (or any Acer Predator) from an
    ELEVATED PowerShell session. It enumerates WMI namespaces/classes that look
    Acer-related, dumps their method signatures, and probes only the read-only
    Get* methods THAT TAKE NO INPUT PARAMETERS. NO Set* calls. NO writes. NO
    service changes.

    Output: predator-wmi-dump.txt (full dump) and predator-driver-state.txt
    (just driver/service summary) in the current directory.

    Send both files back to the developer to inform the C# WMI wrapper.

.NOTES
    SAFETY: a previous blind brute-force probe of Get* methods (with guessed
    input parameters) caused a machine hang/crash on a PO5-650. This script
    explicitly skips any Get* method that requires an IN parameter — it only
    dumps the signature so a human can decide what to pass. Do not modify this
    script to guess values.

    Known method names on the AcerGamingFunction provider (from RE of
    PredatorSense.exe):
      - GetAcerGamingSystemInformation(UInt32 input)  -- sensor reads
      - SetAcerGamingSystemConfiguration(UInt64 input) -- fan mode set
      - GetAcerGamingSystemConfiguration(UInt32 input) -- current settings
      - APGeActionSetFunction(UInt64 input)            -- overclocking set
      - APGeActionGetFunction(UInt32 input)            -- overclocking read
#>

[CmdletBinding()]
param(
    [string]$OutputDirectory = (Get-Location).Path
)

$ErrorActionPreference = 'Continue'

$dumpPath   = Join-Path $OutputDirectory 'predator-wmi-dump.txt'
$driverPath = Join-Path $OutputDirectory 'predator-driver-state.txt'

# Wipe previous outputs
Set-Content -Path $dumpPath   -Value "# Predator WMI Discovery Dump`r`n# Generated $(Get-Date -Format o)`r`n"
Set-Content -Path $driverPath -Value "# Predator Driver/Service State`r`n# Generated $(Get-Date -Format o)`r`n"

function Write-Section {
    param([string]$Title, [string]$Path = $dumpPath)
    $bar = '=' * 78
    Add-Content -Path $Path -Value "`r`n$bar`r`n$Title`r`n$bar"
}

function Write-Line {
    param([string]$Text = '', [string]$Path = $dumpPath)
    Add-Content -Path $Path -Value $Text
}

function Write-Object-Lines {
    param($Object, [string]$Path = $dumpPath)
    if ($null -eq $Object) {
        Add-Content -Path $Path -Value '  (null)'
        return
    }
    $text = ($Object | Out-String).TrimEnd()
    Add-Content -Path $Path -Value $text
}

# ---------------------------------------------------------------------------
# 0. Elevation check
# ---------------------------------------------------------------------------

$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole(
    [Security.Principal.WindowsBuiltInRole]::Administrator)

if (-not $isAdmin) {
    Write-Host "ERROR: This script must be run from an elevated (Administrator) PowerShell." -ForegroundColor Red
    Write-Host "       Right-click PowerShell -> 'Run as administrator', then re-run." -ForegroundColor Red
    Write-Line -Text 'ABORTED: not elevated.'
    exit 2
}

Write-Host "Running Predator WMI discovery..." -ForegroundColor Cyan
Write-Host "Output -> $dumpPath" -ForegroundColor Cyan

# ---------------------------------------------------------------------------
# 1. SMBIOS sanity
# ---------------------------------------------------------------------------

Write-Section 'SMBIOS / system identity'
try {
    Write-Line '## Win32_ComputerSystem'
    Write-Object-Lines (Get-CimInstance -ClassName Win32_ComputerSystem |
        Select-Object Manufacturer, Model, SystemFamily, SystemSKUNumber)

    Write-Line '## Win32_BIOS'
    Write-Object-Lines (Get-CimInstance -ClassName Win32_BIOS |
        Select-Object Manufacturer, Name, Version, SMBIOSBIOSVersion, ReleaseDate)

    Write-Line '## Win32_BaseBoard'
    Write-Object-Lines (Get-CimInstance -ClassName Win32_BaseBoard |
        Select-Object Manufacturer, Product, Version)
}
catch {
    Write-Line "SMBIOS query failed: $_"
}

# ---------------------------------------------------------------------------
# 2. Driver / service presence (-> separate file too)
# ---------------------------------------------------------------------------

Write-Section 'Drivers / services (Acer / Predator)'
Write-Section 'Drivers / services (Acer / Predator)' -Path $driverPath

$drivers = $null
try {
    $drivers = Get-CimInstance -ClassName Win32_SystemDriver -ErrorAction Stop |
        Where-Object { $_.Name -match 'Acer' -or $_.DisplayName -match 'Acer|Predator' -or $_.PathName -match 'Acer' } |
        Select-Object Name, DisplayName, State, StartMode, PathName

    Write-Line '## Win32_SystemDriver matches'
    Write-Object-Lines $drivers
    Write-Line '## Win32_SystemDriver matches' -Path $driverPath
    Write-Object-Lines $drivers -Path $driverPath
}
catch {
    Write-Line "Driver query failed: $_"
    Write-Line "Driver query failed: $_" -Path $driverPath
}

try {
    $services = Get-Service | Where-Object { $_.DisplayName -match 'Acer|Predator' -or $_.Name -match 'Acer|Predator' } |
        Select-Object Name, DisplayName, Status, StartType

    Write-Line '## Get-Service matches'
    Write-Object-Lines $services
    Write-Line '## Get-Service matches' -Path $driverPath
    Write-Object-Lines $services -Path $driverPath
}
catch {
    Write-Line "Service query failed: $_"
    Write-Line "Service query failed: $_" -Path $driverPath
}

# Explicit checks for well-known names
$wellKnown = @(
    @{ Kind = 'Driver';  Name = 'AcerHID' },
    @{ Kind = 'Driver';  Name = 'AcerWmiDeviceProvider' },
    @{ Kind = 'Driver';  Name = 'AcerKbdBl' },
    @{ Kind = 'Service'; Name = 'PredatorSenseService' },
    @{ Kind = 'Service'; Name = 'PredatorSense' },
    @{ Kind = 'Service'; Name = 'ACCSvc' }
)

Write-Line ''
Write-Line '## Well-known component presence'
Write-Line '' -Path $driverPath
Write-Line '## Well-known component presence' -Path $driverPath
foreach ($w in $wellKnown) {
    $found = $false
    try {
        if ($w.Kind -eq 'Driver') {
            $d = Get-CimInstance -ClassName Win32_SystemDriver -Filter "Name='$($w.Name)'" -ErrorAction SilentlyContinue
            if ($d) { $found = $true; $detail = "state=$($d.State) start=$($d.StartMode) path=$($d.PathName)" }
        } else {
            $s = Get-Service -Name $w.Name -ErrorAction SilentlyContinue
            if ($s) { $found = $true; $detail = "status=$($s.Status) startType=$($s.StartType)" }
        }
    } catch { $found = $false }

    $line = if ($found) { "  [+] $($w.Kind) '$($w.Name)' present  ($detail)" }
            else        { "  [-] $($w.Kind) '$($w.Name)' MISSING" }
    Write-Line $line
    Write-Line $line -Path $driverPath
}

# ---------------------------------------------------------------------------
# 3. WMI namespace enumeration
# ---------------------------------------------------------------------------

Write-Section 'WMI namespace tree under root'
try {
    $namespaces = Get-CimInstance -Namespace 'root' -ClassName '__Namespace' -ErrorAction Stop |
        Sort-Object Name | Select-Object -ExpandProperty Name
    Write-Object-Lines $namespaces
}
catch {
    Write-Line "Namespace enumeration failed: $_"
    $namespaces = @()
}

# Candidate namespaces to scan
$candidateNamespaces = @('root\WMI', 'root\CIMV2', 'root\ACER', 'root\Acer', 'root\OEM')
foreach ($n in $namespaces) {
    $full = "root\$n"
    if ($candidateNamespaces -notcontains $full) { $candidateNamespaces += $full }
}

# ---------------------------------------------------------------------------
# 4. Find Acer-related classes in each candidate namespace
# ---------------------------------------------------------------------------

$matchedClasses = @()  # collect (Namespace, ClassName) tuples

Write-Section 'Acer-related WMI classes'
foreach ($ns in $candidateNamespaces) {
    Write-Line ''
    Write-Line "### Scanning namespace: $ns"
    try {
        # -cmatch (case-sensitive): Acer classes are PascalCase
        # ("AcerGamingFunction"); avoids false positives on lowercased fragments.
        $classes = Get-CimClass -Namespace $ns -ErrorAction Stop |
            Where-Object { $_.CimClassName -cmatch 'Acer|Gaming|Predator|Hotkey|Nitro|GameZone' } |
            Select-Object -ExpandProperty CimClassName |
            Sort-Object

        if (-not $classes) {
            Write-Line "  (no matching classes)"
            continue
        }
        foreach ($c in $classes) {
            Write-Line "  - $c"
            $matchedClasses += [PSCustomObject]@{ Namespace = $ns; Class = $c }
        }
    }
    catch {
        Write-Line "  (namespace inaccessible: $($_.Exception.Message))"
    }
}

Write-Line ''
Write-Line "Total matched classes: $($matchedClasses.Count)"

# ---------------------------------------------------------------------------
# 5. Dump method signatures + properties + instances for each matched class
# ---------------------------------------------------------------------------

Write-Section 'Per-class detailed dump'

foreach ($entry in $matchedClasses) {
    $ns = $entry.Namespace
    $cn = $entry.Class
    Write-Line ''
    Write-Line "###### $ns :: $cn ######"

    # --- Class definition: properties + methods ---
    try {
        $cls = Get-CimClass -Namespace $ns -ClassName $cn -ErrorAction Stop

        Write-Line ''
        Write-Line "-- Class qualifiers --"
        if ($cls.CimClassQualifiers) {
            foreach ($q in $cls.CimClassQualifiers) {
                Write-Line ("  [{0}] {1} = {2}" -f $q.CimType, $q.Name, ($q.Value | Out-String).Trim())
            }
        }

        Write-Line ''
        Write-Line "-- Properties --"
        if ($cls.CimClassProperties) {
            foreach ($p in $cls.CimClassProperties) {
                $qs = ($p.Qualifiers | ForEach-Object { "$($_.Name)=$($_.Value)" }) -join ', '
                Write-Line ("  {0,-30} : {1}    [{2}]" -f $p.Name, $p.CimType, $qs)
            }
        }

        Write-Line ''
        Write-Line "-- Methods --"
        if ($cls.CimClassMethods) {
            foreach ($m in $cls.CimClassMethods) {
                $mqs = ($m.Qualifiers | ForEach-Object { "$($_.Name)=$($_.Value)" }) -join ', '
                Write-Line ("  {0}    [{1}]" -f $m.Name, $mqs)
                if ($m.Parameters) {
                    foreach ($p in $m.Parameters) {
                        $pqs = ($p.Qualifiers | ForEach-Object { "$($_.Name)=$($_.Value)" }) -join ', '
                        Write-Line ("    - {0,-20} : {1}    [{2}]" -f $p.Name, $p.CimType, $pqs)
                    }
                }
            }
        } else {
            Write-Line "  (no methods)"
        }
    }
    catch {
        Write-Line "  Get-CimClass failed: $_"
        continue
    }

    # --- Instances (read properties only, do not call methods here) ---
    Write-Line ''
    Write-Line "-- Instances --"
    try {
        $instances = Get-CimInstance -Namespace $ns -ClassName $cn -ErrorAction Stop
        if (-not $instances) {
            Write-Line "  (no instances)"
        }
        $i = 0
        foreach ($inst in $instances) {
            $i++
            Write-Line "  [instance #$i]"
            $props = $inst | Select-Object -Property *
            Write-Object-Lines $props
        }
    }
    catch {
        Write-Line "  Get-CimInstance failed: $_"
    }

    # --- Read-only Get* method probe ---
    Write-Line ''
    Write-Line "-- Get* method probe (read-only) --"
    try {
        $cls = Get-CimClass -Namespace $ns -ClassName $cn -ErrorAction Stop
        $getMethods = $cls.CimClassMethods | Where-Object { $_.Name -match '^Get' }
        if (-not $getMethods) {
            Write-Line "  (no Get* methods)"
            continue
        }

        # Pull first instance for method invocation
        $targetInstance = Get-CimInstance -Namespace $ns -ClassName $cn -ErrorAction SilentlyContinue | Select-Object -First 1

        foreach ($m in $getMethods) {
            $inputParams = $m.Parameters | Where-Object {
                ($_.Qualifiers | Where-Object Name -eq 'In') -and
                -not ($_.Qualifiers | Where-Object Name -eq 'Out')
            }

            if ($inputParams) {
                # Has IN parameters — we won't guess values. Document and skip the call.
                $sigList = ($inputParams | ForEach-Object { "$($_.Name)($($_.CimType))" }) -join ', '
                Write-Line "  [skip] $($m.Name) requires IN params: $sigList"
                continue
            }

            try {
                if ($targetInstance) {
                    $result = Invoke-CimMethod -InputObject $targetInstance -MethodName $m.Name -ErrorAction Stop
                } else {
                    $result = Invoke-CimMethod -Namespace $ns -ClassName $cn -MethodName $m.Name -ErrorAction Stop
                }

                Write-Line "  [ok]   $($m.Name)"
                if ($result) {
                    $resultProps = $result | Select-Object -Property * -ExcludeProperty PSComputerName, CimInstance, PSShowComputerName
                    $text = ($resultProps | Format-List | Out-String).TrimEnd()
                    foreach ($l in $text -split "`r?`n") {
                        Write-Line ("           " + $l)
                    }
                }
            }
            catch {
                Write-Line "  [err]  $($m.Name) -> $($_.Exception.Message)"
            }
        }
    }
    catch {
        Write-Line "  Get* probe setup failed: $_"
    }
}

# ---------------------------------------------------------------------------
# 6. Summary
# ---------------------------------------------------------------------------

Write-Section 'Summary'
$summary = "Matched classes: $($matchedClasses.Count)"
Write-Line $summary
Write-Host ""
Write-Host "Discovery complete." -ForegroundColor Green
Write-Host "  Full dump:      $dumpPath" -ForegroundColor Green
Write-Host "  Driver summary: $driverPath" -ForegroundColor Green
Write-Host ""
Write-Host "Send BOTH files back to the developer." -ForegroundColor Yellow

if ($matchedClasses.Count -eq 0) {
    Write-Host ""
    Write-Host "NOTE: zero Acer/Gaming WMI classes were found in any namespace." -ForegroundColor Yellow
    Write-Host "      The Acer WMI provider driver may not be installed." -ForegroundColor Yellow
    Write-Host "      Check the driver section of the dump for what's loaded." -ForegroundColor Yellow
}
