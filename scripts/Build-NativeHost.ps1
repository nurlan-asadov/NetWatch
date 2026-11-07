[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
if (-not $IsWindows) { throw 'The native host requires the Windows x64 compiler.' }
$repo = Split-Path $PSScriptRoot -Parent
$locator = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio/Installer/vswhere.exe'
if (-not (Test-Path -LiteralPath $locator)) { throw 'Existing Visual C++ toolchain not found. No system tooling was installed.' }
$visualStudio = & $locator -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if ($LASTEXITCODE -ne 0 -or -not $visualStudio) { throw 'Existing x64 Visual C++ toolchain is unavailable.' }
Import-Module (Join-Path $visualStudio 'Common7/Tools/Microsoft.VisualStudio.DevShell.dll')
Enter-VsDevShell -VsInstallPath $visualStudio -SkipAutomaticLocation -DevCmdArguments '-arch=x64 -host_arch=x64' | Out-Null
$headers = Join-Path $repo '.dotnet/packs/Microsoft.NETCore.App.Host.win-x64/10.0.14/runtimes/win-x64/native'
if (-not (Test-Path -LiteralPath (Join-Path $headers 'hostfxr.h'))) { throw 'Pinned SDK host header unavailable.' }
$output = Join-Path $repo 'artifacts/native-host'
New-Item -ItemType Directory -Path $output -Force | Out-Null
& cl.exe /nologo /std:c++20 /W4 /WX /EHsc /MT /guard:cf /DUNICODE /D_UNICODE "/I$headers" "/Fo$output/host.obj" "/Fe$output/NetWatch.exe" (Join-Path $repo 'native/NetWatch.Host/host.cpp') /link /SUBSYSTEM:WINDOWS /DYNAMICBASE /HIGHENTROPYVA /NXCOMPAT /GUARD:CF /CETCOMPAT advapi32.lib shell32.lib
if ($LASTEXITCODE -ne 0) { throw 'Native host compilation failed.' }
$dependencies = & dumpbin.exe /nologo /dependents (Join-Path $output 'NetWatch.exe')
if ($LASTEXITCODE -ne 0) { throw 'Native imports could not be verified.' }
$dllNames = $dependencies | ForEach-Object { if ($_ -match '^\s+([a-zA-Z0-9_.-]+\.dll)\s*$') { $Matches[1] } }
if (-not $dllNames) { throw 'No native import information was found.' }
foreach ($dll in $dllNames) {
    if ($dll -notin @('KERNEL32.dll', 'ADVAPI32.dll', 'SHELL32.dll')) { throw ('Unexpected pre-entry native dependency: ' + $dll) }
}
Write-Output 'Native host built with static CRT; pre-entry imports limited to Windows system libraries.'
