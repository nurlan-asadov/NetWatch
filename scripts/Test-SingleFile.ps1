[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$principal = [Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()
if ($principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw 'Run this feasibility characterization without elevation. Privileged bundle startup is not verified.'
}
$repo = Split-Path $PSScriptRoot -Parent
$publish = Join-Path $repo 'artifacts/publish/feasibility'
$executable = Join-Path $publish 'NetWatch.exe'
if (-not (Test-Path -LiteralPath $executable)) { throw 'Publish the Feasibility profile first.' }
$files = @(Get-ChildItem -LiteralPath $publish -File)
if ($files.Count -ne 1 -or $files[0].Name -ne 'NetWatch.exe') { throw 'Publish is not a sole NetWatch.exe artifact.' }
$extract = Join-Path $repo ('artifacts/extraction-characterization/' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $extract -Force | Out-Null
$start = New-Object Diagnostics.ProcessStartInfo
$start.FileName = $executable
$start.Arguments = '--probe-runtime'
$start.UseShellExecute = $false
$start.CreateNoWindow = $true
$start.RedirectStandardOutput = $true
$start.RedirectStandardError = $true
$start.WorkingDirectory = $repo
# Set the child environment before its apphost starts. This is intentionally
# user-writable to characterize the standard host, NOT a secure deployment path.
$start.EnvironmentVariables['DOTNET_BUNDLE_EXTRACT_BASE_DIR'] = $extract
$start.EnvironmentVariables['DOTNET_CLI_TELEMETRY_OPTOUT'] = '1'
$process = New-Object Diagnostics.Process
$process.StartInfo = $start
try {
    if (-not $process.Start()) { throw 'Cannot start owned probe process.' }
    $stdout = $process.StandardOutput.ReadToEndAsync()
    $stderr = $process.StandardError.ReadToEndAsync()
    if (-not $process.WaitForExit(30000)) { $process.Kill(); throw 'Owned probe timed out.' }
    $output = $stdout.GetAwaiter().GetResult()
    $errorText = $stderr.GetAwaiter().GetResult()
    if ($process.ExitCode -ne 0) { throw "Probe failed with exit $($process.ExitCode): $errorText" }
    $report = $output | ConvertFrom-Json
    if ($report.IsElevated -or -not $report.Is64Bit -or $report.WpfRenderedWidth -ne 1 -or $report.WpfPixelBgra -ne '000000FF' -or -not $report.SqliteVersion) { throw 'Actual runtime/WPF/SQLite report is invalid.' }
    $core = @($report.NativeModules | Where-Object {$_.Name -ieq 'coreclr.dll'})
    $sqlite = @($report.NativeModules | Where-Object {$_.Name -match 'sqlite'})
    $wpf = @($report.NativeModules | Where-Object {$_.Name -match 'wpfgfx'})
    # The bundled host does not necessarily enumerate coreclr as a separate DLL.
    # Verify the actual product-native WPF and SQLite modules rather than assume its layout.
    if ($sqlite.Count -lt 1 -or $wpf.Count -lt 1) { throw 'Required WPF/SQLite native module load evidence is missing.' }
    $prefix = [IO.Path]::GetFullPath($extract).TrimEnd('\') + '\'
    foreach ($module in @($core) + @($sqlite) + @($wpf)) {
        if (-not $module.Path.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)) { throw "Native module did not use the chosen extraction root: $($module.Name)" }
    }
    [pscustomobject]@{
        Characterization = 'Standard host native modules load from caller-supplied extraction root'
        PublishedFiles = $files.Count
        ExeSHA256 = (Get-FileHash -LiteralPath $executable -Algorithm SHA256).Hash.ToLower()
        ExeBytes = $files[0].Length
        IsElevated = $report.IsElevated
        Runtime = $report.Runtime
        SqliteVersion = $report.SqliteVersion
        WpfRenderedWidth = $report.WpfRenderedWidth
        WpfPixelBgra = $report.WpfPixelBgra
        CoreClrSeparatelyEnumerated = ($core.Count -gt 0)
        NativeModules = $report.NativeModules
        PrivilegedStartupSecurity = 'NOT VERIFIED; do not deploy/elevate this artifact'
    } | ConvertTo-Json -Depth 6
} finally {
    $process.Dispose()
}
