Current 0.6.0: [Queue unification](QueueUnification.md) is authoritative for the existing publisher controller and preserved native archive. The separate native scheduler is retired. Older checkpoint statements below are historical.

Current 0.5.2 correction: [Existing Work Queue integration](ExistingWorkQueue.md) connects external publisher observations to the desktop without importing tasks or acquiring ownership. The native scheduler remains separate.

Prior 0.5.1 checkpoint: see [Milestone 5 completion](Milestone5.md) for MXC qualification, model-specific remaining blockers, current receipts and artifact paths. Native validation command execution is implemented and verified; older statements below describe prior checkpoints. Installer lifecycle tests remain waived.

# GitFlow desktop architecture and source audit

Current tool: 0.5.0, unpublished Milestone 5 checkpoint. [Milestone 5](Milestone5.md) records current evidence and limitations. `ReviewWorkflow` shares M2 Git/trust/journals, M3 queue owner/attempt/global mutation/job controls and M4 actual results/scope. Schema 4 adds append-only, integrity-checked review records. Source H, target T, candidate C/tree, policy P, report V and human approval A remain distinct. Human waits release active capacity while durable workspace reservations prevent cross-task adoption. Review actions claim the existing single attempt slot; no second executor loop exists.

Fixed read-only Git integrity checks work without a model account. Repository commands use a separately qualified native validation policy, never an unrestricted host fallback. Local bare integration transfers objects separately, then atomically updates the exact approved old reference through Git CAS; hosted protection/expected-base routes remain unsupported. Passive Unity source launches the same external desktop and imports no desktop assembly. The per-user installer and all desktop instances share a lifetime binary-replacement lease. Dependencies are unchanged. The older foundation audit below is historical.

## Ownership and guidance

New desktop source belongs to `Geurtsy/GeurtsGameForge`, `Tools/GitFlow/`. Host-side Tools placement follows Folder Structure; binaries and intermediate output are ignored beneath this tool. Existing Unity packages, queue reservations, processors, user settings and unrelated checkout changes are outside this change.

Authoritative M5 Commandments source: `Geurtsy/GeurtsGameForge_Commandments`, version 0.75.0, commit `069aebbfa71af45778080c1f39482765532e386d`, from the clean local reference checkout. Its current upstream freshness/release state was not independently certified. Read AGENTS in full and its Documentation Maintenance, Technical, Code, Authoring, Naming (core), Automation, Folder Structure (core/roots) and AI Agent Setup owners. No native route or generic policy was edited. Unity-specific Inspector, UI Toolkit, God and licensed-library requirements do not create a Unity dependency in this explicitly requested native host. This is not a new Unity brick, and no catalogue pin or existing brick version changed.

The requested `Docs/GeurtsTechnicalGuidelines.md`, `Docs/GeurtsFolderStructureGuidelines.md` and `Docs/GeurtsAIAgentSetupGuidelines.md` do not exist in this checkout or the audited GitFlow owner. The selected current techniques provide their respective authority. No replacement guideline files or manifest redirects were invented. The older installed Documentation copy was not used as an alternate authority.

