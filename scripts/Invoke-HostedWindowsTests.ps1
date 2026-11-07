[CmdletBinding()]
param([ValidateSet('Suite', 'PublishedLayout', 'NativeBootstrap')][string]$Mode = 'Suite')
$ErrorActionPreference = 'Stop'

# Deliberately unavailable on the developer's machine. Account creation belongs
# only to a fresh disposable GitHub-hosted runner, never a self-hosted machine.
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or -not $IsWindows) {
    throw 'This helper is exclusively for disposable GitHub-hosted Windows runners.'
}
$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
try {
    if (-not ([Security.Principal.WindowsPrincipal]::new($identity)).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
        throw 'Runner account provisioning requires the hosted runner administrator.'
    }
} finally { $identity.Dispose() }
$repo = [IO.Path]::GetFullPath((Split-Path $PSScriptRoot -Parent))
if (-not (Test-Path -LiteralPath (Join-Path $repo 'NetWatch.slnx'))) { throw 'Expected checkout is missing.' }
$name = 'nwci' + [Guid]::NewGuid().ToString('N').Substring(0, 10)
$passwordText = 'Nw1!' + [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(24))
$password = ConvertTo-SecureString $passwordText -AsPlainText -Force
$passwordText = $null
$createdSid = $null
$child = $null
$outputDirectory = Join-Path $repo ('artifacts/hosted-test-console/' + $Mode)
New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null
try {
    $account = New-LocalUser -Name $name -Password $password -AccountNeverExpires -PasswordNeverExpires -UserMayNotChangePassword -Description 'Disposable NetWatch hosted synthetic tests'
    $createdSid = $account.SID.Value
    # SID-based group name is language-independent; no administrator membership.
    Add-LocalGroupMember -SID 'S-1-5-32-545' -Member $account
    & icacls.exe $repo /grant ('*' + $createdSid + ':(OI)(CI)M') /T /Q | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'Cannot grant the test account access to this disposable checkout.' }
    $credential = [Management.Automation.PSCredential]::new(($env:COMPUTERNAME + '\' + $name), $password)
    # CreateProcessWithLogonW limits the command line to1024characters.
    # Keep the command short; never put a credential on the command line.
    $testScript = Join-Path $PSScriptRoot 'Invoke-StandardTokenSuite.ps1'
    $arguments = '-NoLogo -NoProfile -NonInteractive -File "' + $testScript + '" -Mode ' + $Mode
    $pwsh = Join-Path $PSHOME 'pwsh.exe'
    if (($pwsh.Length + $arguments.Length + 4) -ge 1024) { throw 'Hosted checkout path exceeds the native logon command-line limit.' }
    $child = Start-Process -FilePath $pwsh -ArgumentList $arguments -Credential $credential -LoadUserProfile -WorkingDirectory $repo -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $outputDirectory 'stdout.txt') -RedirectStandardError (Join-Path $outputDirectory 'stderr.txt')
    if (-not $child.WaitForExit(1200000)) { throw 'Hosted standard-token tests exceeded20minutes.' }
    $child.Refresh()
    Get-Content -LiteralPath (Join-Path $outputDirectory 'stdout.txt')
    $errors = Get-Content -LiteralPath (Join-Path $outputDirectory 'stderr.txt') -Raw
    if ($errors) { Write-Output $errors }
    if ($child.ExitCode -ne 0) { throw ('Hosted standard-token test process failed: ' + $child.ExitCode) }
} finally {
    if ($child -and -not $child.HasExited) { $child.Kill($true); $child.WaitForExit() }
    if ($child) { $child.Dispose() }
    if ($createdSid) {
        $currentAccount = Get-LocalUser -SID $createdSid -ErrorAction SilentlyContinue
        if ($currentAccount -and $currentAccount.Name -eq $name) { Remove-LocalUser -SID $createdSid }
    }
    $credential = $null
    if ($password) { $password.Dispose() }
}
