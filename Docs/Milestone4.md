# Milestone 4 checkpoint — 0.4.1

Local, unpublished candidate. Safe implementation work is complete; **Milestone 4 acceptance remains blocked by native sandbox compatibility and the unperformed real-provider smoke**. Production agent execution stays disabled. Normal Git/queue editing remains independent of Unity and Codex. No real account sign-in/usage, production queue, legacy runner change, live migration, source commit, push, merge, installer or Milestone 5 work occurred. No visual checks were performed.

## Source and foundation

Worktree `C:/gf-gitflow-m4`, branch `codex/gitflow-milestone4`, base `7cae3af0391bc602ff188c37b1ffc17d00add021`. Source is uncommitted, including retained M2/M3 changes; index empty. The original checkout and M3 worktree remain separate. All 41 M3 checkpoint inputs still match `C:/gf-gitflow-m3/Tools/GitFlow` byte for byte. The previous full 36-group regression is historical evidence, supplemented by focused checks of changed services. Exact final results, hashes and fixtures: `Evidence/Milestone4Completion-0.4.1.json` and `Evidence/Milestone4Inputs-0.4.1.json`.

Contracts: parent ImplementationPrompt v2, previous Milestone3 prompt and Milestone4 prompt in Downloads. Applicable repository instructions route to the clean Commandments reference 0.75.0, commit `069aebbfa71af45778080c1f39482765532e386d`. The selected documentation, technical, code, authoring, automation, naming, folder and agent-setup owners were read. No Unity asset or game-design changes are involved.

## Completed implementation

- Same-attempt preparation uses the reviewed M2 plan, exact operation ID and one explicit mutation lease through preparation/execution. It captures real prepared bytes/trust before dispatch. Recovery reconciles the original journal without replay or a nested task/scheduler.
- Explicit continuation creates a draft and clears old consent. Only stopped, inspected, known same-task outcomes can retain bytes. Renewed consent freezes bytes, model/reasoning override and eligible owned thread. Account changes start fresh history. Unknown outcomes cannot continue. Durable workspace reservations prevent automatic adoption by another task/store, including awaiting-review work.
- Pinned typed thread/start and thread/resume preserve default local tool selection. `environments=[]` disables actual tools, so it is deliberately omitted. No history-path import, arbitrary provider or paid fallback exists.
- Exact old app-owned configuration migrates with `.0.4.0.backup`; provider whitespace and disabled bundled system skills are supported. Foreign configuration/custom extensions fail closed. Config layers/requirements, skills, plugins and MCP inventories are audited before a thread starts. Child flags disable unapproved extensions. Cross-process profile ownership blocks conflicting login/logout/execution.
- Multiple requests, resolution events and human decisions are multiplexed without blocking the RPC reader. Decisions, send intent, unacknowledged delivery, server resolution and native item outcome are distinct durable observations. Desktop requests show task, attempt, repository, workspace and paths. Scope expansion/command escalation/unknown requests are denied. Answers are never invented.
- Each approved turn is limited to 180 seconds, then bounded interruption/job-stop handling and actual inspection. An interrupt acknowledgement alone never proves a terminal outcome. Unknown outcomes retain the barrier; no automatic retry/follow-up occurs.
- Actual bytes/index/refs/configuration decide the result. Completed turns end AWAITING_REVIEW, validation/integration Not run. Inspection separates retained paths and new observed bytes without assuming authorship. It observes up to 100,000 entries and hashes task content/Git changes up to 256 MiB, with metadata drift detection outside/protected scope. It does not hash every large unchanged asset outside the task area. Native enforcement is still essential.
- Complete public text/command output is bounded, redacted and rendered as plain text. Actual token counters are retained when supplied; entitlement, credits and currency cost are unknown. Credentials, private reasoning and raw stderr are withheld.
- Runnable native verification and opt-in real-provider smoke have no isolation bypass. The smoke requires current exact account/model/profile/data/tool/policy/usage approval, rejects reused task stores, declines tool expansion, has a three-minute deadline, never signs in and never retries.

SQLite remains schema 3 with optional JSON fields and inherited backup/startup-hold protections. No live store was upgraded. Dependencies unchanged: .NET SDK 10.0.404/runtime 10.0.15, Avalonia 12.1.6, Microsoft.Data.Sqlite 10.0.15, SQLitePCLRaw 3.0.5/native SQLite 3.53.4.

## Actual native verification

