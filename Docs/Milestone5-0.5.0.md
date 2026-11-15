# Milestone 5 release checkpoint — 0.5.0

Local/unpublished code and artifacts; release qualification is incomplete. Installation, upgrade and removal lifecycle tests were explicitly waived by the user: "ignore these required tests and continue". They were not run. No production queues, legacy runner changes, live migration, real game mutations, provider sign-in/usage, implementation commit/push/merge or public release occurred. Fixture commits/merges/transfers/crashes were confined to disposable repositories. No visual checks were performed.

## Source, readiness and ownership

Implementation: `C:/gf-gitflow-m5`, branch `codex/gitflow-milestone5`, base `7cae3af0391bc602ff188c37b1ffc17d00add021`; uncommitted retained M2–M4 plus M5, index empty. Original user checkout and `C:/gf-gitflow-m4` were not edited. All 772 recorded M4 inputs still match byte-for-byte. A fresh M4 real-worker-crash regression passed before M5 implementation; inherited native sandbox/provider blockers were verified and retained, not treated as completed acceptance. See `Evidence/Milestone5Readiness.json`.

Contracts: Downloads parent ImplementationPrompt v2, previous Milestone4 prompt and Milestone5 prompt; the user's direct scope/stopping boundaries and subsequent installer-test waiver govern their interpretation. Selected clean Commandments reference 0.75.0, commit `069aebbfa71af45778080c1f39482765532e386d`. Root and applicable documentation/technical/code/authoring/naming/automation/folder/agent-setup plus Unity/Editor/brick-contract owners were read. Documentation Maintenance was reread before delivery. No managed generic guidance, live consumer package, released catalogue pin or unrelated repository was changed.

## Implemented behavior

- Schema 4 appends immutable, integrity-checked source/candidate/profile/report/manual/publication/integration/operation records. Quiescent 1–3 upgrades take verified backup under existing ownership; no live store was upgraded here.
- Existing M2 explicit index/staging/commit workflow produces H; selecting an existing verified task commit is a separate action, never an automatic commit. Actual retained source bytes/result/revision/trust are bound; unrelated staged ambiguity blocks capture and unselected working files survive.
- Dedicated owned candidate worktrees use pinned H/T and explicit fast-forward or history-preserving true merge. Conflicts remain intact. Explicit clean repair adoption gives a new C identity. Conditional/per-worktree configuration, relative hooks and scripted merge drivers are refused pending separate qualification, without disabling them. Supported hooks/signing are retained; actual parents/tree/configuration are checked.
- Versioned Git integrity, installed .NET/TRX and installed Unity Edit Mode/NUnit profiles declare commands, resources, outputs, environment, timeout and manual requirements. Trusted Git checks actually run and write fresh hashed reports; they are not software tests. Generic/Unity command execution has no host fallback and is blocked pending native containment. Required policy is frozen; report failures/missing/zero tests and stale inputs do not turn into pass. Required manual evidence and final full-C approval are independent.
- One explicit review stage uses the existing queue attempt/owner/global mutation/job slot. No new scheduler/model dispatch. Human waits retain cross-store workspace reservations. Pause/cancel/restart use existing process-stop/recovery rules. Durable completed validation survives a lost completion; interrupted output is not adopted as passing.
- A concrete local exclusively owned bare route separately approves exact object transfer, then performs Git expected-old T-to-C CAS. Checked-out/linked destinations and external/unknown ownership are refused. A target race to another ancestor of C is still rejected. Only authoritative confirmation marks Integrated/SUCCEEDED; recovery observes exact C/descendants with authorship uncertainty, without replay. Dependencies require current integrated reachability and explicit successor replanning.
- Native desktop controls and packaged offline Help expose source capture, candidate/diff, profile, evidence/manual requirements, publication/final approval, decline/request changes and repair. Selection/refresh cannot authorize work. Fixed inherited audit redaction to bound one observed value, preventing a timeout-dependent indexing failure.
- Optional passive Unity package `com.geurts.gameforge.gitflow.companion` 0.5.0 has two native Editor menu actions and launches the same external executable with one literal project path. Shared argument code is source-linked into Core; no Unity dependency enters the desktop. Real generated `.meta` files and local Git-based consumer verification are retained; no catalogue publication/adoption occurred.
- Windows installer source compiles with explicitly selected Inno Setup 7.1.1. Stable per-user AppId `95CD8609-79BD-4C4C-980C-D4AA06258D17`, exact owned-file inventory, short fixed-drive path checks, shared desktop-lifetime replacement lease, pending-install intent, downgrade/unowned collision/recovery refusal and data-preserving uninstall support. No app auto-launch, elevation, updater, service, startup task, account or download is added. Runtime lifecycle remains untested under the waiver.

