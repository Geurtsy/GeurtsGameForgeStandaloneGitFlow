# IMPORTANT: Follow the selected Geurts technical, automation and folder ownership instructions.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Compiler, [string]$Payload = '')
$ErrorActionPreference = 'Stop'
$toolRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$version = ([xml](Get-Content -LiteralPath (Join-Path $toolRoot "Directory.Build.props") -Raw)).Project.PropertyGroup.Version
if (-not $Payload) { $Payload = Join-Path $toolRoot "artifacts/$version/win-x64" }
$payloadRoot = [IO.Path]::GetFullPath($Payload)
if (-not $payloadRoot.StartsWith(($toolRoot + '\artifacts\'), [StringComparison]::OrdinalIgnoreCase)) { throw 'Build only from the owning tool artifact folder.' }
$compilerPath = [IO.Path]::GetFullPath($Compiler)
if (-not (Test-Path -LiteralPath $compilerPath -PathType Leaf)) { throw 'Select the pinned official Inno Setup compiler.' }
$compilerVersion = & $compilerPath --version 2>&1
if (($compilerVersion -join ' ') -notmatch '7\.1\.1') { throw 'This installer source is qualified only against Inno Setup 7.1.1.' }
$version = ([xml](Get-Content -LiteralPath (Join-Path $toolRoot 'Directory.Build.props') -Raw)).Project.PropertyGroup.Version
$archive = Join-Path $toolRoot "artifacts/GeurtsGameForge-GitFlow-$version-Setup-win-x64.exe"
if (Test-Path -LiteralPath $archive) { throw 'Preserve the existing compiled installer or use a fresh version.' }
$generated = Join-Path $toolRoot "artifacts/$version/installer-input"
New-Item -ItemType Directory -Force -Path $generated | Out-Null
$payloadFiles = @(Get-ChildItem -LiteralPath $payloadRoot -File -Recurse | Sort-Object FullName)
$owned = [Collections.Generic.List[string]]::new()
$owned.Add('geurts_gitflow_installation_v1'); $owned.Add('95CD8609-79BD-4C4C-980C-D4AA06258D17'); $owned.Add($version)
$entries = [Collections.Generic.List[string]]::new()
foreach ($file in $payloadFiles) {
    if (($file.Attributes -band [IO.FileAttributes]::ReparsePoint) -or $file.FullName.Length -gt 259) { throw 'Unsafe/overlong release payload path.' }
    $relative = [IO.Path]::GetRelativePath($payloadRoot, $file.FullName)
    if ($relative -match '(^|[\\/])(Evidence|CodexProfile|Queue|\.git|bin|obj)([\\/]|$)|\.(sqlite3?|backup|log)$|auth\.json|credentials' -or $relative.Contains('..') -or $relative.Contains('"')) { throw "Nonrelease content in payload: $relative" }
    if ($relative -eq 'installation.manifest') { continue }
    $owned.Add('file|' + $relative)
    $subdirectory = [IO.Path]::GetDirectoryName($relative)
    $destination = '{app}' + $(if ($subdirectory) { '\' + $subdirectory } else { '' })
    $entries.Add('Source: "{#PayloadRoot}\' + $relative + '"; DestDir: "' + $destination + '"; Flags: ignoreversion')
}
$owned.Add('file|installation.manifest')
[IO.File]::WriteAllLines((Join-Path $payloadRoot 'installation.manifest'), $owned, [Text.UTF8Encoding]::new($false))
$entries.Add('Source: "{#PayloadRoot}\installation.manifest"; DestDir: "{app}"; Flags: ignoreversion')
[IO.File]::WriteAllLines((Join-Path $generated 'Payload.iss'), $entries, [Text.UTF8Encoding]::new($false))
& $compilerPath "--define=AppVersion=$version" "--define=PayloadRoot=$payloadRoot" "--define=GeneratedRoot=$generated" (Join-Path $PSScriptRoot 'GitFlow.iss')
if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $archive)) { throw 'Installer compilation failed; no installation was attempted.' }
Write-Output $archive
