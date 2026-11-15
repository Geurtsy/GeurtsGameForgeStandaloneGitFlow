# Milestone 4 checkpoint — 0.4.0, local and unpublished

**Checkpoint status: BLOCKED for real agent execution. This is an implementation candidate, not accepted end-to-end Milestone 4.** The installed official executable reports `windowsSandbox/readiness: updateRequired`. Native command, native file-edit, deny-read and tool-network boundaries have not been qualified. The production adapter deliberately has no setting that enables unqualified execution. Real-provider smoke is NOT RUN: no explicit account/model/data/usage approval has been given. Deterministic fixture results must never be presented as real Codex execution.

Source: `C:/gf-gitflow-m4`, branch `codex/gitflow-milestone4`, based on the preserved Milestone 3 source copied from `C:/gf-gitflow-m3`. Changes are uncommitted. The original Game Forge checkout and M1–M3 worktrees were preserved. No production queue, live migration, legacy runner, installer, updater, automatic agent commit, push or merge was activated.

## Foundation and authority

All 41 Milestone 3 checkpoint input hashes matched before implementation. Its Release build and ten focused M3 groups passed again; logs are in `C:/gf-gitflow-m3/Tools/GitFlow/artifacts/m4-readiness-build.log` and `m4-readiness-tests.log`; fixtures `C:/Users/david_3oqzree/AppData/Local/Temp/gitflow-06693607b8`.

Applied the repository AGENTS route and the selected authoritative Commandments checkout at `C:/Users/david_3oqzree/Documents/GitHub/GeurtsGameForge/.local/gitflow-commandments-reference`, commit `069aebbfa71af45778080c1f39482765532e386d`, version 0.75.0. Selected Documentation Maintenance 1.0.1, Technical 0.21.0, Code 0.3.0, Authoring 0.1.4, Automation 0.15.0, AI Agent Setup 3.2.0, Naming 0.2.0 and Folder Structure 0.17.1. No managed reference content or Unity package version was changed. This tool is separately versioned; portable build, assembly metadata, Help and changelog use 0.4.0.

## Adapter contract and local discovery

The sole production provider is official Codex App Server over a child-owned stdio JSON-line connection. No terminal scraping, exec inference fallback, web-session token extraction, daemon attach, automatic CLI install/update or alternate provider exists. Selected executable:

`C:/Users/david_3oqzree/AppData/Local/Programs/OpenAI/Codex/bin/codex.exe`

- Tool: `codex-cli 0.149.1`; adapter contract 1.0.0.
- Executable SHA256: `A395030B56B126F608F2403036DDDB654A9C063213E9C2B5F85D954CF490EBE6`.
- Experimental v2 schema SHA256: `6F76CCE25156D405F1DA54F205751E38F7B9EB42246AC0742B9958DD60275350`.
- Stable v2 schema SHA256: `9B3DE71A5A2FFC980B792A18AA8F8DEC3F85F48829560222A0264FE494B679A9`.

`Protocol/Contract.json`, generated stable/experimental JSON schemas and `features.txt` retain discovery evidence. Commands used: `--version`, `app-server --help`, `sandbox --help`, `features list`, `app-server generate-json-schema --out Protocol/schema`, and the same generator with `--experimental --out Protocol/experimental`. Normal runtime starts `app-server --listen stdio:// --strict-config`. Version/binary drift blocks the adapter until deliberate requalification. The beta opt-in is required for named permission profiles and runtime workspace roots; unrelated experimental features are not enabled.

