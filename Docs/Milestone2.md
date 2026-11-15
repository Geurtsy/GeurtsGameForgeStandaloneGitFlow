# Milestone 2 checkpoint

Version 0.2.0, 2026-11-13 (Australia/Perth). Local implementation only; no push, merge, release, queue activation, agent execution or migration.

## Source and readiness

Worktree `C:/gf-gitflow-m2`, branch `codex/gitflow-milestone2`, based on Milestone 1 release/main commit `7cae3af0391bc602ff188c37b1ffc17d00add021`. The original `codex/brick-developer-mode` checkout/index/unrelated work is preserved. The unchanged foundation readiness build passed with zero warnings/errors and all 8 existing scenarios before implementation. Historical Milestone 1 evidence is not claimed as Milestone 2 evidence.

The direct request selects only `GeurtsGameForge_GitFlow_Milestone2_CodexPrompt_v1.md`, with `GeurtsGameForge_GitFlow_Codex_ImplementationPrompt_v2.md` as parent. It overrides the parent's Milestone 1-only boundary and generic standing publication rules. Existing workflows/runners remain unchanged.

Authoritative guidance: Commandments 0.75.0, commit `069aebbfa71af45778080c1f39482765532e386d`. Selected owners: Documentation Maintenance 1.0.1; Technical 0.21.0; Code 0.3.0; Authoring 0.1.4; Naming 0.2.0 core; Automation 0.15.0; Folder Structure 0.17.1 core/roots; AI Agent Setup 3.2.0. AGENTS was read fully, unchanged selected guidance retained, and the current Automation changes read. Publication state of this exact documentation revision was not independently certified. The three historical `Docs/*Guidelines.md` references remain absent; no instruction files were invented/rewritten. The standalone-tool exception retains zero Unity/vendor assembly dependencies. Generic documentation/catalogue/Unity queue owners are unchanged.

Toolchain: .NET SDK 10.0.404, pinned Avalonia 12.1.6, Git 2.53.0.windows.3, Git LFS 3.7.1. No dependency upgrade.

## Implementation and safety limits

GitClient extends the existing hidden argument-array adapter with NUL stdin, bounded content-bearing output and transfer inactivity/progress. No view contains shell Git commands. Read-only status/diff disables external clean/process helpers as well as diff/textconv. Standard LFS pointer/hash comparisons recognise matching materialised content without executing filters; custom filtered comparisons have a visible limitation. Immutable pointer metadata and metadata-bound working verification are bounded/reused; mutation preconditions still read selected bytes freshly.

RepositoryOperations owns distinct canonical common/worktree identities, literal paths, previews, scoped trust, whole-file index actions, reviewed-index commits and local branches/worktrees. Windows directory-handle resolution normalizes short-name aliases. Selected paths cannot traverse metadata, nested repositories or reparse points. Sparse/partial/submodule configurations and active merge/rebase/cherry-pick operations are inspection-only where unsupported. Creation preflights actual base-tree paths and shared metadata headroom. No forced create, stash, deletion or cleanup fallback exists.

OperationJournal reuses StateStore's flushed adjacent-file promotion for schema-1 intent/result/workspace records. OS-enforced handles coordinate the canonical shared repository across processes/data directories; a cache-identity lock prevents simultaneous shared-cache transfers. Existing Git locks are preserved. Intent is durable before dispatch. Exact commit parent/tree and actual branch/worktree records reconcile lost responses; ambiguous partial state stays REVIEW_REQUIRED. Commit messages are omitted from durable evidence. This is not a task database, scheduler or distributed lease.

Trust fingerprints effective configuration, hooks and attributes; it is session-scoped, invalidates on drift and does not sandbox scripts. Known publisher reservations and modern/legacy coordination refs block writes without stopping their owner. Local coordination cannot fence arbitrary external Git tools or remote writers; prechecks and actual after-inspection detect conflicts rather than silently retrying. Remote protection is not certified. Local `gitflow.integrationBranch` / repeated `gitflow.protectedBranch`, known cached default branches and conservative main/master defaults block direct commits. Users can create task branches through the UI.

LargeFileService uses installed Git LFS, discovered storage/endpoint and the installed matcher's actual expansion. Cached-only never fetches. Separate download approval is bound to the pinned revision, exact missing scope and endpoint. Recent-history/search-all/autodetect expansion is disabled process-locally. Fetch and checkout are independently verified. Modified files/staged alternatives are excluded; corrupt objects are retained without automatic repair. Unsupported literal glob names, credential-bearing endpoints, unknown scope or inaccessible caches fail visibly. Equivalent object IDs are deduplicated; unchanged verified cache objects are not rehashed on refresh. No shared cache is deleted, pruned or relocated.

