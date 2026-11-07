[CmdletBinding()]
param([Parameter(Mandatory)][string]$PublishDirectory, [Parameter(Mandatory)][string]$ReportPath)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
try { $admin = ([Security.Principal.WindowsPrincipal]::new($identity)).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator) }
finally { $identity.Dispose() }
if (-not $admin) { throw 'This isolated native-boundary test requires explicit elevation.' }
$target = Join-Path ([Environment]::GetFolderPath('ProgramFiles')) 'NetWatch'
$source = (Resolve-Path -LiteralPath $PublishDirectory).Path
if (Test-Path -LiteralPath $target) { throw 'Existing NetWatch installation found; nothing was changed.' }
if (-not (Test-Path -LiteralPath (Join-Path $source 'coreclr.dll'))) { throw 'A stock self-contained candidate is required.' }
$system = [Security.Principal.SecurityIdentifier]::new('S-1-5-18')
$administrators = [Security.Principal.SecurityIdentifier]::new('S-1-5-32-544')
$users = [Security.Principal.SecurityIdentifier]::new('S-1-5-32-545')
$directoryAcl = [Security.AccessControl.DirectorySecurity]::new()
$directoryAcl.SetAccessRuleProtection($true, $false)
$directoryAcl.SetOwner($administrators)
foreach ($sid in @($system, $administrators)) {
    $directoryAcl.AddAccessRule([Security.AccessControl.FileSystemAccessRule]::new($sid, 'FullControl', 'ContainerInherit,ObjectInherit', 'None', 'Allow'))
}
$directoryAcl.AddAccessRule([Security.AccessControl.FileSystemAccessRule]::new($users, 'ReadAndExecute', 'ContainerInherit,ObjectInherit', 'None', 'Allow'))
$created = $false
$results = [Collections.Generic.List[string]]::new()
function Invoke-NativeProbe([int]$ExpectedExit) {
    $start = [Diagnostics.ProcessStartInfo]::new((Join-Path $target 'NetWatch.exe'))
    $start.UseShellExecute = $false
    $start.CreateNoWindow = $true
    $start.RedirectStandardOutput = $true
    $start.RedirectStandardError = $true
    $start.ArgumentList.Add('--probe-runtime')
    $start.Environment['DOTNET_STARTUP_HOOKS'] = 'C:\must-not-load-netwatch-hook.dll'
    $start.Environment['CORECLR_ENABLE_PROFILING'] = '1'
    $start.Environment['CORECLR_PROFILER'] = '{11111111-1111-1111-1111-111111111111}'
    $start.Environment['CORECLR_PROFILER_PATH'] = 'C:\must-not-load-netwatch-profiler.dll'
    $process = [Diagnostics.Process]::Start($start)
    try {
        $output = $process.StandardOutput.ReadToEndAsync()
        $errors = $process.StandardError.ReadToEndAsync()
        if (-not $process.WaitForExit(30000)) { $process.Kill($true); throw 'Owned native probe timed out.' }
        $stdout = $output.GetAwaiter().GetResult()
        $stderr = $errors.GetAwaiter().GetResult()
        if ($process.ExitCode -ne $ExpectedExit) { throw ('Native boundary: expected exit ' + $ExpectedExit + ', actual ' + $process.ExitCode) }
        if ($ExpectedExit -eq 0) {
            $probe = $stdout | ConvertFrom-Json
            if (-not $probe.IsElevated -or $probe.WpfPixelBgra -ne '000000FF' -or $stderr) { throw 'Protected elevated WPF/SQLite probe failed.' }
        } elseif ($stdout) { throw 'Rejected payload unexpectedly entered the managed runtime.' }
    } finally { $process.Dispose() }
}
try {
    [IO.FileSystemAclExtensions]::Create([IO.DirectoryInfo]::new($target), $directoryAcl)
    $created = $true
    # Reject links rather than following a developer-owned extraction tree.
    $sourceItems = @(Get-ChildItem -LiteralPath $source -Recurse -Force)
    if ($sourceItems.Count -gt 4096 -or ($sourceItems | Where-Object { $_.Attributes -band [IO.FileAttributes]::ReparsePoint })) { throw 'Candidate tree is not a bounded plain payload.' }
    foreach ($item in Get-ChildItem -LiteralPath $source -Force) { Copy-Item -LiteralPath $item.FullName -Destination $target -Recurse }
    foreach ($item in Get-ChildItem -LiteralPath $target -Recurse -Force) {
        $acl = Get-Acl -LiteralPath $item.FullName
        $acl.SetOwner($administrators)
        Set-Acl -LiteralPath $item.FullName -AclObject $acl
    }
    Invoke-NativeProbe 0
    $results.Add('PASS ProtectedElevatedPayload_ExecutesWpfSqliteWithHooksDisabled')
    $dependency = Join-Path $target 'coreclr.dll'
    $original = Get-Acl -LiteralPath $dependency
    $weak = Get-Acl -LiteralPath $dependency
    $weak.AddAccessRule([Security.AccessControl.FileSystemAccessRule]::new($users, 'WriteData', 'Allow'))
    Set-Acl -LiteralPath $dependency -AclObject $weak
    try { Invoke-NativeProbe 78; $results.Add('PASS WritableRuntimeDependency_IsRejectedBeforeClr') }
    finally { Set-Acl -LiteralPath $dependency -AclObject $original }
    $link = Join-Path $target 'untrusted-link'
    New-Item -ItemType Junction -Path $link -Target $source | Out-Null
    try { Invoke-NativeProbe 78; $results.Add('PASS PayloadReparsePoint_IsRejectedBeforeClr') }
    finally { [IO.Directory]::Delete($link) } # Delete only the junction, never its target.
} catch {
    $results.Add('FAIL ' + $_.Exception.Message)
    throw
} finally {
    if ($created) {
        $resolved = [IO.Path]::GetFullPath($target)
        $expected = Join-Path ([Environment]::GetFolderPath('ProgramFiles')) 'NetWatch'
        if ($resolved -ne $expected -or ((Get-Item -LiteralPath $resolved).Attributes -band [IO.FileAttributes]::ReparsePoint)) { throw 'Cleanup target validation failed.' }
        Remove-Item -LiteralPath $resolved -Recurse -Force
        $results.Add('CLEANUP Only the test-created Program Files\NetWatch payload was removed; no service or firewall rule was created.')
    }
    $results | Set-Content -LiteralPath $ReportPath -Encoding utf8NoBOM
}