## Artifacts and commands

All delivered files are under `C:/gf-gitflow-m5/Tools/GitFlow/artifacts`:

| Artifact | Exact location |
| --- | --- |
| Desktop folder | `C:/gf-gitflow-m5/Tools/GitFlow/artifacts/win-x64/GeurtsGameForge.GitFlow.exe` |
| Desktop ZIP | `C:/gf-gitflow-m5/Tools/GitFlow/artifacts/GeurtsGameForge-GitFlow-0.5.0-win-x64.zip` |
| Installer | `C:/gf-gitflow-m5/Tools/GitFlow/artifacts/GeurtsGameForge-GitFlow-0.5.0-Setup-win-x64.exe` |
| Self-contained tests | `C:/gf-gitflow-m5/Tools/GitFlow/artifacts/verification-win-x64/GitFlow.Acceptance.exe` |
| Tests ZIP | `C:/gf-gitflow-m5/Tools/GitFlow/artifacts/GeurtsGameForge-GitFlow-0.5.0-verification-win-x64.zip` |
| Optional Unity source | `C:/gf-gitflow-m5/Tools/GitFlow/artifacts/GeurtsGameForge-GitFlow-0.5.0-UnityAdapter-source.zip` |
| SHA256 | `C:/gf-gitflow-m5/Tools/GitFlow/artifacts/SHA256SUMS-0.5.0.txt` |

PowerShell launch with a fresh dedicated preview store, preserving existing default queue data:

```powershell
& 'C:/gf-gitflow-m5/Tools/GitFlow/artifacts/win-x64/GeurtsGameForge.GitFlow.exe' --data-directory 'C:/gf-gitflow-m5-preview-data'
```

Build/publish/package in a fresh artifact directory (existing immutable archives are deliberately refused):

```powershell
Set-Location 'C:/gf-gitflow-m5/Tools/GitFlow'
./Build.ps1 -Publish -Only M5 -InstallerCompiler 'C:/gf-buildtools/Inno7.1.1/ISCC.exe'
./artifacts/verification-win-x64/GitFlow.Acceptance.exe --only=M5
./Test-NativeStartup.ps1 -ReportName native-recheck.json
```

Omit `-Only` for the full regression suite; this checkpoint reused valid M4 evidence and ran focused changed-boundary regressions. Build prerequisites: SDK 10.0.404, locked restore, official Inno compiler 7.1.1 supplied explicitly. Self-contained output includes .NET 10.0.15, Avalonia 12.1.6, Microsoft.Data.Sqlite 10.0.15, SQLitePCLRaw 3.0.5/native SQLite 3.53.4 and dependency notices. Git/LFS/Codex/Unity remain separate capabilities, never bundled or silently installed.

Future isolated installation command (not executed here):

```powershell
& 'C:/gf-gitflow-m5/Tools/GitFlow/artifacts/GeurtsGameForge-GitFlow-0.5.0-Setup-win-x64.exe'
# After actual default-path installation only:
& "$env:LOCALAPPDATA/Programs/GeurtsGameForge/GitFlow/GeurtsGameForge.GitFlow.exe" --data-directory 'C:/gf-gitflow-m5-preview-data'
& "$env:LOCALAPPDATA/Programs/GeurtsGameForge/GitFlow/unins000.exe"
```