Official references checked against the installed schema: [App Server](https://learn.chatgpt.com/docs/app-server), [authentication](https://learn.chatgpt.com/docs/auth), [Windows sandbox](https://learn.chatgpt.com/docs/windows/windows-sandbox), [permissions](https://learn.chatgpt.com/docs/permissions), and [approval/security](https://learn.chatgpt.com/docs/agent-approvals-security). Public documentation can describe later CLIs: this executable even rejects the still-schema-listed `untrusted` policy, so the adapter uses verified `on-request`. Newer Windows sandbox guidance is not evidence of support in 0.149.1.

| Capability | Current implementation / evidence |
|---|---|
| initialize / initialized | Real installed handshake and synthetic pipe tests |
| account/read | Explicit, `refreshToken:false`; real fresh profile returned signed out |
| model/list | Actual paginated catalogue; unavailable saved choice retained; no inference entitlement probe |
| login/start, login/cancel, logout | User-initiated dedicated-profile device flow; no actual account changes tested |
| configRequirements/read, Windows readiness | Actual local metadata calls; readiness `updateRequired` |
| thread/start / turn/start / interrupt | Versioned request surface and durable lifecycle tested with synthetic App Server helpers; real turn NOT RUN |
| thread/read | Only a native attempt's saved owned thread/turn IDs; no unrelated session search or replay |
| thread/resume | Not enabled; explicit owned-history inspection is used for recovery |
| native permission profile | Candidate minimal-read/task-write/protected-read/network-off policy; Windows enforcement NOT QUALIFIED |
| approvals / questions | Durable one-use in-scope file decisions; escalation commands cannot be accepted; questions require explicit separate answers |
| native command / patch enforcement | BLOCKED pending sandbox update and actual route qualification; no nominal pass based on JSON policy |

## Authentication and settings Help

Normal GitFlow needs neither Codex nor Unity. Opening Settings, opening a project, saving settings, starting the app or resuming the queue never authenticates or grants a model turn. Set an absolute installed `codex.exe` path, press **Check status / models**, select an exact returned model/reasoning value, then explicitly save. Saving pauses dispatch. Catalogue presence is not an entitlement guarantee. Unsupported API-key/unknown account identities remain blocked; this candidate supports provider-managed ChatGPT identity only. Workspace identity remains explicitly Unknown because this contract does not expose an authoritative workspace ID.

Codex owns credentials in `<data-directory>/CodexProfile`. GitFlow never reads, copies, parses, hashes, exports or writes credential contents. The child has an explicit dedicated `CODEX_HOME` and file-backed provider credential store; the user's other Codex profile is not reused. The child environment is constructed from Windows runtime/tool-path variables, without inherited OpenAI/API tokens or proxy credentials. GitFlow writes only its dedicated nonsecret profile configuration and refuses unexpected edits/extensions instead of overwriting them. External managed configuration and repository-local extension discovery still require native qualification before execution can be enabled.

Sign-in/out requires a current confirmation that the dedicated profile is affected. Sign-in shows the provider's verified official HTTPS device URL and one-time code only in ephemeral native UI; users open the URL themselves. Closing/cancelling requests cancellation for that issued login ID. No tokens, codes or raw auth responses enter queue/history/export. The profile is interlocked during execution and human waits. Synthetic login cancellation, profile interlocking and confirmation guards are tested; actual cancelled-login/shared-store behavior remains NOT RUN. No real sign-in/out was performed here.

## Task scope and execution

Reuse the existing M3 queue, SQLite transaction/owner generation, per-user runner lock, shared global/repository mutation gate, M2 Git/trust/worktree operations and M3 Windows named job containment. There is no second scheduler or arbitrary task shell runner. Existing tasks lack agent consent and remain blocked even after adapter configuration or queue resume.

The candidate currently accepts an **already prepared, clean, separately registered `codex/` task worktree** of the bound source repository. It verifies the saved local base, real common Git directory, branch, actual file bytes, index and refs. Existing work and unfinished results are preserved. In-attempt worktree creation and adoption of dirty unfinished work are not enabled; prepare/review through existing M2/M3 controls first. This is a remaining contract limitation, not a claimed implementation of the full preparation/reuse matrix.

Exact task consent captures task ID/revision, canonical source/workspace, base commit, writable directory, protected paths, instruction references/hashes, account reference, model/reasoning, tool/schema hashes, policy hash, real baseline, approval time and explicit usage consent. Task amendments/retries invalidate consent. Each attempt freezes instructions/acceptance/dependencies/preferences and owner/generation; provider records add connection/thread/turn IDs. Missing/mismatched/stale prerequisites block before dispatch.

Candidate permission profiles grant minimal runtime reads, explicit workspace/source reads, and writes only to the reviewed task directory. Git metadata and additional reviewed framework/cache paths remain read-only; queue, provider profile and coordinator paths are denied to tools. Tool network is disabled. These are candidate permission rules, not a claim that native Windows read isolation has been demonstrated. Provider service traffic is distinct from tool network. No unrestricted or unelevated fallback is offered. Required native shell, patch, link/junction, protected sibling/framework/cache/queue, deny-read and subprocess-network tests remain blocked. Hooks/plugins/apps/memory/search/skill-install/multi-agent/auto-review surfaces are disabled where supported by this pin; comprehensive effective-extension inspection remains part of the blocked qualification work.

Once qualified, a single admitted turn would hold the shared mutation gate throughout execution and human waits. Connection/account/model/profile/cwd/roots are checked; thread-send and turn-send intent are committed before requests. No automatic retry/follow-up, staging, commit, integration, downloads or sub-agent orchestration is implemented. A completed implementation ends **AWAITING_REVIEW**. Validation/integration stay **Not run** and downstream implementation success dependencies remain unsatisfied.

## Approval, input and output boundaries

Approval envelopes bind native attempt/owner/generation, connection, thread, turn, item, exact request ID/fingerprint and consent policy. They are durable before display and decisions are durable before RPC reply. Only a correlated file-change item with explicit in-scope paths can be accepted once. Broad roots, command escalation, unknown requests and unsupported scopes cannot be granted. Session grants, executable-policy amendments, sticky rules and automatic reviewers are not implemented. Duplicate, cancelled, changed-identity and stale connection decisions are refused.

User questions are separate: enter explicit JSON mapping each supplied question ID to an array of answers. Every question must be answered; defaults are not invented. Credential-like answers are refused. Pending state is invalidated on connection loss. Unknown safety events trigger denial and controlled interruption. The reader continues correlating RPC during human waits; changed safety/account/terminal state invalidates the wait.

Inbound protocol frames are bounded to 256 KiB (outbound JSON to 1 MiB characters), event channel to 64 frames and outstanding RPCs to 64. Malformed/oversized/overflow failures preserve uncertainty rather than dropping critical events. UTF8 split framing, response correlation and unknown IDs are tested through real child pipes. Raw stderr/private reasoning/raw legacy events are withheld. Public tool lifecycle metadata is shown as it arrives; public message text is buffered until complete and redacted together to prevent split-token leakage. It is displayed as plain text. Public activity is capped at 1,000 records per attempt/16,000 characters each; the desktop reads 100 recent records. Essential lifecycle/decision records are retained separately. Full streamed command-output/transcript retention is intentionally unavailable and is not claimed as complete M4 transcript support.

## Cancellation, recovery and inspection

Cancellation persists first, targets the exact known turn with `turn/interrupt`, then closes/proves the entire owned Windows job stopped. An interrupt acknowledgement alone never releases capacity. No process-name killing, PID-only takeover, broad descendant kill or rollback exists. Stop proof is reused from M3 kernel jobs/session identity. Cancellation while waiting invalidates pending decisions. A terminal observation followed by a late cancel is labelled rather than rewritten as rollback.

Intent before `turn/start` and a lost response can leave real changes without a known turn ID. Such cases retain the active recovery barrier; restart/Resume never resends. Recovery first proves recorded jobs stopped, invalidates approvals, and reads only an exact persisted owned thread if its outcome is still unknown. Missing/ambiguous history stays blocked. Known failed/interrupted outcomes preserve partial work and require deliberate new consent before a retry. There is no automatic paid fallback or history search.

Result inspection reads real task worktree files (including ignored/untracked), branch/HEAD, index and refs. The bounded baseline supports at most 20,000 filesystem entries/256 MiB; oversized worktrees block with an actionable scope message. Unexpected scope/metadata changes retain a barrier. Results carry hashes and file statuses, not a fabricated success from the agent narrative. **Inspect actual resulting changes** recomputes current state, labels stale results and provides actual bounded text diffs (20 files/12,000 characters per file); no source diff enters ordinary diagnostics. Native scope enforcement is still indispensable because observation afterward does not prevent a write.

## Store changes and compatibility

Native SQLite schema **3** adds `agent_runs`, `agent_approvals`, append-only `agent_events`, nonsecret Codex settings and optional task consent. Settings JSON and operation-journal schemas remain 1. SQLite/NuGet dependencies are unchanged. Schema 1/2 upgrades require exclusive schema/runner ownership, no active/shared recovery barrier, and a verified consistent SQLite backup retained as `queue.sqlite3.schemaN_<id>.backup`. No live database was opened/upgraded here; only disposable fixtures were migrated. Startup hold remains mandatory. Backups and damaged/newer-store protections are inherited from M3 and regression-tested.

## Build, launch and test commands

Recorded verification: the full 36-group regression run passed at `C:/Users/david_3oqzree/AppData/Local/Temp/gitflow-7b7ff72da0`. After scoped fixes, all eight M4 groups passed at `C:/Users/david_3oqzree/AppData/Local/Temp/gitflow-d545702ef7`, and the final native-control/service workflow passed at `C:/Users/david_3oqzree/AppData/Local/Temp/gitflow-28b9bd6607`. The builds had zero warnings/errors. A final post-turn configuration/hook check was then added and its successful-completion and protected-configuration scopes were rerun: 1/1 at C:/Users/david_3oqzree/AppData/Local/Temp/gitflow-1be2ad4da3 and 1/1 at C:/Users/david_3oqzree/AppData/Local/Temp/gitflow-2bdc9d321d. A final approval-destination check also passed 1/1 at C:/Users/david_3oqzree/AppData/Local/Temp/gitflow-3247d28909, including renames into protected metadata. The final publish includes these guards and interface XML comments. No unrelated regression suite was repeated after success.

The actual portable Windows build passed hidden native startup with fresh state (0 repositories, 0 tasks) and persisted fixture state (2 repositories, 3 tasks). M2–M4 controls loaded; queue startup hold stayed true; Codex remained Not checked; no Unity assembly loaded. These were nonvisual checks, with 4 Unity Editors and 5 Hub processes present during the native checks. The required closed-Unity/Hub qualification therefore remains BLOCKED. Final fresh/registered initialization measured 256/1302 ms; 500 ms hidden startup samples used 203.125/296.875 ms CPU and 130891776/183934976 working-set bytes. These startup samples are not normal foreground-idle or production performance qualifications. The delivery build was rechecked after the approval guard: actual hidden native startup passed again with Codex Not checked, queue held and no Unity assembly; see Evidence/NativeDeliveryStartup-0.4.0.json.

The smoke checker was separately tested against an untouched fixture (correctly rejected) and an exact synthetic edit made by the harness operator (accepted with unchanged HEAD/index/refs). Fixture: `C:/Users/david_3oqzree/AppData/Local/Temp/gf-m4-smoke-harness-c6c707d5`. This establishes checker behavior only, not real-provider execution.

Working directory: `C:/gf-gitflow-m4/Tools/GitFlow`.

```powershell
dotnet restore GitFlow.slnx --locked-mode
dotnet build GitFlow.slnx -c Release --no-restore -warnaserror
./tests/bin/Release/net10.0/GitFlow.Acceptance.exe
dotnet publish src/Desktop/GitFlow.Desktop.csproj -c Release -r win-x64 --self-contained true -o artifacts/win-x64 -warnaserror
./Test-NativeStartup.ps1 -ReportName native-startup-m4.json
./artifacts/win-x64/GeurtsGameForge.GitFlow.exe --data-directory C:/gf-gitflow-m4-data
```

Portable executable: `C:/gf-gitflow-m4/Tools/GitFlow/artifacts/win-x64/GeurtsGameForge.GitFlow.exe`.

Portable archive: `C:/gf-gitflow-m4/Tools/GitFlow/artifacts/GeurtsGameForge-GitFlow-0.4.0-win-x64.zip`. Keep the complete extracted folder together; the Windows x64 runtime is bundled, the build is unsigned. No installer/service/updater is included. `Build.ps1 -Publish` runs the locked build and acceptance suite then publishes without overwriting an existing archive.

Final test outcomes, source hashes, commands, fixture paths, native startup metrics, artifact hashes and outstanding matrix statuses are recorded in `Evidence/Milestone4Results.json`, `Evidence/Milestone4Inputs.json`, `Evidence/Milestone4Delta.json`, and `Evidence/Milestone4Conditions.json`. This document deliberately distinguishes automated acceptance from native/provider qualification.

## HUMAN STEPS and smoke harness

1. Preserve existing Unity/Hub and Codex sessions. On an appropriate test Windows host, deliberately provision/update the **official provider sandbox** following its version-matching instructions. This implementation did not elevate, create OS sandbox users or alter firewall/ACL policy. `updateRequired` must be resolved by an authorized human.
2. A developer must qualify the **actual installed command AND native file-edit routes**, protected siblings/framework/common Git metadata/queue/cache/profile, link/junction escape, effective extension/reviewer settings, inherited credentials, deny-read if claimed, and subprocess tool network. The current production code intentionally has no user override. A sandbox `ready` label alone is insufficient; code/policy changes and fresh tests may be required before enabling turns. This is unresolved implementation/qualification work.
3. Prepare a disposable synthetic fixture, without provider use:

   ```powershell
   ./Smoke/Test-CodexSmoke.ps1 -Mode Prepare -FixtureRoot "$env:TEMP/gf-m4-smoke-01"
   ```

   The harness refuses existing paths and repositories, creates only a TEMP fixture/base commit and `codex/m4-smoke` task worktree, and writes a non-approved usage-consent template. It never logs in, activates a queue or submits a turn. Baseline setup commits belong only to test data; agent commits remain forbidden.
4. **Only after step 2**, obtain explicit approval identifying the provider account reference/profile, exact available model/reasoning, synthetic worktree/data, one bounded turn and its account usage. No such approval was received in this task. Use provider-managed sign-in in the separate smoke data directory if deliberately authorized; GitFlow does not copy the existing desktop session.
5. Launch with the fixture's `desktop-data`, register its `source`, create one implementation draft: change only `work/result.txt` to `milestone4-smoke-complete` plus one LF, no tools network/downloads/agents/staging/commit. Review the existing `task` worktree and writable `task/work`, inspect the account/model/policy summary, explicitly consent to usage and one turn, submit, then deliberately resume **this disposable queue only**. This cannot run in the current blocked build.
6. Preserve the attempt/turn/job/approval/result evidence and inspect the actual diff. Run:

   ```powershell
   ./Smoke/Test-CodexSmoke.ps1 -Mode Verify -FixtureRoot "$env:TEMP/gf-m4-smoke-01"
   ```

   The checker requires exact target bytes, unchanged HEAD/index/refs and only the intended unstaged path. A passing file checker alone does not establish provider execution: pair it with actual adapter/turn evidence. The checker fails on a fresh, unexecuted fixture.
7. Complete closed-Unity/Hub, offline/no-optional-tool, interactive login/approval/exit, actual OS suspend and other blocked/not-run acceptance cases on appropriate disposable hosts. No visual checks were performed. Stop at this checkpoint; do not activate a backlog or legacy ownership.

Milestone 5 delivery/integration, installer, production cutover, live migration, GitHub push/merge and services remain outside scope. The native-isolation gate, real-provider smoke, comprehensive transcript/extension qualification, thread-resume and in-attempt worktree/reuse limitations mean Milestone 4 is **not accepted as complete**.