The desktop shares these services. Changed lists page 100 paths, previews cap 128 KiB, and LFS lists cap 1000 rows with an omission notice. Text is rendered as data. Trust and action approval are separate. Busy actions prevent repository changes; plans/previews retain captured identities. Diagnostics remains persistent/filterable; selected-repository filtering avoids unrelated repository exports. Source/diff/config bodies are withheld from routine logs. No authentication material enters preferences.

## Exact commands and artifact locations

Working directory: `C:/gf-gitflow-m2/Tools/GitFlow`.

```powershell
dotnet restore GitFlow.slnx --locked-mode
dotnet build GitFlow.slnx -c Release --no-restore -warnaserror
dotnet run --project tests/GitFlow.Acceptance.csproj -c Release --no-build
dotnet publish src/Desktop/GitFlow.Desktop.csproj -c Release -r win-x64 --self-contained true -o artifacts/win-x64 -warnaserror
./artifacts/win-x64/GeurtsGameForge.GitFlow.exe
```

`./Build.ps1 -Publish` adds the acceptance gate and portable ZIP. Output executable: `C:/gf-gitflow-m2/Tools/GitFlow/artifacts/win-x64/GeurtsGameForge.GitFlow.exe`. ZIP: `C:/gf-gitflow-m2/Tools/GitFlow/artifacts/GeurtsGameForge-GitFlow-0.2.0-win-x64.zip`. Keep the full publish folder together. Developers need .NET 10 SDK; end users do not need a separately installed runtime. No installer/code signing. Use `--data-directory C:/gf-gitflow-m2/Tools/GitFlow/artifacts/manual-data` for isolated desktop state.

## Acceptance boundaries

Fixtures use local identities, isolated system/global Git configuration, controlled hooks, a loopback-only LFS server and disposable shared caches. Real Git/LFS performs mutations/transfers. No game repository, production remote, real credential or user shared cache is touched. Disk-full/permission failures are deterministic child-process injections, not real drive exhaustion. Tests compare actual index/refs/working bytes and retained cache content. Actual result artifacts are recorded below after verification.

Unity/Unity Hub-closed qualification is **BLOCKED on this host** while those user sessions are running; they are preserved. Hidden Windows native startup can verify the actual executable/backend/XAML without focus takeover, but is separate from that required condition. Manual normal-window/picker/clipboard interaction is NOT_RUN. Linux and a machine without Unity installed are NOT_RUN. No visual checks/screenshots/input injection or Unity launch are performed.

**HUMAN STEPS:** Close Unity and Unity Hub normally when convenient, preserving unsaved work. Rerun the suite above, then `./Test-NativeStartup.ps1 -RequireUnityClosed -ReportName native-unity-closed.json`. No Codex/GitHub login is needed. Do not label Milestone 2 fully accepted while this required condition is unverified. Stop here; Milestone 3 remains disabled.

