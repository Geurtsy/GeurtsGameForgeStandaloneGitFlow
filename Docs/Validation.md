# Milestone 1 validation

Version 0.1.0. Windows x64, .NET SDK 10.0.404 / runtime 10.0.15, Avalonia 12.1.6, Git 2.53.0.windows.3. Scope is the new native foundation, not the existing Unity package or live queues.

`dotnet build GitFlow.slnx -c Release -warnaserror` completed with **zero warnings and zero errors**. The effective shared properties treat C# warnings as errors; the command also elevates MSBuild/XAML warnings. No warning suppression, reduced warning level or vendor-source edit was added. Avalonia 12's supported clipboard extension and PlaceholderText API replaced incompatible assumptions during compilation.

`dotnet run --project tests/GitFlow.Acceptance.csproj -c Release --no-build` passed **8/8 acceptance scenarios**. The suite uses temporary repositories and separate application data; no real project is changed. Persisted result: [acceptance evidence](../Evidence/Acceptance-0.1.0.json).

| Scenario | Covered behavior |
| --- | --- |
| Real Git / preservation | Staged plus unstaged changes, Unicode/spaced filename, NUL rename parsing, synthetic non-Windows control characters, non-main cached default branch, unchanged index/HEAD/refs/authored bytes. |
| Worktrees / queue boundary | Existing linked checkout, unfinished work preservation, shared common directory, reservation presence without false health or ownership claims, unchanged publisher configuration. |
| Conflict preservation | A real failed merge remains visibly conflicted and byte-identical after inspection. |
| Repository edges | Unborn non-main branch, detached commit, child-folder registration, unknown default branch, non-repository rejection. |
| Persistence | Restart, last-valid backup, concurrent desktop ownership refusal, external-edit conflict, malformed/future/unknown-member/null-state refusal and exact damaged-byte preservation. |
| Diagnostics | Redaction before disk/export, actual result fields, durable reload and severity selection. |
| Process boundaries | Real timeout/cancellation termination, output overflow refusal, no console window for the test child and noninteractive Git/helper environment. No desktop input is injected. |
| Nonvisual desktop workflow | XAML control construction under Avalonia Headless, repository registration/reuse, real refresh, navigation command, search/severity filter, invalid-settings preservation, valid settings/restart reconciliation. No window is shown or rendered. |

The self-contained `win-x64` publication succeeded with no compiler diagnostics. A hidden startup check constructs the real Windows/Avalonia native window and loads its XAML without displaying it or taking focus. It succeeded both with an empty application directory and with a persisted registered disposable repository: Git version reported, no startup error, native window created, no Unity assembly loaded. See [fresh native startup](../Evidence/NativeStartup-0.1.0.json) and [registered-repository native startup](../Evidence/NativeRepositoryStartup-0.1.0.json). This tests the actual executable/backend separately from the Headless suite.

Local launch evidence was collected while unrelated Unity processes were running; those processes and all user sessions were preserved. A separate [Windows CI run](https://github.com/Geurtsy/GeurtsGameForge/actions/runs/43185461851) then passed the same zero-warning build and eight scenarios, plus actual self-contained native startup with Unity confirmed closed before and after execution. Its exact tested candidate is `3432d8045543b56b7461f5c94a599033b23a4b71`; the runner was Windows Server 2025 with SDK 10.0.404 and Git 2.56.0.windows.4. See [CI evidence](../Evidence/WindowsCI-0.1.0.json). The source and published application have no Unity references, discovery, IPC, native dependency or startup requirement. Native picker/clipboard/manual normal-window operation remain unverified. No installer is included in Milestone 1. Visual checks are not performed and are not required by the selected guidance. Linux is not qualified.

The longest generated task-owned path observed after build/publication was 167 characters, below the 259-character limit. Source uses CRLF under the tool-local attributes; generated lock/evidence files are preserved as generated where applicable. Reproducible commands are in Build.ps1. Reuse this evidence for unchanged inputs; later write, queue, Codex and installer milestones require their own affected checks.

Documentation impact: implementation-specific contracts/help/build/recovery/limitations are updated here. Generic Commandments rules are unaffected, Unity GitFlow 0.6.1 is unchanged, and no brick catalogue entry or consumer adoption is claimed. Runtime/product/manifest/change metadata are synchronized at this new tool's independent 0.1.0 version.
