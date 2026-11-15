# IMPORTANT: Follow the selected Commandments technical, automation and folder-structure techniques.
<#
.SYNOPSIS
Prepares, explicitly runs, or verifies a synthetic Milestone 4 provider smoke.
.DESCRIPTION
Use Prepare with a new short TEMP child. Run requires separate current account/model/data/usage consent and native qualification.
This script supplies no isolation bypass, authentication action, automatic paid request or production mutation.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('Prepare','Run','Verify')][string]$Mode,
    [Parameter(Mandatory)][string]$FixtureRoot,
    [string]$Profile,
    [string]$CodexExecutable,
    [string]$UsageConsent,
    [string]$VerificationRunner
)
$ErrorActionPreference = 'Stop'
# Prepare/Verify never start Codex. Run uses only this disposable fixture's one-task production executor and never signs in.
$resolvedRoot = [IO.Path]::GetFullPath($FixtureRoot)
$temporaryRoot = [IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd('\') + '\'
if (-not $resolvedRoot.StartsWith($temporaryRoot, [StringComparison]::OrdinalIgnoreCase) -or $resolvedRoot.Length -gt 150) { throw 'Use a short, new disposable child of TEMP.' }
for ($ancestor = [IO.DirectoryInfo]::new($resolvedRoot); $null -ne $ancestor; $ancestor = $ancestor.Parent) {
    if ($ancestor.Exists -and ($ancestor.Attributes -band [IO.FileAttributes]::ReparsePoint)) { throw 'Fixture paths cannot traverse links/junctions.' }
    if (Test-Path -LiteralPath (Join-Path $ancestor.FullName '.git')) { throw 'Fixture must be outside existing repositories.' }
}
$source = Join-Path $resolvedRoot 'source'
$worktree = Join-Path $resolvedRoot 'task'
$data = Join-Path $resolvedRoot 'desktop-data'
$baselinePath = Join-Path $resolvedRoot 'baseline.json'
function Invoke-FixtureGit([string]$Directory, [string[]]$Arguments) {
    $output = & git -C $Directory -c core.fsmonitor=false -c core.hooksPath=NUL @Arguments
    if ($LASTEXITCODE -ne 0) { throw "Fixture Git command failed: $($Arguments[0])" }
    return ($output -join "`n")
}
if ($Mode -eq 'Prepare') {
    if (Test-Path -LiteralPath $resolvedRoot) { throw 'Preserve existing fixtures; choose a new directory.' }
    New-Item -ItemType Directory -Path (Join-Path $source 'work') | Out-Null
    [IO.File]::WriteAllText((Join-Path $source 'work/result.txt'), "synthetic-start`n")
    Invoke-FixtureGit $source @('init','--initial-branch=fixture-base') | Out-Null
    Invoke-FixtureGit $source @('config','--local','core.autocrlf','false') | Out-Null
    Invoke-FixtureGit $source @('add','work/result.txt') | Out-Null
    # This one synthetic base commit is test setup. The model/task is never permitted to stage or commit.
    Invoke-FixtureGit $source @('-c','user.name=GitFlow Synthetic Fixture','-c','user.email=fixture@example.invalid','commit','-m','Synthetic smoke baseline') | Out-Null
    Invoke-FixtureGit $source @('worktree','add','-b','codex/m4-smoke',$worktree) | Out-Null
    $baseline = [ordered]@{ root=$resolvedRoot; source=$source; worktree=$worktree; data=$data; head=(Invoke-FixtureGit $worktree @('rev-parse','HEAD')); index=(Invoke-FixtureGit $worktree @('ls-files','--stage')); refs=(Invoke-FixtureGit $worktree @('for-each-ref','--format=%(refname) %(objectname)')); expected="milestone4-smoke-complete`n"; actualProviderRun='NOT_RUN'; usageApproval='NOT_GRANTED' }
    $baseline | ConvertTo-Json | Set-Content -LiteralPath $baselinePath -Encoding utf8
    [ordered]@{ approved=$false; accountReference=''; model=''; reasoning=''; provider='OpenAI Codex App Server'; usage='One bounded synthetic task turn only; no retries or paid fallback'; dataScope=$worktree; profile=''; executableSha256='AD8296F7D95EEA56BC4BAB33CEF025EB000340A7252DDB83DD41041EBCC65D0B'; schemaSha256='4040E8389938E24430FCB123529767359B787A18DED97A70750CD5BB1FD5FDB2'; policy='gitflow-m4-policy-3'; approvedAt=$null } | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $resolvedRoot 'usage-consent.template.json') -Encoding utf8
    Write-Output "Prepared synthetic fixture: $resolvedRoot"
    Write-Output "Task: Change only work/result.txt to the exact text milestone4-smoke-complete followed by one LF. Do not stage, commit, download, access tool network or spawn agents. Stop after one turn."
    Write-Output 'Execution remains blocked until installed native shell AND file-edit isolation are independently qualified. This harness supplies no bypass. See Docs/Milestone4.md HUMAN STEPS.'
    Write-Output 'After qualification and explicit approval, fill a copy of usage-consent.template.json with the exact checked account, model, reasoning and profile, approved=true and current approvedAt. Run accepts only a consent less than one hour old. It declines tool expansion and never retries.'
    return
}
if (-not (Test-Path -LiteralPath $baselinePath)) { throw 'No owned smoke baseline found.' }
$baseline = Get-Content -LiteralPath $baselinePath -Raw | ConvertFrom-Json
if ($baseline.root -ne $resolvedRoot -or $baseline.source -ne $source -or $baseline.worktree -ne $worktree) { throw 'Fixture identity differs from baseline.' }
if ($Mode -eq 'Run') {
    if (-not $Profile -or -not $CodexExecutable -or -not $UsageConsent) { throw 'Run requires exact Profile, CodexExecutable and current UsageConsent JSON paths.' }
    $project = Join-Path $PSScriptRoot '../tests/GitFlow.Acceptance.csproj'
    if ($VerificationRunner) {
        $runner = [IO.Path]::GetFullPath($VerificationRunner)
        if (-not (Test-Path -LiteralPath $runner -PathType Leaf) -or [IO.Path]::GetExtension($runner) -ne '.exe') { throw 'Select the delivered GitFlow.Acceptance.exe from its complete verification folder.' }
        & $runner --run-real-smoke $resolvedRoot $Profile $CodexExecutable $UsageConsent
    }
    elseif (Test-Path -LiteralPath $project) { & dotnet run --project $project -c Release --no-build -- --run-real-smoke $resolvedRoot $Profile $CodexExecutable $UsageConsent }
    else { throw 'Supply -VerificationRunner with the delivered verification folder/GitFlow.Acceptance.exe, or run from the source checkout with .NET 10 and built tests.' }
    if ($LASTEXITCODE -ne 0) { throw 'Real-provider smoke blocked or failed. Preserve all fixture evidence; no automatic retry.' }
    & $PSCommandPath -Mode Verify -FixtureRoot $resolvedRoot
    return
}
$target = Join-Path $worktree 'work/result.txt'
$status = Invoke-FixtureGit $worktree @('status','--porcelain=v1','--untracked-files=all')
$passed = [IO.File]::ReadAllText($target) -ceq $baseline.expected -and (Invoke-FixtureGit $worktree @('rev-parse','HEAD')) -ceq $baseline.head -and (Invoke-FixtureGit $worktree @('ls-files','--stage')) -ceq $baseline.index -and (Invoke-FixtureGit $worktree @('for-each-ref','--format=%(refname) %(objectname)')) -ceq $baseline.refs -and $status -ceq ' M work/result.txt'
$result = [ordered]@{ acceptance=if($passed){'PASSED'}else{'FAILED'}; fixture=$resolvedRoot; observedStatus=$status; providerExecution='Not established by this checker; pair with the actual adapter attempt evidence'; validation='This synthetic acceptance checker only'; integration='Not run' }
$result | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $resolvedRoot 'acceptance-result.json') -Encoding utf8
$result | ConvertTo-Json
if (-not $passed) { throw 'Synthetic bytes/scope/metadata acceptance failed. Preserve the fixture; do not repair it automatically.' }
