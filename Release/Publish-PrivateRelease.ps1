#requires -Version 7.0
# IMPORTANT: Follow the selected Geurts technical, automation and folder ownership instructions.
[CmdletBinding()]
param([switch]$Publish, [switch]$ResumeDraft)
$ErrorActionPreference = 'Stop'
$repository = 'Geurtsy/GeurtsGameForgeStandaloneGitFlow'
$sourceRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
Push-Location $sourceRoot
try {
    $version = ([xml](Get-Content -LiteralPath Directory.Build.props -Raw)).Project.PropertyGroup.Version
    $origin = & git remote get-url origin
    if ($LASTEXITCODE -ne 0 -or $origin -ne "https://github.com/$repository.git") { throw 'Only the dedicated private repository is an allowed release destination.' }
    $dirty = & git status --porcelain
    if ($LASTEXITCODE -ne 0 -or $dirty) { throw 'Commit the complete candidate before releasing. No automatic staging/commit occurs here.' }
    $head = & git rev-parse HEAD
    if ($LASTEXITCODE -ne 0) { throw 'Source commit unavailable.' }
    $validationPath = "Release/Validation-$version.json"
    $validation = Get-Content -LiteralPath $validationPath -Raw | ConvertFrom-Json
    if ($validation.version -ne $version -or -not $validation.buildPassed -or -not $validation.testsPassed -or -not $validation.nativeStartupPassed -or -not $validation.installerCompiled) { throw 'Required scoped release evidence is incomplete.' }
    foreach ($inputFile in $validation.inputs) {
        if ((Get-FileHash -LiteralPath $inputFile.path -Algorithm SHA256).Hash -ne $inputFile.sha256) { throw "Source changed after verification: $($inputFile.path)" }
    }
    $tracked = @(& git ls-files)
    if ($LASTEXITCODE -ne 0) { throw 'Committed source inventory unavailable.' }
    $expected = @($validation.inputs.path) + $validationPath
    if (Compare-Object ($tracked | Sort-Object) ($expected | Sort-Object)) { throw 'Source inventory changed after verification.' }
    foreach ($artifact in $validation.artifacts) {
        if ((Get-FileHash -LiteralPath $artifact.path -Algorithm SHA256).Hash -ne $artifact.sha256) { throw 'Release artifact differs from verified build.' }
    }
    if (-not $Publish) { Write-Output "Ready to publish private $repository v$version from $head. Pass -Publish deliberately."; return }

    # Git owns account storage. Capture helper output privately; never print, persist or place its token on a command line.
    $credentialStart = [Diagnostics.ProcessStartInfo]::new('git')
    $credentialStart.UseShellExecute = $false; $credentialStart.CreateNoWindow = $true
    $credentialStart.RedirectStandardInput = $true; $credentialStart.RedirectStandardOutput = $true; $credentialStart.RedirectStandardError = $true
    foreach ($argument in @('-c','credential.interactive=never','credential','fill')) { $credentialStart.ArgumentList.Add($argument) }
    $credentialStart.Environment['GIT_TERMINAL_PROMPT'] = '0'; $credentialStart.Environment['GCM_INTERACTIVE'] = 'Never'
    $credentialProcess = [Diagnostics.Process]::Start($credentialStart)
    $credentialOutput = $credentialProcess.StandardOutput.ReadToEndAsync(); $credentialError = $credentialProcess.StandardError.ReadToEndAsync()
    $credentialProcess.StandardInput.Write("protocol=https`nhost=github.com`n`n"); $credentialProcess.StandardInput.Close()
    if (-not $credentialProcess.WaitForExit(30000)) { $credentialProcess.Kill($true); throw 'GitHub credential lookup timed out.' }
    $credentialText = $credentialOutput.GetAwaiter().GetResult(); $null = $credentialError.GetAwaiter().GetResult()
    $credentialExit = $credentialProcess.ExitCode; $credentialProcess.Dispose()
    $passwordLine = $credentialText -split "`n" | Where-Object { $_.StartsWith('password=') } | Select-Object -First 1
    if ($credentialExit -ne 0 -or -not $passwordLine) { throw 'No stored GitHub credential is available. Sign in through Git Credential Manager first.' }
    $headers = @{ Authorization = 'Bearer ' + $passwordLine.Substring(9).TrimEnd("`r"); Accept = 'application/vnd.github+json'; 'X-GitHub-Api-Version' = '2022-11-28'; 'User-Agent' = 'GeurtsGitFlow-PrivateRelease' }

    function Invoke-PrivateGitHub {
        param([string]$Method, [string]$Address, [object]$Body, [string]$File)
        $arguments = @{ Method = $Method; Uri = $Address; Headers = $headers; SkipHttpErrorCheck = $true; TimeoutSec = 600 }
        if ($File) { $arguments.InFile = [IO.Path]::GetFullPath($File); $arguments.ContentType = 'application/octet-stream' }
        elseif ($null -ne $Body) { $arguments.Body = [Text.Encoding]::UTF8.GetBytes(($Body | ConvertTo-Json -Depth 20)); $arguments.ContentType = 'application/json' }
        $response = Invoke-WebRequest @arguments
        if ($response.StatusCode -eq 404) { return $null }
        if ($response.StatusCode -lt 200 -or $response.StatusCode -ge 300) { throw "GitHub release request failed (HTTP $($response.StatusCode)). No credentials were written to disk." }
        return $response.Content | ConvertFrom-Json
    }

    $api = "https://api.github.com/repos/$repository"
    $account = Invoke-PrivateGitHub GET 'https://api.github.com/user'
    $metadata = Invoke-PrivateGitHub GET $api
    if ($account.login -ne 'Geurtsy' -or -not $metadata.private -or $metadata.full_name -ne $repository) { throw 'Expected owner or private repository identity was not verified.' }
    $remoteMain = Invoke-PrivateGitHub GET "$api/commits/main"
    if ($remoteMain.sha -ne $head) { throw 'Remote main does not match the validated local commit.' }
    $releases = @(Invoke-PrivateGitHub GET "$api/releases?per_page=100")
    $stable = @($releases | Where-Object { -not $_.draft -and -not $_.prerelease })
    foreach ($release in $stable) { if ([version]($release.tag_name.TrimStart('v')) -ge [version]$version) { throw 'Published version is equal or newer. Choose a fresh higher version.' } }
    $draft = @($releases | Where-Object { $_.tag_name -eq "v$version" })
    $tag = & git ls-remote origin "refs/tags/v$version"
    if ($LASTEXITCODE -ne 0 -or $tag) { throw 'Tag lookup failed or this immutable release tag already exists.' }
    if ($draft.Count -gt 0) {
        if (-not $ResumeDraft -or $draft.Count -ne 1 -or -not $draft[0].draft -or $draft[0].target_commitish -ne $head -or $draft[0].author.login -ne 'Geurtsy') { throw 'An existing release/draft was preserved. Resume only this exact validated source draft with -ResumeDraft.' }
        $release = $draft[0]
    }
    else {
        $release = Invoke-PrivateGitHub POST "$api/releases" @{ tag_name = "v$version"; target_commitish = $head; name = "GitFlow $version"; body = (Get-Content -LiteralPath "Release/Notes-$version.md" -Raw); draft = $true; prerelease = $false }
    }
    foreach ($artifact in $validation.artifacts) {
        $name = [IO.Path]::GetFileName($artifact.path)
        $existing = @($release.assets | Where-Object { $_.name -eq $name })
        if ($existing.Count -gt 0) {
            if ($existing.Count -ne 1 -or $existing[0].digest -ne ('sha256:' + $artifact.sha256.ToLowerInvariant())) { throw 'Existing draft asset differs. No asset was replaced.' }
        }
        else {
            $asset = Invoke-PrivateGitHub POST "https://uploads.github.com/repos/$repository/releases/$($release.id)/assets?name=$([uri]::EscapeDataString($name))" $null $artifact.path
            if ($asset.state -ne 'uploaded' -or $asset.digest -ne ('sha256:' + $artifact.sha256.ToLowerInvariant())) { throw 'GitHub asset verification failed; release remains a draft.' }
        }
    }
    $uploaded = Invoke-PrivateGitHub GET "$api/releases/$($release.id)"
    if (@($uploaded.assets).Count -ne @($validation.artifacts).Count) { throw 'Unexpected or missing draft assets; publication stopped.' }
    foreach ($artifact in $validation.artifacts) {
        $name = [IO.Path]::GetFileName($artifact.path)
        $asset = @($uploaded.assets | Where-Object { $_.name -eq $name })
        if ($asset.Count -ne 1 -or $asset[0].state -ne 'uploaded' -or $asset[0].digest -ne ('sha256:' + $artifact.sha256.ToLowerInvariant())) { throw 'Final draft asset verification failed.' }
    }
    $release = Invoke-PrivateGitHub PATCH "$api/releases/$($release.id)" @{ draft = $false; make_latest = 'true' }
    $verified = Invoke-PrivateGitHub GET "$api/releases/latest"
    $remoteTag = & git ls-remote origin "refs/tags/v$version"
    if ($LASTEXITCODE -ne 0 -or -not $remoteTag.StartsWith($head) -or $verified.id -ne $release.id -or $verified.draft -or $verified.tag_name -ne "v$version") { throw 'Release was dispatched but final tag/feed verification failed; inspect remote state before retrying.' }
    Write-Output $verified.html_url
}
finally { Pop-Location }
