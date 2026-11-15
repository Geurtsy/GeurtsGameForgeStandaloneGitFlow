[CmdletBinding()]
param([switch]$Publish, [string]$Only, [string]$InstallerCompiler)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    & dotnet restore GitFlow.slnx --locked-mode
    if ($LASTEXITCODE -ne 0) { throw 'Locked dependency restore failed.' }
    & dotnet build GitFlow.slnx -c Release --no-restore -warnaserror
    if ($LASTEXITCODE -ne 0) { throw 'Zero-warning compilation failed.' }
    $testArguments = @()
    if ($Only) { $testArguments += "--only=$Only" }
    & dotnet run --project tests/GitFlow.Acceptance.csproj -c Release --no-build -- @testArguments
    if ($LASTEXITCODE -ne 0) { throw 'Focused acceptance scenarios failed.' }
    if ($Publish) {
        $version = ([xml](Get-Content -LiteralPath (Join-Path $PSScriptRoot "Directory.Build.props") -Raw)).Project.PropertyGroup.Version
        & dotnet publish src/Desktop/GitFlow.Desktop.csproj -c Release -r win-x64 --self-contained true -o "artifacts/$version/win-x64" -p:PublicDistribution=true -warnaserror
        if ($LASTEXITCODE -ne 0) { throw 'Standalone Windows publication failed.' }
        & dotnet publish tests/GitFlow.Acceptance.csproj -c Release -r win-x64 --self-contained true -o "artifacts/$version/verification-win-x64" -warnaserror
        if ($LASTEXITCODE -ne 0) { throw 'Standalone verification harness publication failed.' }
        & (Join-Path $PSScriptRoot 'Package-Release.ps1') -InstallerCompiler $InstallerCompiler
    }
}
finally { Pop-Location }
