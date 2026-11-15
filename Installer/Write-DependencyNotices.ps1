# IMPORTANT: Follow the selected Geurts technical, automation and folder ownership instructions.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Payload)
$ErrorActionPreference = 'Stop'
$toolRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$payloadRoot = [IO.Path]::GetFullPath($Payload)
if (-not $payloadRoot.StartsWith(($toolRoot + '\artifacts\'), [StringComparison]::OrdinalIgnoreCase)) { throw 'Notices belong only in owning release artifacts.' }
$assets = Get-Content -LiteralPath (Join-Path $toolRoot 'src/Desktop/obj/project.assets.json') -Raw | ConvertFrom-Json
$packageRoot = @($assets.packageFolders.PSObject.Properties.Name)[0]
$noticesRoot = Join-Path $payloadRoot 'ThirdParty'
New-Item -ItemType Directory -Force -Path $noticesRoot | Out-Null
$lines = [Collections.Generic.List[string]]::new()
$lines.Add('# Third-party dependency notices')
$lines.Add('Generated from locked restored NuGet metadata and installed package notices. This includes a build-time/platform superset; the runtime inventory is also in GeurtsGameForge.GitFlow.deps.json. Git, Codex, Unity and the Inno compiler are separate tools and are not bundled. No paid accounts or credentials are included. No licensing certification is implied.')
$licenseFiles = [Collections.Generic.List[object]]::new()
foreach ($entry in @($assets.libraries.PSObject.Properties | Sort-Object Name)) {
    if ($entry.Value.type -ne 'package') { continue }
    $directory = Join-Path $packageRoot $entry.Value.path
    $nuspec = Get-ChildItem -LiteralPath $directory -Filter '*.nuspec' -File | Select-Object -First 1
    if (-not $nuspec) { throw "Missing authoritative package metadata: $($entry.Name)" }
    [xml]$metadata = Get-Content -LiteralPath $nuspec.FullName -Raw
    $details = $metadata.package.metadata
    $lines.Add('')
    $lines.Add('## ' + $entry.Name)
    $lines.Add('Authors: ' + $details.authors + '. ' + $details.copyright)
    $lines.Add('Declared license: ' + $details.license.InnerText + '. Upstream: ' + $details.licenseUrl + ' ' + $details.projectUrl)
    $target = Join-Path $noticesRoot ($entry.Name.Replace('/','-'))
    New-Item -ItemType Directory -Force -Path $target | Out-Null
    Copy-Item -LiteralPath $nuspec.FullName -Destination (Join-Path $target $nuspec.Name)
    foreach ($file in @(Get-ChildItem -LiteralPath $directory -File -Recurse | Where-Object { $_.Name -match '^(LICENSE|LICENCE|COPYING|THIRD.?PARTY.?NOTICES|NOTICE)([.\-_]|$)' })) {
        if ($file.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Linked license file refused.' }
        $relative = [IO.Path]::GetRelativePath($directory, $file.FullName)
        $destination = Join-Path $target $relative
        New-Item -ItemType Directory -Force -Path ([IO.Path]::GetDirectoryName($destination)) | Out-Null
        Copy-Item -LiteralPath $file.FullName -Destination $destination
        $licenseFiles.Add(@{ package = $entry.Name; path = [IO.Path]::GetRelativePath($payloadRoot, $destination); sha256 = (Get-FileHash -LiteralPath $destination -Algorithm SHA256).Hash })
    }
}
foreach ($name in @('LICENSE.txt','ThirdPartyNotices.txt')) {
    $file = Join-Path 'C:/Program Files/dotnet' $name
    if (-not (Test-Path -LiteralPath $file)) { throw 'Installed .NET distribution notices missing; do not package without them.' }
    Copy-Item -LiteralPath $file -Destination (Join-Path $noticesRoot ('dotnet-' + $name))
}
[IO.File]::WriteAllLines((Join-Path $payloadRoot 'THIRD-PARTY-NOTICES.md'), $lines, [Text.UTF8Encoding]::new($false))
$licenseFiles | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $noticesRoot 'notice-inventory.json') -Encoding utf8