Production pin: **codex-cli 0.149.1**, `C:/Users/david_3oqzree/AppData/Local/Programs/OpenAI/Codex/bin/codex.exe`. Executable SHA256 `A395030B56B126F608F2403036DDDB654A9C063213E9C2B5F85D954CF490EBE6`. Experimental v2 schema SHA256 `6F76CCE25156D405F1DA54F205751E38F7B9EB42246AC0742B9958DD60275350`; stable v2 `9B3DE71A5A2FFC980B792A18AA8F8DEC3F85F48829560222A0264FE494B679A9`. Exact vendor contract remains in `Protocol/`.

The user explicitly approved official elevated setup for `C:/gf-gitflow-m4-verification/CodexProfile`; setup succeeded. Authentication stayed SIGNED_OUT. Actual command and native apply_patch routes used disposable Git fixtures and a test-only loopback synthetic Responses server: **zero real-provider turns**. Allowed edits and protected sibling/framework/Git/private-cache writes, deny-read and junction checks passed. Tool loopback network access succeeded despite `network.enabled=false`; enabling the supported proxy also failed to block it. No qualification receipt was issued.

The user also approved side-by-side evaluation and official elevated setup for **0.168.0**. Its official ZIP matched published SHA256 `1F29A55B1E54821AB3B45D557F92594EAD6E8AF2D5D8D900571410AE8A10FC0E`. Executable: `C:/gf-gitflow-m4-verification/cli-0.168.0/bin/codex-x86_64-pc-windows-msvc.exe`; profile: `C:/gf-gitflow-m4-verification/CodexProfile168`. The installed CLI/PATH were preserved. New setup succeeded, readiness ready, account SIGNED_OUT, extension audit passed. Its real command route rejects the strict policy: `elevated Windows sandbox requires effective :root read access`. Root reads were not granted. Evaluation cannot dispatch production tasks or issue a production receipt. Release/schema/probe details: `Evidence/CodexEvaluation-0.168.0.json`.

Approved official setups may persist sandbox users/groups, firewall and logon-right changes. No unofficial ACL/firewall workaround, unrestricted execution, unelevated fallback or new backend was attempted. Native qualification requires every command/edit/read/network/junction/extension case for the same executable/schema/policy/profile/Windows user/OS/configuration, less than one day old. UAC approval and a ready label do not override failures.

