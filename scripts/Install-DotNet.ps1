[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
$version = (Get-Content -Raw -LiteralPath (Join-Path $repo 'global.json') | ConvertFrom-Json).sdk.version
$destination = Join-Path $repo '.dotnet'
$binary = Join-Path $destination 'dotnet.exe'
if (Test-Path -LiteralPath $binary) {
    $actual = & $binary --version
    if ($LASTEXITCODE -eq 0 -and $actual -eq $version) { Write-Output "SDK $actual already installed locally."; exit 0 }
    throw 'Local SDK directory already exists with another or incomplete version. No files were overwritten.'
}
if (Test-Path -LiteralPath $destination) { throw 'Local SDK directory exists but is incomplete. Inspect it before retrying.' }
$metadata = Invoke-RestMethod 'https://builds.dotnet.microsoft.com/dotnet/release-metadata/10.0/releases.json'
$sdk = $metadata.releases | ForEach-Object { $_.sdk; $_.sdks } | Where-Object { $_.version -eq $version } | Select-Object -First 1
$archive = $sdk.files | Where-Object { $_.rid -eq 'win-x64' -and $_.name -eq 'dotnet-sdk-win-x64.zip' } | Select-Object -First 1
if (-not $archive -or $archive.url -notlike 'https://builds.dotnet.microsoft.com/dotnet/Sdk/*' -or $archive.hash -notmatch '^[a-fA-F0-9]{128}$') { throw 'Official SDK metadata did not provide the pinned Windows x64 archive and SHA512.' }
$temp = Join-Path ([IO.Path]::GetTempPath()) ('netwatch-sdk-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temp | Out-Null
$zip = Join-Path $temp 'sdk.zip'
try {
    Write-Output "Downloading official .NET SDK $version (win-x64)."
    Invoke-WebRequest -Uri $archive.url -OutFile $zip
    if ((Get-FileHash -LiteralPath $zip -Algorithm SHA512).Hash -ine $archive.hash) { throw 'SDK archive SHA512 mismatch; extraction refused.' }
    Write-Output 'SDK archive SHA512 verified. Extracting into .dotnet.'
    Expand-Archive -LiteralPath $zip -DestinationPath $destination
    & $binary --version
    if ($LASTEXITCODE -ne 0) { throw 'Local SDK verification failed.' }
} finally {
    if (Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip -Force }
    Remove-Item -LiteralPath $temp -Force
}
