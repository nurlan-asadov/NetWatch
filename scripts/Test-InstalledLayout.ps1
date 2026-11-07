[CmdletBinding()]
param([string]$PublishDirectory)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$principal = [Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()
if ($principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw 'Run this characterization without elevation. Installed startup security is not verified.'
}
$repo = Split-Path $PSScriptRoot -Parent
if (-not $PublishDirectory) { $PublishDirectory = Join-Path $repo 'artifacts/publish/installed-layout-feasibility' }
$publish = [IO.Path]::GetFullPath($PublishDirectory)
# Reject the old single-file artifact before starting a process. Existence alone
# is not a security/trust check: this test deliberately uses developer-owned files.
foreach ($name in @('NetWatch.exe', 'NetWatch.dll', 'NetWatch.deps.json', 'NetWatch.runtimeconfig.json', 'hostfxr.dll', 'hostpolicy.dll', 'coreclr.dll', 'clrjit.dll')) {
    if (-not (Test-Path -LiteralPath (Join-Path $publish $name) -PathType Leaf)) {
        throw "Required installed-layout file is missing: $name. Publish InstalledLayoutFeasibility first."
    }
}
$executable = Join-Path $publish 'NetWatch.exe'
$scratch = Join-Path $repo ('artifacts/installed-layout-characterization/' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $scratch | Out-Null
$extract = Join-Path $scratch 'unexpected-bundle-extraction'
$start = New-Object Diagnostics.ProcessStartInfo
$start.FileName = $executable
$start.Arguments = '--probe-runtime'
$start.UseShellExecute = $false
$start.CreateNoWindow = $true
$start.RedirectStandardOutput = $true
$start.RedirectStandardError = $true
$start.WorkingDirectory = $scratch
# Synthetic inherited overrides characterize app-local resolution, not all
# hostile runtime variables. Startup hooks/profilers still need native-first policy.
$start.EnvironmentVariables['DOTNET_BUNDLE_EXTRACT_BASE_DIR'] = $extract
$start.EnvironmentVariables['DOTNET_ROOT'] = Join-Path $scratch 'nonexistent-runtime'
$start.EnvironmentVariables['DOTNET_ROOT_X64'] = Join-Path $scratch 'nonexistent-runtime-x64'
$start.EnvironmentVariables['DOTNET_CLI_TELEMETRY_OPTOUT'] = '1'
$process = New-Object Diagnostics.Process
$process.StartInfo = $start
try {
    if (-not $process.Start()) { throw 'Cannot start owned installed-layout probe.' }
    $stdout = $process.StandardOutput.ReadToEndAsync()
    $stderr = $process.StandardError.ReadToEndAsync()
    if (-not $process.WaitForExit(30000)) { $process.Kill(); throw 'Owned installed-layout probe timed out.' }
    $output = $stdout.GetAwaiter().GetResult()
    $errorText = $stderr.GetAwaiter().GetResult()
    if ($process.ExitCode -ne 0) { throw "Probe failed with exit $($process.ExitCode): $errorText" }
    $report = $output | ConvertFrom-Json
    if ($report.Role -ne 'RuntimeProbe' -or $report.Runtime -ne '10.0.14' -or $report.IsElevated -or -not $report.Is64Bit -or $report.WpfRenderedWidth -ne 1 -or $report.WpfPixelBgra -ne '000000FF' -or $report.SqliteVersion -notmatch '^\d+\.\d+\.\d+$') {
        throw 'Actual installed-layout runtime/WPF/SQLite report is invalid.'
    }
    if (Test-Path -LiteralPath $extract) { throw 'Folder deployment unexpectedly used the bundle extraction root.' }
    foreach ($pattern in @('^coreclr\.dll$', '^e_sqlite3\.dll$', '^wpfgfx_cor3\.dll$')) {
        if (@($report.NativeModules | Where-Object { $_.Name -match $pattern }).Count -lt 1) {
            throw "Required installed native module evidence is missing: $pattern"
        }
    }
    $prefix = $publish.TrimEnd('\') + '\'
    foreach ($module in $report.NativeModules) {
        if (-not ([IO.Path]::GetFullPath($module.Path)).StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)) {
            throw "Native module did not load from the published layout: $($module.Name)"
        }
    }
    [pscustomobject]@{
        Characterization = 'Stock self-contained folder layout; observed native modules are app-local'
        Runtime = $report.Runtime
        IsElevated = $report.IsElevated
        WpfPixelBgra = $report.WpfPixelBgra
        SqliteVersion = $report.SqliteVersion
        BundleExtractionUsed = $false
        PublishedFiles = @(Get-ChildItem -LiteralPath $publish -Recurse -File).Count
        ExeSHA256 = (Get-FileHash -LiteralPath $executable -Algorithm SHA256).Hash.ToLowerInvariant()
        NativeModules = $report.NativeModules
        PrivilegedStartupSecurity = 'NOT VERIFIED; developer-owned layout is not a trusted installation'
    } | ConvertTo-Json -Depth 6
} finally {
    $process.Dispose()
}