The uninstaller is generated during installation; no actual installed `unins000.exe` or standalone uninstaller artifact exists in this delivery. Default data/credentials/reports/recovery/cache/projects are outside the owned payload and retained. The compiler was used in official portable mode and displayed "Non-commercial use only"; commercial redistribution/licensing terms remain for review before distribution. All product artifacts are unsigned and unpublished. Compilation/hash verification is not installation acceptance.

## Evidence and release limits

`Evidence/Milestone5Results.json` is the actual scenario/fixture summary; `Evidence/Verification-0.5.0.log` records final self-contained focused checks. `Evidence/Artifacts-0.5.0.json` binds archive hashes, complete payload matching, exact installer ownership and absence of packaged state. `Evidence/UnityAdapter-0.5.0.json` records authoring and real Git-resolved disposable consumer smoke; `Evidence/UnityMetadata-0.5.0.log` records the actual metadata source gate. `Evidence/Milestone5Inputs.json` binds final source; `Milestone5Delta.json` compares to the preserved M4 source.

Blocking/unverified boundaries:

1. M4: 0.149.1 allowed tool loopback despite network-disabled policy; 0.168.0 needs broader reads and is evaluation-only. Setup/readiness does not qualify containment. No account sign-in or real provider turn was run. A compatible pinned contract must pass native command/edit/read/network/junction/extension checks before a smoke.
2. M5: repository-script/Unity validator command, network/read/protected-input, output/environment and cancellation boundaries remain unqualified. No validation-specific receipt was issued and no receipt import/enable toggle exists. Validation-specific qualification/receipt tooling must be completed against a compatible base contract. No host shell fallback or fabricated pass is provided. Supported read-only Git integrity is explicitly narrower than compile/test acceptance.
3. Real-provider smoke additionally needs an explicitly named account/profile/model/reasoning, exact synthetic fixture content/data scope, endpoint and approval for one bounded turn (180 seconds, no retries or paid fallback; actual credits/cost not guaranteed). Use the inherited Smoke/Test-CodexSmoke.ps1 Prepare/Run/Verify harness only after qualification and that separate approval. No current permission authorizes real usage.
4. Hosted/GitHub protected branch/PR/queue expected-base integration and external source uploads remain unsupported. Local bare CAS is the implemented route. LFS publication, submodule/symlink integration, conditional settings/custom merge drivers and other unqualified strategies block rather than bypass policy.
5. Installer lifecycle, installed/no-SDK/no-Unity clean-machine operation, upgrade/downgrade/uninstall interruption and removal preservation were not run at user request. No installation on this host was substituted. Authenticode signing/SmartScreen acceptance and commercial distribution qualification remain outstanding; no release publication occurred.
6. Unity 6000.6.8f1 passive launcher compile/Git adoption/selection passed in disposable fixtures. Generic Unity candidate tests/player builds, licenses/modules/cached restore, other Editor versions and live consumer adoption are unverified. Existing Editors/Hub were not closed. Final startup was hidden/nonvisual with user Unity sessions present; closed-Unity/offline/interactive picker/clipboard/suspend acceptance was not rerun. Existing CI/released catalogue pins remain unchanged; manual local packaging is the verified path.

Documentation impact: updated owning tool version/changelog, README/offline Help, architecture, queue, recovery, roadmap, installer/package build instructions and this checkpoint together. Parent Game Forge packages, God/legacy queue, Commandments generic standards, existing games, live package manifests/catalogue entries and published releases are unaffected. Optional package version/capability contract/usage/metas are source-only and unpublished. No future activation or migration is authorized by these artifacts. Stop at this checkpoint.
