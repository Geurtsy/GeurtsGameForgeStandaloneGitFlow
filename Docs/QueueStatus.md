# Publisher, processor and waiting status — 0.6.1

The prior observer projected cached request state and a brief state.json string, hiding phase, process lifetime and gate evidence. A cached request could say validating after the live owner moved into repair or completed. Status now has independent publisher/processor, latest validation and waiting panels, with dated scope and explicit unknown/unavailable states.

## Sources and semantics

QueueRuntimeReader.Read(commonGitDirectory) reads bounded ordinary configuration.json/state.json files from gameforge_queue, OS process lifetime metadata and known invocation.json/result.json/failure.json paths under the configured Evidence/request_<SHA> directory. It never imports backend code, executes a check, acquires a service/lease lock or changes a process/request. Child process discovery uses Windows Toolhelp names/parent IDs/lifetimes, not raw command lines or provider input. Normal inspection requires neither Python nor Unity.

Publisher configuration is recorded setup, not runner readiness. Processor state, phase/detail, request, candidate and status/phase timestamps are displayed separately from the Git record state. A running PID must have started before its recorded update; reused/exited/inaccessible PIDs remain stale/not-running/unknown. This does not prove lease ownership or continuous progress. Remote lease observations retain separate scope.

An inferred current check requires validating owner state, a matching local process lifetime, exact candidate, an unfinished invocation and a start after the owner entered validation. Multiple matches are ambiguous. Repairing/proposal/review is shown as that actual phase. Failure evidence for the same run/candidate overrides a native passed report because post-command owner guards can fail. Mismatched reports never become passes. Latest check results remain reported evidence; coverage/artifact integrity is not independently certified. Bounded evidence inventory/unknown current check is visible, never guessed from the newest folder alone.

Waiting rows show queued records in submission-time/ID order, source/dependency IDs and exact control identity. The current locally observed active request is excluded from waiting without rewriting its stored state. History search/filter/pagination does not hide active work or waiting entries. Local observations remain cached with unknown remote freshness; explicit remote refresh shows an advertisement at its timestamp. Optional 15-second read-only refresh is off by default, active only in Work Queue, skips busy user operations and never invokes control actions. Failed remote reads preserve independently read local status and date/warn retained request rows.

## Verification and delivery

Source remains C:/gf-gitflow-m5/Tools/GitFlow on codex/gitflow-milestone5, uncommitted/unpublished. Commandments reference remains clean authoritative local 0.75.0 / 069aebbfa71af45778080c1f39482765532e386d; freshness unknown. Only this host tool's reader, view, tests, docs/build metadata changed. Generic rules/catalogue, Unity adapter, live repositories, publisher configuration/code and queue history remain untouched.

Focused fixtures exercise exact validation identity, owner failure after a passed command, repair phase, PID reuse/exit, partial unreadable metadata, byte preservation, waiting order, selected details and filter-independent status. Existing queue read/transfer preservation checks are reused. Standalone Git edit checks use another disposable unowned repository, preserving the publisher reservation. No live start/stop, activation, migration, model usage, implementation push/merge or release publication is authorized/performed. Installer lifecycle tests remain skipped.

A requested live read-only remote observation at 2026-11-15 07:07 Perth time saw 86 integrated records, zero queued and idle owner status. This is a dated observation, not ongoing truth. It fetched exact control objects into disposable observation storage and did not modify source refs/FETCH_HEAD/configuration or operate the publisher. Evidence/QueueStatus-live-0.6.1.json retains that projection; Evidence/QueueStatus-0.6.1.json records final checks/artifact hashes. The Gyazo URL could not be opened by the web tool; implementation follows actual metadata and the explicit request, with no visual acceptance performed.

```powershell
Set-Location 'C:/gf-gitflow-m5/Tools/GitFlow'
./Build.ps1 -Publish -Only 'Publisher processor' -InstallerCompiler 'C:/gf-buildtools/Inno7.1.1/ISCC.exe'
./artifacts/0.6.1/verification-win-x64/GitFlow.Acceptance.exe --only='Existing queue'
./artifacts/0.6.1/verification-win-x64/GitFlow.Acceptance.exe --only=Nonvisual
& './artifacts/0.6.1/win-x64/GeurtsGameForge.GitFlow.exe' --select-project 'C:/Dev/MerchantsGambit'
```

Close the old app before reusing its default data folder. Existing versioned archives are preserved and packaging refuses overwrites. Desktop/setup remain unsigned. Prior 0.6.0 owner control behavior and its native-history archive are unchanged; this patch adds observation, not another scheduler.
