# Application update and private release contract — 0.7.0

## Ownership and supported use

Repository: Geurtsy/GeurtsGameForgeStandaloneGitFlow, private. Local source: C:/gf-standalone. Imported verified 0.6.2 source only from C:/gf-gitflow-m5/Tools/GitFlow; original source/index/history and runtime files remain there unchanged. Existing independent Git-backed publisher and archived former-native tasks retain their owners. No Unity, Python, model-provider authentication or agents are required for app updates. Git for Windows and its saved GitHub credential with access to this private repository are required. GitHub read-only Contents permission suffices for release consumption. No token is stored in desktop settings or passed to the helper.

Settings > App updates exposes Check for updates and Update and restart. Opening the app or panel never contacts GitHub. There are no startup jobs, periodic checks, auto-updater service or automatic installations. Initial bootstrap requires installing 0.7.0 with Setup once; extracted builds can read releases but in-place updates require the installer's registered owned directory. Preserve AppId and registry identity across versions. Save settings/form edits before restarting; transient unsaved fields are not restored.

## Release transport and handoff

GitHubUpdates checks the fixed repository's latest non-draft/non-prerelease numeric vMAJOR.MINOR.PATCH release. Only a strictly newer version with one exact GeurtsGameForge-GitFlow-VERSION-Setup-win-x64.exe asset, uploaded state, bounded size and GitHub-provided SHA-256 is eligible. Missing/access-denied/malformed releases are unavailable, never reported as current. Download rechecks the release identity, streams to a fresh .partial file, validates size/hash and only then renames to .exe. Storage redirects are allowlisted HTTPS and receive no Authorization header. Git credential lookup is noninteractive, outside game repositories, and never logged.

ApplicationUpdateHandoff copies only manifest-owned top-level runtime dependencies to a unique short helper folder under %LOCALAPPDATA%/GeurtsGameForge/GitFlowUpdates. PrepareAsync validates the registered installation, ownership manifest, path/link/data separation and quiescence. App settings gain only an optional ApplicationUpdateReceipt pointer; schema 1 remains backward-compatible and no task database is migrated. The user action persists the receipt and starts the detached helper; only its ready handshake causes normal window closure and settings/layout save.

The helper waits up to two minutes for the exact parent PID/start lifetime. Cancellation/changed bytes/invalid plans abort before Setup. WindowsApplicationUpdateHost uses the original per-user Inno installer with /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP- and exact /DIR and /LOG arguments. Installer leases, ownership/collision/downgrade checks and installation.pending repair behavior remain authoritative. No forced app closure, queue-worker stop or process takeover. Other GitFlow windows block installation. A timeout never kills an installer or asserts rollback.

Exit code zero is followed by binary/manifest version and pending-marker checks. Restart uses the same --data-directory plus an owned receipt argument. Result state remains Restart pending until the new version initializes and ConfirmRestart verifies profile/version/manifest identity. Failure retains result.json/setup.log/plan.json and installer/helper files. Logs contain no credentials or game contents. Retained stage folders are not automatically deleted; preserve them for diagnosis and remove completed update stages deliberately if storage is needed. Interrupted replacement may require the same or newer Setup to repair binaries; it is not a game rollback.

## Extension and release APIs

GitHubUpdates(HttpClient) exposes CheckAsync, ReadRelease and DownloadAsync for the shared transport. ApplicationUpdateHandoff exposes Eligibility, PrepareAsync, StartAsync, ApplyAsync and ConfirmRestart. IApplicationUpdateHost is the fixture/host side-effect boundary; production always uses WindowsApplicationUpdateHost and the registered installation. No arbitrary commands/arguments or alternate provider/repository are accepted in plans.

Build on Windows with .NET SDK 10 and locked dependencies. Use C:/gf-standalone to preserve path headroom. Current .NET/Avalonia/native dependencies are unchanged. Package-Release.ps1 compiles only with the existing pinned Inno 7.1.1 compiler, packages versioned artifacts without overwrites and writes SHA256SUMS-VERSION.txt. Release/Publish-PrivateRelease.ps1 requires PowerShell 7, clean committed source, exact input/artifact fingerprints in Release/Validation-VERSION.json and matching remote main. It verifies the repository is private and authenticated owner Geurtsy, reserves a draft for the exact commit, verifies every uploaded asset, publishes and checks the final tag/feed. -ResumeDraft can resume only its matching owned source/draft/assets; nothing is overwritten. No public release or original Forge push.

```powershell
Set-Location 'C:/gf-standalone'
./Build.ps1 -Only 'Private app updates'
dotnet run --project tests/GitFlow.Acceptance.csproj -c Release --no-build -- --only=Nonvisual
dotnet publish src/Desktop/GitFlow.Desktop.csproj -c Release -r win-x64 --self-contained true -o artifacts/0.7.0/win-x64 --no-restore -warnaserror
dotnet publish tests/GitFlow.Acceptance.csproj -c Release -r win-x64 --self-contained true -o artifacts/0.7.0/verification-win-x64 --no-restore -warnaserror
./Test-NativeStartup.ps1 -ReportName native-startup-0.7.0.json
./Package-Release.ps1 -InstallerCompiler C:/gf-buildtools/Inno7.1.1/ISCC.exe
# After source/artifact validation is recorded, the authorized candidate is committed and private main matches:
./Release/Publish-PrivateRelease.ps1 -Publish
# Explicit read/download verification only; fresh disposable storage, never runs Setup:
./artifacts/0.7.0/verification-win-x64/GitFlow.Acceptance.exe --inspect-application-update 0.6.2
```

## Verification limits and documentation impact

Focused synthetic tests cover API authorization vs storage redirects, checksum rejection, downgrade/missing-digest refusal, cancellation, exact parent shutdown ordering, modified staged installers, installer/post-install failure, exact restart profile and byte preservation of fixture settings/history/tasks/credentials. Existing nonvisual desktop and hidden native startup checks remain. Physical installation/upgrade/removal/restart lifecycle is NOT RUN at user instruction; fixture adapters do not certify real Windows installer behavior. No visual checks or external model-provider tests. Artifacts are unsigned. A private feed download verification does not establish installation success.

Documentation maintenance affects this standalone repository's README, UserGuide, changelog, update contract, build/version metadata, project route and release notes/evidence. Commandments generic rules/catalogue, original Forge source, Unity adapter and live game/publisher configurations are unaffected. Historical milestone docs/contracts remain dated records. Their prior evidence remains under C:/gf-gitflow-m5/Tools/GitFlow/Evidence and was not imported as current standalone-release evidence. Selected authoritative local Commandments 0.75.0 / 069aebbfa71af45778080c1f39482765532e386d, freshness unknown. Source publication, release publication and consumer installation remain separate outcomes.
