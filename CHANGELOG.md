# Changelog

## 0.8.1 — 2026-11-15 — Date-sorted task history

All tasks and history now sorts by submitted/Added date, newest first, before filtering results are paged. Undated entries appear last; equal dates use stable identifier/control ordering. Status filters and refresh retain the order. Waiting/admission order and stored task/history records are unchanged. Public distribution and source privacy boundaries remain in effect.

## 0.8.0 — 2026-11-15 — Anonymous downloads and updates; private source retained

Moved the runtime update feed to the separate public Downloads repository and removed Git credential lookup/authorization from the updater. Added binary-only public packaging, source/symbol/tool exclusions, publication destination/tree/asset guards and a private transition release for 0.7.x clients. Source stays private; public automatic source archives contain download documentation only. Existing install/restart guards, queue ownership and saved data are unchanged. Installer lifecycle tests remain skipped.

## 0.7.1 — 2026-11-15 — Correct queue warnings and installer documentation

Separated routine queue scope/empty-observation notes from actionable findings. The yellow notice is hidden when no real finding exists; malformed/unreadable metadata and failed refreshes remain visible, and resolved warnings clear. Added a prominent README installer download, Windows/Git/private-access prerequisites and installation/update steps for other users. Installer stays in private GitHub Releases, outside source history. Existing queue ownership, history, provider policy and updater execution are unchanged.

## 0.7.0 — 2026-11-15 — Private standalone repository and in-app updates

Forked the verified 0.6.2 application source into Geurtsy/GeurtsGameForgeStandaloneGitFlow, preserving the original checkout and runtime data. Added explicit authenticated private release checks, exact installer SHA-256/size verification, credential-free download redirects, detached normal-close/install/restart handoff, startup-confirmed receipts and guarded private release publishing. No native scheduler, queue control changes, startup updater or provider usage. Installer lifecycle tests remain skipped. See Docs/ApplicationUpdates.md and Release/Validation-0.7.0.json; remote receipt records private release publication separately from consumer installation.

## 0.6.2 — 2026-11-15 — Clearer Work Queue interface, unpublished

Prioritized current work, named checks and waiting tasks. Collapsed history, controls, support details and the activity log; replaced primary technical reports/status labels with plain-language summaries. Exact evidence and guarded control reviews remain accessible. Queue ownership, backend controls and stored history are unchanged. See Docs/QueueInterface.md and Evidence/QueueInterface-0.6.2.json. Installer lifecycle remains skipped.

## 0.6.1 — 2026-11-15 — Publisher/processor and waiting visibility, unpublished

Added independent readable publisher/processor phase, PID lifetime/children and exact validation evidence; separated active work and ordered waiting entries from cached history. Added explicit freshness/unavailable reporting and optional read-only 15-second refresh scoped to the queue view. No backend code/controls, live tasks/history or native archive changed. See Docs/QueueStatus.md and Evidence/QueueStatus-0.6.1.json. Installer lifecycle remains skipped.

## 0.6.0 — 2026-11-13 — Existing publisher controller, unpublished

Removed the separate native desktop scheduler and native agent/manual-integration workflow. The existing repository queue is now authoritative for task submission and service control. Added reviewed one-shot official-owner submit/graceful stop/resume/start, exact module/config/source guards, explicit provider-policy usage disclosure and independent service lifetime. Preserved original native SQLite as a read-only paged history archive, with no startup schema writes. Historical scheduler code is test-only and absent from production Core. Existing task IDs/attempts/receipts/configuration remain in place. Fixture-only verification and installer-test waiver are recorded in Docs/QueueUnification.md and Evidence/QueueUnification-0.6.0.json. No live runner or implementation publication was changed.

## 0.5.2 — 2026-11-13 — Existing Work Queue discovery correction, unpublished

Connected the desktop to existing GitFlow schema-1 queue refs and publisher metadata in the selected repository's common Git directory. Added automatic local discovery, explicit remote observation into disposable bare storage, all-state search/filter/pages, exact-control details and distinct native queue ownership. Unsupported records, divergent cached controls, missing publisher status and unknown freshness remain visible. No live migration, owner acquisition, runner execution or production queue activation occurs. Focused fixtures cover source/server preservation and linked worktrees; actual Merchant's Gambit inspection was local/read-only. See Docs/ExistingWorkQueue.md and Evidence/ExistingQueue-0.5.2.json. Installer lifecycle remains skipped.

## 0.5.1 — 2026-11-13 — Milestone 5 completion candidate, unpublished

Completed shared native validation policy/command/environment/cancellation services, full independent receipt issuance/invalidation and real passing/failing validation verification. Pinned official Codex 0.168.0 with MXC after strict native command boundaries passed; restored required nonsecret SystemDrive, removed unsupported native output caps, and enforced fresh-run environment inside the sandbox while preserving literal argv. Added model-specific native qualification and actual advertised model-tool/network/image-reader tests. Model account/usage remains unapproved; listed-model tooling compatibility is unresolved and stays blocked.

Added explicit reviewer/session/source-selection timestamps, invalidated superseded candidate evidence and cleared prior green projections atomically. Added versioned publish directories preserving 0.5.0 artifacts, updated protocol snapshots and MXC status UI/Help. Installer lifecycle remains skipped at user request. No production/legacy/live-migration/game mutation or source publication occurred. See Docs/Milestone5.md and Evidence/Milestone5Completion-0.5.1.json.

## 0.5.0 — 2026-11-13 — Milestone 5 release checkpoint, unpublished

