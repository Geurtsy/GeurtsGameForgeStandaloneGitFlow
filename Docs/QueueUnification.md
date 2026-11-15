# Existing Work Queue unification — 0.6.0

## Delivered contract

The app is an observer/controller for the existing GitFlow schema-1 owner. Core QueueRunner source moved into tests/Legacy for historical regressions; that type is absent from the production Core assembly. Desktop native queue/agent-dispatch/manual-integration handlers and UI were removed. Application construction, refresh and exit never create/open/migrate native SQLite or construct a runner/executor. The existing backend alone owns queue ordering, service locks, shared lease, validation, recovery and publication.

ExistingWorkQueue remains the bounded nonexecuting observation API, including exact-object control-lineage pages. ExistingQueueControl.ReviewAsync/ExecuteAsync invoke a verified immutable recorded deployment via an embedded isolated-Python bridge. Actions are exact-source submit, request-stop, resume-service and start-service. No configure/upgrade/process-once/force/retry/takeover path exists. Review binds raw configuration, complete module family, manifest, workspace marker, interpreter and committed source. One-shot dispatch revalidates those bytes and holds read leases during short dispatch. A service is deliberately outside the desktop kill-on-close job; its existing lifetime/locks remain authoritative. Controller interruption retains possible effects and never retries. Provider-enabled submit/start needs explicit named-account/content/usage confirmation; account/entitlement verification is not invented.

NativeQueueArchive reads stable copied database/journal sets and opens only the copy through SQLite read-only/query-only. Original native tasks, attempts, operations, processes, results, events, approvals and review records are preserved without changing their states or fabricating success. Unknown/hot/unreadable/future snapshots remain unavailable, not auto-recovered. Existing Git control refs, original task IDs, attempts, receipt/artifact bytes and history are never imported or rewritten by discovery/archive. Actual approved owner actions retain their own supported state transitions.

This is a pre-1.0 breaking application/API change. Historical M2–M5 tests/contracts are retained, but their removed native scheduler/manual integration UI is not current behavior. Existing owner policy can automatically integrate/publish; the app displays that consequence and never claims native manual-review equivalence. No live migration is required for existing requests. Pending former-native tasks stay preserved, unexecuted, until explicitly reconciled.

## Source, commands and artifacts

Source: C:/gf-gitflow-m5/Tools/GitFlow, codex/gitflow-milestone5, uncommitted/unpublished. Authoritative local Commandments remains 0.75.0 / 069aebbfa71af45778080c1f39482765532e386d, freshness unknown; unchanged applicable owners reused. Changes affect only the standalone tool, its owning docs/build/test artifacts. Generic Commandments, published package/catalogue pins, Unity adapter, game repositories and live runner files remain unchanged. Prior 0.5.2 source is preserved in artifacts/0.5.2/source-before-unification.zip; prior delivered artifacts are immutable.

```powershell
Set-Location 'C:/gf-gitflow-m5/Tools/GitFlow'
dotnet build GitFlow.slnx -c Release --no-restore -warnaserror
# Source bundle is read/copied; execution is only in newly generated disposable owners.
./artifacts/0.6.0/verification-win-x64/GitFlow.Acceptance.exe --verify-existing-publisher 'C:/Python314/python.exe' 'C:/mgip/Runner/dbd0793b89e946868709efb5948c8834'
./artifacts/0.6.0/verification-win-x64/GitFlow.Acceptance.exe --only='Existing queue'
./artifacts/0.6.0/verification-win-x64/GitFlow.Acceptance.exe --only=Nonvisual
& './artifacts/0.6.0/win-x64/GeurtsGameForge.GitFlow.exe' --select-project 'C:/Dev/MerchantsGambit'
```

The last launch command reuses normal per-user desktop settings; close the old window first. Development startup verification uses a fresh disposable data folder. Build-Installer.ps1 and Package-Release.ps1 retain immutable versioned payloads. Full build/publish command is Build.ps1 -Publish -Only 'Existing queue' -InstallerCompiler 'C:/gf-buildtools/Inno7.1.1/ISCC.exe'; it refuses existing release archives. All product/verification folders are self-contained win-x64. Installed Git and Python remain external capabilities. No Unity or provider login is required for ordinary observation or fixture controls.

Artifacts: artifacts/0.6.0/win-x64/GeurtsGameForge.GitFlow.exe, artifacts/0.6.0/verification-win-x64/GitFlow.Acceptance.exe, artifacts/GeurtsGameForge-GitFlow-0.6.0-win-x64.zip, artifacts/GeurtsGameForge-GitFlow-0.6.0-verification-win-x64.zip, artifacts/GeurtsGameForge-GitFlow-0.6.0-Setup-win-x64.exe, artifacts/GeurtsGameForge-GitFlow-0.6.0-UnityAdapter-source.zip and artifacts/SHA256SUMS-0.6.0.txt. Installer/desktop are unsigned; the unchanged adapter package stays 0.5.0.

## Verification and remaining boundaries

Evidence/QueueUnification-0.6.0.json records actual results/artifact hashes. Official backend tests copy the complete existing module family into disposable storage, configure a short synthetic workspace and local bare server, then verify real submission/idempotency, graceful stop/resume, independent background start, duplicate-service lock refusal, stale configuration/module rejection, exact old receipt/config preservation and former native queue history. Desktop tests verify no native runtime type/database, current controls, discovery/filtering/history, archive behavior and repository switching without rendering. No active task is inferred stopped from PID/status alone.

Installer lifecycle tests remain NOT RUN at user request. No live runner start/stop, production activation, live migration, game mutation, provider request, implementation commit/push/merge or release publication was performed. Live HTTPS credential/helper flow and GUI validation subprocesses are outside the fixture evidence. Native archive pending work is not automatically translated into change-submission requests. Existing publisher configuration/required tools may still block its normal processing; the app does not bypass that owner. Prior real-provider/sandbox verification evidence remains historical; standalone diagnostics do not certify the existing publisher's provider account or execution isolation.

Confirmed submission refreshes the configured remote immediately, so its acknowledged request appears without relying on stale tracking refs. Earlier undelivered 0.6.0 packaging/startup evidence is retained under artifacts/0.6.0/pre-final. One concurrent native startup timed out at Git version inspection; the unchanged-payload isolated retry passed the same deadline. No timeout was widened or live process stopped.
