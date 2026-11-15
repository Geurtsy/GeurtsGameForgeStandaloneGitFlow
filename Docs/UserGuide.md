# GitFlow 0.8.1 — operational contract

## Work Queue

Select the existing game repository or any linked worktree. Work Queue automatically reads its common Git directory. Search/filter all reported states, page records, select request details and read control history. All tasks and history sorts by SubmittedAt/Added date newest first before pagination, with unknown dates last and deterministic identity/control ties. Status filtering and refresh retain this order; waiting/dispatch order is unchanged. Local cached refs have unknown remote freshness; Refresh queue explicitly obtains a dated advertisement in disposable bare observation storage. History is paged from available local objects; shallow observations do not prove complete remote history. Original refs/history/artifacts remain with the owner.

Routine queue scope notes remain in technical details and do not trigger the yellow warning. Actual unreadable metadata, malformed records, divergent identities and refresh failures still show attention messages. Empty cached observations retain their unknown online freshness.

## Publisher, processor and queued work

Happening now shows the recorded task title and phase in everyday language, plus named checks and their reported outcomes. Waiting shows queued tasks independently of history filters. All tasks and history, Task details, Manage the queue and Troubleshooting are collapsed by default. Technical identities, exact evidence, process metadata and the underlying publisher/processor reports remain in Task details or Troubleshooting > Technical status. Activity log is also collapsed; expanding it restores the saved height. See [interface contract](QueueInterface.md).

Use Refresh queue for current advertised requests. The optional refresh checkbox in Troubleshooting reads every 15 seconds while this view is open, skips busy user operations and stops on view change/exit. It is off by default and never calls publisher controls or dispatches work. Publisher/processor metadata remains independently readable if remote inspection fails; queued rows retain their timestamp and unavailable-refresh warning. History filters do not hide current work/waiting entries. Waiting records are ordered by submission timestamp/ID where known; dependencies/owner blockers can still prevent admission. See [status contract](QueueStatus.md).

## Existing publisher controls

Installed Python 3.11 or newer is required for controls only; an existing python.exe is discovered from PATH, or enter its absolute path under Troubleshooting > Worker setup. The app validates the recorded schema-1 deployment, every GitFlow module hash, complete deployment manifest, workspace ownership marker, remote and exact metadata. A legacy/missing/tampered deployment is blocked with its original configuration preserved; no configure, upgrade or takeover is automatic.

Open Manage the queue, choose one action, read its plain-language summary and Full action details and result, then explicitly confirm once:

- Submit: provide title, summary/validation evidence, patch/minor/major scope and existing dependency IDs. It publishes the exact reviewed committed HEAD under request_<SHA> through the existing backend. Dirty/untracked files are excluded. No staging/commit/main merge occurs in the adapter. An already-running publisher may immediately process the request.
- Graceful stop: writes the owner's durable stop request. Its current owned work may finish and publish; the acknowledgement is not stopped-owner proof or immediate cancellation.
- Resume: asks the owner to clear a stopped marker under its native service/processor locks. It does not start the service or retry blocked tasks.
- Start: explicitly launches only the preserved configured publisher. The existing service lock/shared lease owns admission, processing and publication. A duplicate contender is refused by that owner. Launch acknowledgement/PID is not health/ownership proof. Refresh actual queue status and inspect retained controller evidence on failure. Closing this app never stops the service.

Start and submission retain the existing automatic validation/repair/publication policy, rather than the retired native scheduler's manual pipeline. For provider-enabled policy, the review displays primary model/reasoning/window and binds the entire policy by configuration identity. Name the actual configured account/workspace and separately confirm repository content/usage. Credentials remain with the publisher; entitlement, current account and costs are not independently verified by this controller. Existing fallback policy is retained. Do not treat this as real-provider smoke approval.

Reviews are invalidated by edited inputs/repository selection; execution rechecks hashes and exact source, guards loaded files and records a one-shot dispatch intent. Cancellation/timeout can leave completed effects. Inspect the same request/control evidence before any new action; there is no controller retry. Unsupported instant cancel, arbitrary retry, model-policy edits, takeover and migrations remain unavailable. Do not manually edit JSON to make an action eligible.

## Former native history

Open Older desktop tasks (view only), then Load older tasks. Original database and all journals/sidecars are byte-preserved. The reader copies/hash-checks stable files before opening only the copy with SQLite. Task pages and per-table history pages retain pending/active states as recorded. Reading never cancels, executes, imports or upgrades old records. Changed/corrupt/future archives remain unavailable with their original files intact. Pending native work needs an explicit owner-approved mapping/recovery; none is inferred here.

## Git, diagnostics and installation

Normal repository inspection, Changes, branch/worktree, LFS review/trust and diagnostic controls retain their existing guards. Existing publisher reservations still prevent unsafe standalone Git writes. Standalone Codex account diagnostics use their separate dedicated profile; they do not configure or execute the publisher. Older diagnostic choices can be read from the native archive and explicitly saved to desktop settings. No authentication or model request starts automatically.

Close the old app before launching/upgrading this build with the same data directory. State stays outside installation. Installer/uninstaller retain the owned-payload manifest and quiescence guards and never remove projects, queues, caches, credentials or history. Installer lifecycle tests remain skipped, not passed. Updates read the public Downloads repository anonymously; no GitHub account or saved Git credential is required. Existing 0.7.x installations can use the private transition release or manually install public Setup 0.8.1 once. Updates require Settings > App updates > Check for updates, then Update and restart. No startup update checks, default service activation or Windows startup registration are added. See [update contract](ApplicationUpdates.md).

See [Queue unification checkpoint](QueueUnification.md) for exact builds, commands, evidence and remaining limits. The older Milestone5.md describes its historical 0.5.1 checkpoint; its native scheduler/manual review UI is retired in 0.6.0.