Added immutable source/candidate/policy/report/manual/publication/integration identities, explicit reviewed source selection, real history-preserving candidate worktrees, structured validation, exact expected-old local bare ref integration and observation-only crash recovery through the existing queue owner. Added revision-bound review controls and Help, schema-4 backup migration, passive optional Unity Git package, installation quiescence guards and compiled per-user installer/uninstaller support. Normal GitFlow stays Unity-independent. No automatic task commits, production activation, live migration, implementation push/merge or public release occurred.

Native generic/Unity execution remains fail-closed pending validation-specific containment qualification; the inherited M4 network/read-policy incompatibility remains unresolved. Hosted protection/CAS and LFS upload routes are unsupported. Installer lifecycle tests were explicitly waived by the user and were not run. See Docs/Milestone5.md and Evidence/Milestone5Results.json for actual evidence and release limits.

## 0.4.1 — 2026-11-13 — Milestone 4 completion candidate, unpublished

Completed same-attempt M2 preparation/recovery under one explicit lease, same-task retained continuation and owned thread resume, per-task model/reasoning overrides, durable workspace reservations, cross-process profile ownership, exact profile upgrade and effective extension audit. Fixed TOML path overrides and actual local-tool selection. Added multiplexed decisions/delivery/item outcomes, measured token usage, public command output, bounded turns, truthful interrupt reconciliation and retained/new-byte inspection. Added real native command/apply_patch verification and an explicitly approved one-turn smoke harness; no bypass or paid request was added to normal startup.

Both user-approved official elevated setups succeeded. Pinned 0.149.1 native file/read/junction checks passed but tool loopback networking escaped the disabled policy. User-approved side-by-side 0.168.0 requires root reads and is incompatible with the strict policy; it remains evaluation-only. Real execution stays blocked and no real sign-in/model usage occurred. Current evidence/HUMAN STEPS are in Docs/Milestone4.md; 0.4.0 artifacts/evidence and its historical report are preserved. No production queues, live migration, legacy changes, commit/push/merge, installer or Milestone 5 work.

## 0.4.0 — 2026-11-13 — blocked Milestone 4 candidate, unpublished

Added a pinned official Codex App Server stdio boundary, bounded RPC, explicit dedicated-profile authentication/model controls, exact task/account/model/policy/usage consent, durable provider/approval/input records, a single-turn executor candidate under existing queue gates, cancellation/job-stop proof, owned-history recovery and independent real-file/index/ref inspection. Native SQLite schema 3 includes backup-gated 1/2 upgrades. Added synthetic protocol/worker-crash tests, installed non-inference discovery, native controls and a synthetic smoke fixture/checker.

Real execution remains disabled: Windows sandbox reports updateRequired; actual native command/file-edit/read/network/extension boundaries are unqualified. No real usage approval was given and no model turn/login/account change was run. In-attempt preparation/dirty-work reuse and comprehensive transcript/resume support remain limitations. Milestone 4 is not complete; see Docs/Milestone4.md and Evidence/Milestone4Conditions.json. No production/legacy/live-migration/push/merge/installer actions occurred.

## 0.3.0 — 2026-11-13 — local Milestone 3 checkpoint, unpublished

Added versioned SQLite tasks, revision-bound dependency validation, immutable attempts/history, transactional single-task claims, persistent pause, shared runner/global mutation ownership, two fixed built-ins, process-job containment, cancellation and actual-Git restart reconciliation. Added queue controls/history/export, migration preview for copied schema-1 Git-backed requests and disposable import/backup/restore rehearsal. No arbitrary shell, agent, validation/integration, live cutover or production queue activation. Pinned Microsoft.Data.Sqlite 10.0.15 and SQLitePCLRaw 3.0.5/native SQLite 3.53.4. Settings and operation-journal schemas stay compatible. See Docs/Milestone3.md for evidence and incomplete qualification.

## 0.2.0 — 2026-11-13 — local checkpoint, unpublished

Added bounded text diffs, paged selections, literal whole-file stage/unstage including unborn repositories, reviewed-index commits with identity/hook/signing/protected-branch checks, branches/switching, linked worktree creation/adoption, configuration trust, canonical cross-instance coordination and durable intent/result reconciliation. Added installed-client LFS plans, verified cache reuse, narrowly approved downloads, separate checkout verification and failure/corruption handling. Extended desktop controls, offline Help, native startup metrics and disposable tests. Read-only inspection now prevents clean-filter execution and recognises standard LFS content without helpers. Dependencies/settings schema are unchanged.

No queue/agent activation, migration, production mutation/download, push/merge/publication, workflow edit or installer. Required closed-Unity qualification and manual native interaction limits remain explicit in Docs/Milestone2.md.

## 0.1.0 — 2026-11-12

Initial standalone desktop foundation using .NET 10 and Avalonia 12.1.6. Added repository registration/selection, real local status, read-only changes/branches/worktrees, settings and appearance, persistent searchable/filterable/exportable diagnostics, hidden bounded Git subprocesses, cancellation, atomic settings with backup, preservation-mode failures, offline Help, a self-contained Windows build, and eight nonvisual acceptance scenarios.

Audited existing GitFlow 0.6.1 queue/persistence/lease infrastructure. Existing queue runners, Unity packages, live Editors and unrelated edits are preserved. This is a Milestone 1 prerelease, not full GitFlow delivery. Writes, queue orchestration, Codex execution, GitHub merge approval, LFS transfers, Unity integration and installer/uninstaller remain assigned to later milestones. See Docs/Validation.md for exact evidence and unverified qualification.
