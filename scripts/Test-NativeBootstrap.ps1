[CmdletBinding()]
param([string]$PublishDirectory)
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
if (-not $PublishDirectory) { $PublishDirectory = Join-Path $repo 'artifacts/publish/installed-layout-feasibility' }
$nativeExe = Join-Path $PublishDirectory 'NetWatch.exe'
$start = [Diagnostics.ProcessStartInfo]::new($nativeExe)
$start.UseShellExecute = $false
$start.CreateNoWindow = $true
$start.RedirectStandardOutput = $true
$start.RedirectStandardError = $true
$start.ArgumentList.Add('--probe-runtime')
# Only synthetic nonexistent hook/profiler files; no captured traffic involved.
$start.Environment['DOTNET_STARTUP_HOOKS'] = Join-Path $repo 'artifacts/must-not-load-hook.dll'
$start.Environment['DOTNET_ROOT'] = Join-Path $repo 'artifacts/must-not-use-runtime'
$start.Environment['DOTNET_ADDITIONAL_DEPS'] = Join-Path $repo 'artifacts/must-not-use-deps.json'
$start.Environment['CORECLR_ENABLE_PROFILING'] = '1'
$start.Environment['CORECLR_PROFILER'] = '{11111111-1111-1111-1111-111111111111}'
$start.Environment['CORECLR_PROFILER_PATH'] = Join-Path $repo 'artifacts/must-not-load-profiler.dll'
$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
try { $elevated = ([Security.Principal.WindowsPrincipal]::new($identity)).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator) }
finally { $identity.Dispose() }
if ($elevated) { throw 'This runtime-start scenario must use a genuine standard token.' }
$process = [Diagnostics.Process]::Start($start)
try {
    $output = $process.StandardOutput.ReadToEndAsync()
    $errorOutput = $process.StandardError.ReadToEndAsync()
    if (-not $process.WaitForExit(30000)) { $process.Kill($true); throw 'Native bootstrap test timed out.' }
    $stdout = $output.GetAwaiter().GetResult()
    $stderr = $errorOutput.GetAwaiter().GetResult()
    if ($process.ExitCode -ne 0) { throw ('NativeBootstrap_ClearsHooksBeforeRuntime failed: exit ' + $process.ExitCode) }
    $report = $stdout | ConvertFrom-Json
    if ($report.Role -ne 'RuntimeProbe' -or $report.WpfPixelBgra -ne '000000FF' -or $report.IsElevated -or $stderr) { throw 'NativeBootstrap_ExecutesActualWpfSqlite failed.' }
    Write-Output 'PASS NativeBootstrap_ClearsHooksBeforeRuntime; NativeBootstrap_ExecutesActualWpfSqlite'
} finally { $process.Dispose() }
