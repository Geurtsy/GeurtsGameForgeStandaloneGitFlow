[CmdletBinding()]
param([switch]$RequireUnityClosed, [string]$ReportName = 'native-startup.json')
$ErrorActionPreference = 'Stop'
$unityProcesses = @(Get-Process -Name Unity,'Unity Hub',UnityHub -ErrorAction SilentlyContinue)
if ($RequireUnityClosed -and $unityProcesses.Count -ne 0) {
    throw 'Unity or Unity Hub is running. Preserve existing sessions and run this qualification after closing them normally or on an isolated Windows host.'
}
$version = ([xml](Get-Content -LiteralPath (Join-Path $PSScriptRoot "Directory.Build.props") -Raw)).Project.PropertyGroup.Version
$executable = Join-Path $PSScriptRoot "artifacts/$version/win-x64/GeurtsGameForge.GitFlow.exe"
if (-not (Test-Path -LiteralPath $executable)) { throw 'Publish the self-contained Windows application first.' }
$dataDirectory = Join-Path ([IO.Path]::GetTempPath()) ('gitflow-native-' + [Guid]::NewGuid().ToString('N').Substring(0, 10))
if ([IO.Path]::GetFileName($ReportName) -ne $ReportName -or -not $ReportName.EndsWith('.json')) { throw 'ReportName must be a plain .json filename.' }
$reportPath = Join-Path $PSScriptRoot "artifacts/$ReportName"
if (Test-Path -LiteralPath $reportPath) { throw 'Preserve the existing native-startup.json before collecting new evidence.' }
$process = Start-Process -FilePath $executable -ArgumentList @('--data-directory', ('"' + $dataDirectory + '"'), '--startup-check', ('"' + $reportPath + '"')) -WindowStyle Hidden -PassThru
if (-not $process.WaitForExit(30000)) { $process.Kill($true); throw 'Native startup exceeded its 30-second deadline.' }
if ($process.ExitCode -ne 0) { throw "Native startup failed with exit $($process.ExitCode)." }
$report = Get-Content -LiteralPath $reportPath -Raw | ConvertFrom-Json
if (-not $report.nativeWindowCreated -or $report.unityAssemblyLoaded -or $report.startupError -or -not $report.git.StartsWith('git version ')) {
    throw 'Native startup evidence does not establish a successful independent launch.'
}
if (-not $report.existingPublisherControlsLoaded -or -not $report.nativeSchedulerRemoved -or $report.nativeDatabaseCreated) { throw 'Existing publisher controls, removed scheduler or native database preservation were not verified.' }
if (-not $report.applicationUpdateControlsLoaded) { throw 'App update controls did not load.' }
if (-not $report.milestoneFourControlsLoaded -or $report.codexStatus -notlike 'Not checked*') { throw 'Native adapter controls/startup no-contact behaviour were not verified.' }
if (-not $report.formerNativeArchiveAvailable) { throw 'Former native read-only archive controls did not load.' }
if ($RequireUnityClosed -and @(Get-Process -Name Unity,'Unity Hub',UnityHub -ErrorAction SilentlyContinue).Count -ne 0) { throw 'Unity/Unity Hub started during the qualification interval.' }
$report | Add-Member -NotePropertyName unityProcessesBefore -NotePropertyValue $unityProcesses.Count
$report | Add-Member -NotePropertyName unityClosedRequired -NotePropertyValue ([bool]$RequireUnityClosed)
$report | ConvertTo-Json | Set-Content -LiteralPath $reportPath -Encoding utf8
Get-Content -LiteralPath $reportPath -Raw