Design reference: [supplied interactive mockup](https://geurts-gitflow-brick.geurtsy11.chatgpt.site). Read its HTML, CSS and JavaScript as source reference only; the browser mockup explicitly simulates operations. The native shell follows its navigation, green accents, repository header and persistent bottom diagnostics. No rendered visual checks were performed.

## Stack and boundaries

.NET SDK 10.0.404 / runtime 10.0.15 and Avalonia 12.1.6 were restored, compiled and exercised on Windows x64. [Avalonia's documented desktop framework](https://docs.avaloniaui.net/docs/get-started) supports native desktop development on modern .NET. Exact compatibility evidence is the zero-warning build, headless functional suite and hidden Windows backend startup; a successful restore alone is not compatibility proof.

`src/Core` owns typed state, atomic persistence, redacted diagnostics and fixed read-only Git commands. It references only the .NET runtime. `src/Desktop` owns Avalonia controls and presentation; its view model shares Core services with tests. File pickers, clipboard and window lifetime stay in the desktop adapter. No web server, browser, WebView, Unity assembly, runtime AI or Python runtime is required. `tests` is a small executable acceptance suite with Avalonia Headless for nonvisual construction and workflow checks; it captures no images and never shows a window.

StateStore owns one data-directory lock, independent of repository and integration locks. Writes serialize through a semaphore and promote a flushed adjacent temporary file atomically, retaining the previous valid JSON. Settings outside the supported schema or externally edited bytes block replacement. Unsupported/damaged records remain available for recovery. Configuration is published to the model only after successful persistence. Atomic local replacement does not make an external editor participate in this application's lock; there remains a narrow external-write race between byte verification and operating-system promotion.

GitClient uses fixed arguments, `ProcessStartInfo.ArgumentList`, no shell, redirected pipes, noninteractive credentials and `CreateNoWindow`. It clears inherited GIT overrides, disables optional index locks, filesystem monitor and untracked-cache writes, and never executes a network command. Each child has a configured deadline; cancellation kills its owned process tree. Output is drained with a four-MiB-per-stream retention limit; overflow fails the observation rather than accepting truncated results. Returned Git filename facts remain exact; log/display evidence is redacted separately. Concurrent external Git or filesystem changes can make a completed observation old immediately; timestamps and explicit Refresh identify that limit.

DiagnosticLog keeps bounded recent events and durable JSONL chunks. Four-MiB rotation preserves older chunks; no automatic retention deletion runs. Known token, authorization, URL credential and secret-assignment forms are redacted before subscribers, disk and export. This is not arbitrary-secret detection. Disk failures stay visible independently of the console log. Cancellation/failure retains prior dated observations, not inferred success.

## Existing queue infrastructure and reuse decision

Audited `Geurtsy/com.geurts.gameforge.gitflow`, version 0.6.1, remote-main commit `1af093c84fc988baf818d041802f6b652791f6e4`. The initially found 0.5.3 worktree was older, so the audit used a fresh read-only source clone. No source or installed runner there was modified.

- `Tools~/Queue/GitFlowQueue.py`: deterministic Python CLI for inspect, configure, submit, process, serve, stop/resume and guarded runner upgrades. JSON configuration under `<git-common-dir>/gameforge_queue/configuration.json` reserves a persistent workspace; an ownership marker and runner identity guard reuse. Task records and receipts are Git-backed, with local recovery checkpoints. Its current configure/publisher path assumes remote `main`, which needs a reviewed change before satisfying arbitrary default-branch operation.
- `GitFlowLease.py`: modern `refs/heads/gameforge/integration-lease` coordination, renewal and fenced publication. Modern requests use `refs/heads/gameforge/queue/*`. Legacy `codex/queue` / `codex/integration-lock` refs are explicitly refused for coexistence. Never replace these protections with a machine-local desktop lock.
- `GitFlowObserve.py`: bounded safe queue observation and failure projections. Existing GitHub state is read through Git transport and configured remotes, not a fake desktop status provider.
- `GitFlowStorage.py`: read-only storage accounting. The existing Git LFS brick and Git LFS tool own cache/transfer behavior; no hashing or duplicate download was added to this milestone.
- `GitFlowModels.py`: native Codex discovery and stdio app-server metadata; bounded optional proposal execution is separate. It leaves sign-in with Codex. This audit is source inspection, not current supported-interface qualification; Milestone 4 must verify the installed Codex protocol and official documentation.
- `Editor/GitFlowQueueConsole.cs` and `GitFlowHost` are Unity presentation/bridge code. The Python engine already operates outside Unity, though project validation policies can explicitly call Unity. The desktop must not depend on those Editor assemblies or silently install its own competing processor.

Later queue work should adapt this engine under one documented ownership contract. Existing automatic publication is not this prompt's human merge approval: the engine needs an approval-bound integration contract, arbitrary default-branch support and a migration/recovery design before new desktop write controls can safely call it. Implementation worktrees must be distinct from the existing reusable integration workspace. No automatic migration, protocol change, configuration rewrite, takeover or startup is authorized by merely opening the desktop. This foundation detects only local reservation-file presence and labels remote queue health unknown.

## Supported API example

Core services are usable without a UI; callers own lifetime and cancellation:

```csharp
using var store = new StateStore(dataDirectory);
var state = store.Load();
var log = new DiagnosticLog(dataDirectory);
var client = new GitClient(log);
var root = await client.ResolveRepositoryAsync(selectedFolder, state.Preferences, cancellationToken);
var registration = new RepositoryRegistration(Guid.NewGuid().ToString("N"), "My project", root);
var observation = await client.InspectAsync(registration, state.Preferences, cancellationToken);
```

`MainViewModel.RegisterRepositoryAsync`, `RefreshAsync` and `SavePreferencesAsync` are the desktop workflow entry points, with visible error state and cancellation. Core methods throw meaningful failures; they do not log a failure as success. Optional future Unity integration should launch or explicitly connect to this host through an authenticated, versioned local adapter; no IPC endpoint is implemented in 0.1.0. The owning queue engine remains the sole integration authority.
