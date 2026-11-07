[CmdletBinding()]
param([ValidateSet('Suite', 'PublishedLayout', 'NativeBootstrap')][string]$Mode = 'Suite')
$ErrorActionPreference = 'Stop'
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or -not $IsWindows) {
    throw 'This test entry is exclusively for a disposable hosted Windows runner.'
}
$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
try {
    if (([Security.Principal.WindowsPrincipal]::new($identity)).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
        throw 'Tests must use a genuine standard token.'
    }
} finally { $identity.Dispose() }
Set-Location -LiteralPath (Split-Path $PSScriptRoot -Parent)
# Credentialed process creation inherits runneradmin's TEMP/TMP. Keep temporary
# files inside the disposable checkout owned by this actual standard account.
$testTemp = Join-Path $PWD '.tools/standard-temp'
New-Item -ItemType Directory -Path $testTemp -Force | Out-Null
$env:TEMP = $testTemp
$env:TMP = $testTemp
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_CLI_HOME = Join-Path $PWD '.tools/standard-cli-home'
$env:NUGET_PACKAGES = Join-Path $PWD '.tools/nuget'
if ($Mode -eq 'PublishedLayout') {
    & './scripts/Test-InstalledLayout.ps1'
    exit 0
}
if ($Mode -eq 'NativeBootstrap') {
    & './scripts/Test-NativeBootstrap.ps1'
    exit 0
}
& './.dotnet/dotnet.exe' test --solution NetWatch.slnx --configuration Release --no-restore
exit $LASTEXITCODE