References: [App Server](https://learn.chatgpt.com/docs/app-server), [Windows sandbox](https://learn.chatgpt.com/docs/windows/windows-sandbox), [permissions](https://learn.chatgpt.com/docs/permissions), [official 0.168.0 release](https://github.com/openai/codex/releases/tag/rust-v0.168.0). Installed schema and observed native behavior determine actual support.

## Exact build and launch

Working directory: `C:/gf-gitflow-m4/Tools/GitFlow`.

```powershell
dotnet restore GitFlow.slnx --locked-mode
dotnet build GitFlow.slnx -c Release --no-restore -warnaserror
dotnet run --project tests -c Release --no-build -- --only='M4 '
dotnet publish src/Desktop/GitFlow.Desktop.csproj -c Release -r win-x64 --self-contained true -o artifacts/win-x64 -warnaserror
dotnet publish tests/GitFlow.Acceptance.csproj -c Release -r win-x64 --self-contained true -o artifacts/verification-win-x64 -warnaserror
./Test-NativeStartup.ps1 -ReportName native-startup-0.4.1.json
./artifacts/win-x64/GeurtsGameForge.GitFlow.exe --data-directory C:/gf-gitflow-m4-data
```

Desktop: `C:/gf-gitflow-m4/Tools/GitFlow/artifacts/win-x64/GeurtsGameForge.GitFlow.exe`.

ZIP: `C:/gf-gitflow-m4/Tools/GitFlow/artifacts/GeurtsGameForge-GitFlow-0.4.1-win-x64.zip`. Keep the full extracted folder together. Self-contained Windows x64, unsigned, no updater/installer. The 0.4.0 ZIP/evidence are preserved, with its report at `Docs/Milestone4-0.4.0.md`.

Separate self-contained verification executable: `C:/gf-gitflow-m4/Tools/GitFlow/artifacts/verification-win-x64/GitFlow.Acceptance.exe`. ZIP: `C:/gf-gitflow-m4/Tools/GitFlow/artifacts/GeurtsGameForge-GitFlow-0.4.1-verification-win-x64.zip`. Keep that full folder too. It runs synthetic acceptance/native probes or the explicitly approved smoke; it is not selected as a provider executable. `Build.ps1 -Publish` reproduces both outputs and refuses existing archives. The source commands below can instead use this executable directly in place of `dotnet run --project tests -c Release --no-build --`.

Reproduce native checks without login or a real model:

```powershell
dotnet run --project tests -c Release --no-build -- --codex-inspect C:/gf-gitflow-m4-verification/CodexProfile C:/Users/david_3oqzree/AppData/Local/Programs/OpenAI/Codex/bin/codex.exe
dotnet run --project tests -c Release --no-build -- --verify-native-sandbox C:/gf-gitflow-m4-verification/CodexProfile C:/Users/david_3oqzree/AppData/Local/Programs/OpenAI/Codex/bin/codex.exe
dotnet run --project tests -c Release --no-build -- --evaluate-codex-inspect C:/gf-gitflow-m4-verification/CodexProfile168 C:/gf-gitflow-m4-verification/cli-0.168.0/bin/codex-x86_64-pc-windows-msvc.exe
dotnet run --project tests -c Release --no-build -- --evaluate-native-sandbox C:/gf-gitflow-m4-verification/CodexProfile168 C:/gf-gitflow-m4-verification/cli-0.168.0/bin/codex-x86_64-pc-windows-msvc.exe
```

Each native run prints its new TEMP evidence path. Verification never invokes setup or authentication. Synthetic provider configuration exists only in the test harness.

## HUMAN STEPS

1. **Sandbox:** no further UAC approval is currently needed. Both approved setups succeeded. A compatible official CLI/sandbox or disposable supported Windows host must pass the unchanged boundary checks. 0.149.1 fails tool-network isolation; 0.168.0 rejects constrained reads. Login, extra admin approval and a paid task cannot fix or waive these failures. Another version/backend requires fresh evaluation/version/schema qualification. Do not edit a receipt or grant root reads to bypass this block.
2. **Unity closed:** close Unity and Hub normally when convenient, or supply a disposable Windows host where they are absent. Run `./Test-NativeStartup.ps1 -RequireUnityClosed -ReportName native-closed-0.4.1.json`. Existing sessions were preserved. No visual checks are needed.
3. **Only after native checks pass:** approve provider-managed sign-in for the dedicated profile, identifying the intended account/workspace. Do not send passwords or tokens. Launch the desktop with `--data-directory C:/gf-gitflow-m4-verification`, select the exact pinned executable, confirm device login, complete its URL/code yourself and Check status/models. Unrelated Codex credentials are not copied.
4. Prepare a new synthetic fixture:

   ```powershell
   ./Smoke/Test-CodexSmoke.ps1 -Mode Prepare -FixtureRoot "$env:TEMP/gf-m4-smoke-approved-01"
   ```

   Prepare creates only TEMP synthetic data/base commit/task worktree and `approved=false` consent; no Codex call. Copy the template to `usage-consent.json`. After explicit approval fill the exact checked account reference, available model/reasoning, profile, current UTC approvedAt and approved=true. Tool/schema/policy/data fields must match. Consent expires in one hour. Approve **one task turn, at most 180 seconds, synthetic source context and account usage; no retries, paid fallback, commits, push, merge, tool network or subagents**. This is not a dollar/token guarantee. No such real-provider approval has been received.
5. After qualification and that explicit account/model/data/usage approval:

   ```powershell
   ./Smoke/Test-CodexSmoke.ps1 -Mode Run -FixtureRoot "$env:TEMP/gf-m4-smoke-approved-01" -Profile C:/gf-gitflow-m4-verification/CodexProfile -CodexExecutable C:/Users/david_3oqzree/AppData/Local/Programs/OpenAI/Codex/bin/codex.exe -UsageConsent "$env:TEMP/gf-m4-smoke-approved-01/usage-consent.json"
   ```

   Run uses the production adapter and one-task disposable queue under shared ownership, streams bounded public activity, writes `real-provider-result.json` and invokes the checker. Tool approvals are declined; questions cancel rather than inventing answers. Blocked/failed runs retain evidence and are never retried automatically. Obtain new approval for any fresh run.

   From an extracted portable folder without the source checkout, also supply `-VerificationRunner C:/gf-gitflow-m4/Tools/GitFlow/artifacts/verification-win-x64/GitFlow.Acceptance.exe`, adjusted to the extracted complete verification folder. No .NET SDK is required for the self-contained runner. From this source checkout the built Release project is used by default.
6. Inspect actual unstaged changes: only `work/result.txt` equals `milestone4-smoke-complete` plus LF, with HEAD/index/refs unchanged. `-Mode Verify` runs the checker separately. A checker pass alone does not establish provider execution. Even a filled consent cannot run the current build without passing native qualification.

Interactive authenticated flows, native picker/clipboard, actual OS suspend/resume and real-provider usage remain unverified. These are qualification limits, not completed acceptance. Stop at Milestone 4; production backlog, cutover, legacy ownership, live migration and integration remain outside scope.
