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
$publicPayload = [IO.Path]::GetFullPath((Join-Path $publishRoot 'win-x64'))
if (-not $publicPayload.StartsWith([IO.Path]::GetFullPath($artifacts) + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) { throw 'Public payload must stay inside owned artifacts.' }
# NuGet native assets can include symbols even when project DebugType is none. Remove only files in this new owned payload.
foreach ($symbol in @(Get-ChildItem -LiteralPath $publicPayload -Recurse -File -Filter '*.pdb')) {
    if (-not $symbol.FullName.StartsWith($publicPayload + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) { throw 'Unexpected symbol path.' }
    Remove-Item -LiteralPath $symbol.FullName
}
$privateFiles = @(Get-ChildItem -LiteralPath $publicPayload -File -Recurse | Where-Object { $_.Extension -in @('.pdb','.cs','.py','.ps1','.csproj','.slnx','.props','.targets','.sqlite','.sqlite3') -or $_.Name -in @('auth.json','settings.json') -or [IO.Path]::GetRelativePath($publicPayload, $_.FullName) -match '^(Docs|Smoke|Evidence|CodexProfile|Queue)[\\/]' })
if ($privateFiles.Count) { throw 'Public payload contains private source, tools, symbols or data; publish with -p:PublicDistribution=true.' }
if ((Get-FileHash -LiteralPath (Join-Path $publicPayload 'README.md')).Hash -ne (Get-FileHash -LiteralPath (Join-Path $PSScriptRoot 'Release/PublicREADME.md')).Hash) { throw 'Public package needs the dedicated public README.' }
if ($InstallerCompiler) { & (Join-Path $PSScriptRoot 'Installer/Build-Installer.ps1') -Compiler $InstallerCompiler -Payload (Join-Path $publishRoot "win-x64") }
$archive = Join-Path $artifacts "GeurtsGameForge-GitFlow-$version-win-x64.zip"
if (Test-Path -LiteralPath $archive) { throw "Preserve the existing artifact: $archive" }
Compress-Archive -Path (Join-Path $publicPayload '*') -DestinationPath $archive
Write-Output $archive

$checksums = Join-Path $artifacts "SHA256SUMS-$version.txt"
if (Test-Path -LiteralPath $checksums) { throw 'Preserve existing release checksums.' }
$checksumLines = @(Get-ChildItem -LiteralPath $artifacts -File | Where-Object { $_.Name -like "GeurtsGameForge-GitFlow-$version-*" } | Sort-Object Name | ForEach-Object { (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash + '  ' + $_.Name })
if ($checksumLines.Count -ne 2) { throw 'Public distribution allows exactly Setup and portable ZIP, with no source or verification bundles.' }
[IO.File]::WriteAllLines($checksums, $checksumLines, [Text.UTF8Encoding]::new($false))
Write-Output $checksums
