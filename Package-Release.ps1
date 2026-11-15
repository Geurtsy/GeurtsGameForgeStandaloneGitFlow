# IMPORTANT: Follow the selected Geurts technical, automation and folder ownership instructions.
[CmdletBinding()]
param([string]$InstallerCompiler)
$ErrorActionPreference = 'Stop'
$version = ([xml](Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Directory.Build.props') -Raw)).Project.PropertyGroup.Version
$artifacts = Join-Path $PSScriptRoot 'artifacts'
$publishRoot = Join-Path $artifacts $version
foreach ($folder in @('win-x64', 'verification-win-x64')) {
    $payload = Join-Path $publishRoot $folder
    if (-not (Test-Path -LiteralPath $payload -PathType Container)) { throw "Publish the payload first: $folder" }
    & (Join-Path $PSScriptRoot 'Installer/Write-DependencyNotices.ps1') -Payload $payload
}
if ($InstallerCompiler) { & (Join-Path $PSScriptRoot 'Installer/Build-Installer.ps1') -Compiler $InstallerCompiler -Payload (Join-Path $publishRoot "win-x64") }
foreach ($item in @(@('win-x64','win-x64'), @('verification-win-x64','verification-win-x64'), @('UnityAdapter~','UnityAdapter-source'))) {
    $source = if ($item[0] -eq 'UnityAdapter~') { Join-Path $PSScriptRoot $item[0] } else { Join-Path $publishRoot $item[0] }
    $archive = Join-Path $artifacts "GeurtsGameForge-GitFlow-$version-$($item[1]).zip"
    if (Test-Path -LiteralPath $archive) { throw "Preserve the existing artifact: $archive" }
    Compress-Archive -Path (Join-Path $source '*') -DestinationPath $archive
    Write-Output $archive
}

$checksums = Join-Path $artifacts "SHA256SUMS-$version.txt"
if (Test-Path -LiteralPath $checksums) { throw 'Preserve existing release checksums.' }
$checksumLines = @(Get-ChildItem -LiteralPath $artifacts -File | Where-Object { $_.Name -like "GeurtsGameForge-GitFlow-$version-*" } | Sort-Object Name | ForEach-Object { (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash + '  ' + $_.Name })
[IO.File]::WriteAllLines($checksums, $checksumLines, [Text.UTF8Encoding]::new($false))
Write-Output $checksums