Primary contracts: [Git add](https://git-scm.com/docs/git-add), [restore](https://git-scm.com/docs/git-restore), [diff](https://git-scm.com/docs/git-diff), [worktree](https://git-scm.com/docs/git-worktree), [LFS fetch](https://github.com/git-lfs/git-lfs/blob/main/docs/man/git-lfs-fetch.adoc), [checkout](https://github.com/git-lfs/git-lfs/blob/main/docs/man/git-lfs-checkout.adoc) and [configuration](https://github.com/git-lfs/git-lfs/blob/main/docs/man/git-lfs-config.adoc). Installed help/options were verified rather than replacing the transfer protocol.

## Recorded checkpoint results

- PASSED: original Milestone 1 readiness, 8/8 scenarios and zero compiler warnings/errors.
- PASSED: final 0.2.0 Release compilation, zero warnings/errors; `artifacts/build.log`.
- PASSED: final complete acceptance suite, 18/18 scenarios (8 foundation regressions plus 10 Milestone 2 groups); `Evidence/Acceptance-0.2.0.json` and `artifacts/acceptance.log`. Disposable root: `C:/Users/david_3oqzree/AppData/Local/Temp/gitflow-028eab7f22`.
- PASSED: self-contained win-x64 publication; `artifacts/publish.log`.
- PASSED: actual Windows native startup with fresh state and persisted two-repository fixture state; `Evidence/NativeStartup-0.2.0.json` and `Evidence/NativeRegisteredStartup-0.2.0.json`. Both report native window and Milestone 2 controls loaded, no Unity assemblies and no startup error.
- OBSERVED: fresh hidden initialization 562 ms, working set 125,599,744 bytes; registered hidden initialization 890 ms, working set 156,995,584 bytes. The 500-ms post-start samples used 187.5 / 203.125 ms CPU respectively; these include startup/background work and are not steady-state visible-UI benchmarks or performance guarantees.
- VERIFIED LIMIT: executable Authenticode status is NotSigned. No installer was created.
- BLOCKED: required Unity/Unity Hub-closed qualification. The actual check refused execution while 4 Unity and 5 Hub processes were running; these sessions were preserved. See `Evidence/Milestone2Conditions.json`.
- NOT_RUN: manual normal-window/native picker/clipboard interaction, absent-Unity installation machine, and Linux.
- PRESERVED: original checkout/index/unrelated work; existing queue runners/workflows; user game repositories/shared caches. No push, merge, release, agent, migration or queue activation occurred. Implementation changes are left uncommitted in the dedicated branch/worktree for review.

The 10 Milestone 2 groups cover: diff bases/renames/deletions/binary/oversized/untracked/driver and clean-filter isolation; literal selections/partial staging/unrelated asset-meta preservation; unborn unstage/first commit; complete-index commit, stale/duplicate/protected/identity/hook/signing outcomes; branches, clean switching, ignored-file collisions, worktree creation/adoption/path collision; cross-process ownership/Windows aliases/external locks/trust drift/known writers; lost-response and partial-worktree reconciliation; cached-only/shared-cache/verification reuse/implicit-download prevention; exact loopback download and hostile recent-history defaults; corruption/missing objects/cancellation/disk-full/permission injections. All mutations/downloads are confined to fixtures. Required closed-Unity and manual checks remain separate from these passes.

Safety/compatibility limits: custom filtered diffs can be filter-free representations; use explicit LFS plans for pointer/content facts. Arbitrary literal LFS glob characters are refused. Sparse/partial/submodule and active integration states are inspection-only. Git hooks/helpers remain trusted code, not sandboxed. Empty repositories on protected initial branches need an owner-prepared nonprotected unborn branch before the first commit; no orphan/rename or protection bypass was added. Existing remote workflow artifact naming still targets 0.1.0 and must be reviewed before any later authorised publication. No workflow was edited for this local checkpoint.

## Changed paths
- `Tools/GitFlow/Build.ps1`
- `Tools/GitFlow/CHANGELOG.md`
- `Tools/GitFlow/Directory.Build.props`
- `Tools/GitFlow/Docs/Architecture.md`
- `Tools/GitFlow/Docs/Milestone2.md`
- `Tools/GitFlow/Docs/Recovery.md`
- `Tools/GitFlow/Docs/Roadmap.md`
- `Tools/GitFlow/Evidence/Acceptance-0.2.0.json`
- `Tools/GitFlow/Evidence/Milestone1Readiness-20261113.json`
- `Tools/GitFlow/Evidence/Milestone2Conditions.json`
- `Tools/GitFlow/Evidence/NativeRegisteredStartup-0.2.0.json`
- `Tools/GitFlow/Evidence/NativeStartup-0.2.0.json`
- `Tools/GitFlow/README.md`
- `Tools/GitFlow/src/Core/ApplicationState.cs`
- `Tools/GitFlow/src/Core/GitClient.cs`
- `Tools/GitFlow/src/Core/GitExecutionOptions.cs`
- `Tools/GitFlow/src/Core/LargeFileService.cs`
- `Tools/GitFlow/src/Core/OperationJournal.cs`
- `Tools/GitFlow/src/Core/RepositoryModels.cs`
- `Tools/GitFlow/src/Core/RepositoryOperations.cs`
- `Tools/GitFlow/src/Core/RepositoryPaths.cs`
- `Tools/GitFlow/src/Core/StateStore.cs`
- `Tools/GitFlow/src/Desktop/App.axaml.cs`
- `Tools/GitFlow/src/Desktop/app.manifest`
- `Tools/GitFlow/src/Desktop/GitFlow.Desktop.csproj`
- `Tools/GitFlow/src/Desktop/MainViewModel.cs`
- `Tools/GitFlow/src/Desktop/MainViewModel.GitTools.cs`
- `Tools/GitFlow/src/Desktop/MainWindow.axaml`
- `Tools/GitFlow/src/Desktop/MainWindow.GitTools.cs`
- `Tools/GitFlow/Test-NativeStartup.ps1`
- `Tools/GitFlow/tests/LargeFileFixtures.cs`
- `Tools/GitFlow/tests/MilestoneTwo.cs`
- `Tools/GitFlow/tests/Program.cs`
