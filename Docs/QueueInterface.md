# Queue interface — 0.6.2

## Scope and presentation

Apply to the standalone Work Queue view. Happening now retains the observed task title and actual phase; named checks distinguish current inferred activity, saved reported outcomes and unknown activity. Waiting remains independent of history search/filter, in submission-time order. Primary rows omit internal refs, hashes, PIDs, module paths and raw reports. All tasks and history, Task details, Manage the queue, Troubleshooting and Older desktop tasks are collapsed by default. No records are removed, migrated, cancelled or rewritten.

Queue refresh reads the selected remote; unavailable until a connection is selected. Troubleshooting offers saved local refresh, connection selection and optional read-only 15-second refresh while Work Queue is open. Main text shows snapshot/update times, local-versus-online scope and failed refresh warnings; no waiting rows in a cached view never certifies an empty online queue. Exact provenance, findings and check evidence remain under Technical status. See [unchanged status semantics](QueueStatus.md).

Manage the queue retains review/confirmation and source/configuration identity guards. Everyday action summaries describe graceful stop, allowing restart without launching, independent service start and exact committed-source submission. Start/submission can automatically process and publish changes. AI repair-enabled actions still require the named account/content/usage acknowledgment; the full bound policy is inspectable before confirmation. No control is invoked by opening/refreshing the UI. Python setup is under Troubleshooting > Worker setup. Core control logic is unchanged.

Activity log is collapsed, relinquishes its grid space, and restores its saved height on expansion. The existing copy/export/filter controls remain. File-action permissions and recovery are retained in collapsed sections. Optional Unity and standalone provider diagnostics are unchanged.

## Build and evidence

Source C:/gf-gitflow-m5/Tools/GitFlow, branch codex/gitflow-milestone5, uncommitted/unpublished. Authoritative local Commandments 0.75.0 / 069aebbfa71af45778080c1f39482765532e386d; freshness unknown. Documentation impact: README, UserGuide, this contract and tool changelog/build version updated. Generic Commandments/catalogue/Unity adapter policies are unaffected. QueueStatus 0.6.1 remains dated historical/semantic evidence, not the current layout contract.

Use focused nonvisual desktop workflow and hidden native startup; no visual checks. Reuse unchanged 0.6.1 queue discovery/runtime safety evidence and 0.6.0 publisher-control evidence rather than re-executing unchanged control fixtures. Evidence/QueueInterface-0.6.2.json records actual results and artifact hashes. Installer compilation is distinct from installation/upgrade/removal tests, which remain skipped by user instruction. No live publisher operations, game mutations, provider usage, implementation commit/push/merge or public release.

```powershell
Set-Location 'C:/gf-gitflow-m5/Tools/GitFlow'
./Build.ps1 -Only Nonvisual
dotnet publish src/Desktop/GitFlow.Desktop.csproj -c Release -r win-x64 --self-contained true -o artifacts/0.6.2/win-x64 --no-restore -warnaserror
dotnet publish tests/GitFlow.Acceptance.csproj -c Release -r win-x64 --self-contained true -o artifacts/0.6.2/verification-win-x64 --no-restore -warnaserror
./Test-NativeStartup.ps1 -ReportName native-startup-0.6.2.json
./Package-Release.ps1 -InstallerCompiler C:/gf-buildtools/Inno7.1.1/ISCC.exe
& './artifacts/0.6.2/win-x64/GeurtsGameForge.GitFlow.exe' --select-project 'C:/Dev/MerchantsGambit'
```

Close the previous app normally before launching with the same default data directory. Earlier versioned artifacts are preserved. This patch does not install itself or qualify the unsigned installer lifecycle.
