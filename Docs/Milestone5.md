# Milestone 5 completion checkpoint — 0.5.1

Unpublished code/build checkpoint. Installer lifecycle tests remain **NOT RUN at the user request**. No production queue, legacy runner change, live migration, real game mutation, implementation commit/push/merge or public release. No account sign-in or real model request occurred. No visual checks were performed; image-reader tests only counted synthetic image bytes reaching a local test server.

## Completed remaining code

- Shared `ValidationSandbox` is the production/verifier authority for exact native permissions, literal argv, bounded transport/output and cancellation/job-stop proof. A hash-bound fixed Windows PowerShell wrapper sets the approved fresh-run environment inside the sandbox; it never executes a task-authored shell command. Its child process uses Win32 quoting and bounded asynchronous stdout/stderr copies. Native custom output caps were removed because Windows rejects them.
- Independent M5 receipt issuance is implemented: 20 actual command/read/write/junction/environment/network/timeout/cancellation cases, executable/schema/user/OS/profile/policy/wrapper identities and a 24-hour limit. Missing/failing/interrupted rechecks invalidate earlier proof. There is no receipt-import/enable switch. Model qualification is separate, exact-model scoped, and checks actual advertised tool writes/network/image reads. Catalogue availability is not tool qualification.
- Pinned official CLI 0.168.0 and matching stable/experimental protocol snapshots replace 0.149.1 for this build. MXC supports the existing minimal-read policy; elevated 0.168.0 requires root reads and remains unsupported. Added only the required nonsecret SystemDrive to the sanitized parent. Original installed CLI and prior elevated profiles remain unchanged. Current UI checks MXC support without requesting UAC or falling back to legacy setup.
- Recorded reviewer/session/source-selection timestamps and operation actors. Candidate preparation/repair atomically clears earlier green validation/integration projections; superseded candidates cannot use old evidence or approvals. Native qualification is rechecked after profile ownership, before executing a validator/model task.
- Added real native validation through the production review/queue services: one passing assertion/TRX and one required failing assertion/TRX in separate fresh runs. Failed required checks and superseded candidates refuse integration. A deliberate profile-contention diagnostic was retained; the isolated rerun passed.
- Synthetic-only real-provider smoke refuses inherited AGENTS/instruction files. A concrete fixture and **unapproved** consent proposal are prepared; no provider Run was invoked.
- Versioned publish directories preserve the delivered 0.5.0 folders/archives. Optional Unity adapter source remains unchanged at package version 0.5.0; its prior Git-package/6000.6.8f1 launcher evidence is reused. No live consumer adoption or repository-contained Unity test/build claim is made.

## Artifacts, source and commands

Source: `C:/gf-gitflow-m5`, branch `codex/gitflow-milestone5`, base `7cae3af0391bc602ff188c37b1ffc17d00add021`; uncommitted, index empty. M4 source remains `C:/gf-gitflow-m4`. Guidance remains the clean authoritative Commandments reference 0.75.0 / `069aebbfa71af45778080c1f39482765532e386d`, freshness unknown; relevant owners and Documentation Maintenance were read. Changes are confined to owning tool code/docs/build/evidence. Generic Commandments, other packages/catalogues, games and legacy owners are unaffected.

Current artifacts:

- `C:/gf-gitflow-m5/Tools/GitFlow/artifacts/0.5.1/win-x64/GeurtsGameForge.GitFlow.exe`
- `C:/gf-gitflow-m5/Tools/GitFlow/artifacts/0.5.1/verification-win-x64/GitFlow.Acceptance.exe`
- `C:/gf-gitflow-m5/Tools/GitFlow/artifacts/GeurtsGameForge-GitFlow-0.5.1-win-x64.zip`
- `C:/gf-gitflow-m5/Tools/GitFlow/artifacts/GeurtsGameForge-GitFlow-0.5.1-verification-win-x64.zip`
- `C:/gf-gitflow-m5/Tools/GitFlow/artifacts/GeurtsGameForge-GitFlow-0.5.1-Setup-win-x64.exe`
- `C:/gf-gitflow-m5/Tools/GitFlow/artifacts/GeurtsGameForge-GitFlow-0.5.1-UnityAdapter-source.zip` (unchanged adapter package 0.5.0)
- `C:/gf-gitflow-m5/Tools/GitFlow/artifacts/SHA256SUMS-0.5.1.txt`

Launch against only the dedicated verification data/profile (startup remains held):

```powershell
& 'C:/gf-gitflow-m5/Tools/GitFlow/artifacts/0.5.1/win-x64/GeurtsGameForge.GitFlow.exe' --data-directory 'C:/gf-gitflow-m5-verification'
```

Build/reproduce in a fresh artifact directory; existing versioned archives/installers are deliberately refused:

```powershell
Set-Location 'C:/gf-gitflow-m5/Tools/GitFlow'
./Build.ps1 -Publish -Only M5 -InstallerCompiler 'C:/gf-buildtools/Inno7.1.1/ISCC.exe'
./artifacts/0.5.1/verification-win-x64/GitFlow.Acceptance.exe --only=M5
./Test-NativeStartup.ps1 -ReportName native-recheck-0.5.1.json
```

The self-contained folders require no development SDK. Source builds retain SDK 10.0.404, runtime 10.0.15 and unchanged locked dependencies. Git, LFS, Codex and Unity remain separately installed capabilities. Product installer/desktop are unsigned. Compiler 7.1.1 portable mode displays "Non-commercial use only"; commercial distribution terms/signing remain unreviewed and no public distribution is authorized.

Future isolated install/removal commands, **not executed**:

```powershell
& 'C:/gf-gitflow-m5/Tools/GitFlow/artifacts/GeurtsGameForge-GitFlow-0.5.1-Setup-win-x64.exe'
& "$env:LOCALAPPDATA/Programs/GeurtsGameForge/GitFlow/unins000.exe"
```

The uninstaller exists only after actual installation. Installation/upgrade/removal/interruption tests remain skipped, not passed. No installation on this host was substituted. Settings, queues, reports, credentials, caches, projects and recovery data remain outside the owned payload. Older delivered 0.5.0 ZIP/setup artifacts are preserved; its historical checkpoint is `Milestone5-0.5.0.md`.

## Exact sandbox setup and verification

No further administrator approval, UAC, Windows Sandbox VM, root-read allowance or host feature change is currently needed for the verified MXC command route on this machine. Official CLI remains side by side at:

`C:/gf-gitflow-m4-verification/cli-0.168.0/bin/codex-x86_64-pc-windows-msvc.exe`

Its SHA256 is `AD8296F7D95EEA56BC4BAB33CEF025EB000340A7252DDB83DD41041EBCC65D0B`; experimental v2 schema `4040E8389938E24430FCB123529767359B787A18DED97A70750CD5BB1FD5FDB2`. Dedicated current profile:

`C:/gf-gitflow-m5-verification/CodexProfile`

Qualification is local, profile/user/OS/executable/policy bound, expires after 24 hours and is not shipped to another machine. Re-run after drift/expiry; do not copy receipts as setup:

```powershell
$runner='C:/gf-gitflow-m5/Tools/GitFlow/artifacts/0.5.1/verification-win-x64/GitFlow.Acceptance.exe'
$profile='C:/gf-gitflow-m5-verification/CodexProfile'
$cli='C:/gf-gitflow-m4-verification/cli-0.168.0/bin/codex-x86_64-pc-windows-msvc.exe'
& $runner --verify-validation-sandbox $profile $cli
& $runner --verify-native-sandbox $profile $cli gpt-5.2
& $runner --verify-reviewed-validation $profile $cli
```

These commands use only disposable repositories, native command execution and a loopback scripted Responses server. They never sign in, call a real model, start setup, migrate a live queue or grant usage. Do not run two against the same profile concurrently. Validation's 20 cases passed. The model-side `gpt-5.2` cases passed under the synthetic provider, including real exec-command file effects and nonvisual local-image permission tests. The CLI no longer advertises apply_patch; tests use its actual advertised functions. A reserved built-in provider cannot be overridden to point at a synthetic server; the verifier retains an explicitly separate local provider, not a fake OpenAI endpoint.

## Setup and approval needed for the real-provider smoke

**Current blockers:** dedicated profile is signed out. Signed-out catalogue lists `gpt-6.1-sol` but not the tool-probed `gpt-5.2`. The listed model supplied no tools in the synthetic-provider path, so it is deliberately unqualified. Do not force an alias, invent shell capabilities, broaden permissions or pay for a turn simply to conceal this mismatch. Authenticated provider/catalogue metadata is needed to select and verify an available compatible model; sign-in may clarify the mismatch, but is not claimed to fix it.

1. **Account setup only:** launch the app with the verification data path above. In its Codex settings select the exact side-by-side CLI, save and check status. Use the explicit dedicated-profile device sign-in button and complete the official browser/device flow with the account/workspace you choose. Or explicitly authorize me to initiate that device flow. This authorizes sign-in/metadata inspection only, not model usage. Never paste a password, token or auth.json. No API key is required for the existing ChatGPT sign-in route.
2. Tell me the intended account/workspace label (the app displays an opaque account reference) and desired model/reasoning from that account's actual catalogue. I will inspect metadata and qualify that exact model's actual tools using synthetic content before dispatch. A changed/missing catalogue or tool route remains blocked; it needs a verified compatible catalog/CLI rather than an approval bypass.
3. **Separate usage approval after qualification:** approve one bounded synthetic task turn, maximum 180 seconds, no retries, paid fallback, source publication, tool network/downloads, staging/commit/push/merge or agent spawning. Credits, cost and entitlement remain unknown until the chosen account/provider reports them; a time limit is not a monetary cap.

Concrete prepared fixture:

`C:/Users/david_3oqzree/AppData/Local/Temp/gf-m5-smoke-0.5.1`

Provider may receive the program-owned task/developer instructions and readable synthetic fixture content/history under its `source` and `task` folders. The only intended edit is `task/work/result.txt`, from `synthetic-start` + LF to `milestone4-smoke-complete` + LF. It contains no game content, remotes or inherited instruction files. No profile credentials are included in task context. The local consent template remains `approved=false`, account blank and approvedAt null. `gpt-6.1-sol/low` is a proposal, not a qualified/approved dispatch. You need not edit JSON: after explicit approval I can record the exact checked values.

Approval wording, once an available model is qualified:

> Approve one 180-second synthetic smoke turn on [account/workspace], using [verified model/reasoning], in the prepared gf-m5-smoke-0.5.1 fixture only. No retries or paid fallback. No production queue, publication, commit, push, merge, migration or agent spawning.

The inherited Prepare/Run/Verify smoke harness is updated to the new executable/schema/policy pin and refuses inherited instructions, changed/reused fixtures or stale/mismatched consent. It has **not** been run against a real provider.

## Evidence and remaining limits

Exact results/fixtures and final source/artifact hashes: `Evidence/Milestone5Completion-0.5.1.json`, `Evidence/Milestone5Inputs-0.5.1.json`, `Evidence/Artifacts-0.5.1.json`. Current native reports are copied into Evidence, separate from earlier failed diagnostics. Tests never claim a synthetic response is real inference. Actual validation reports record passed/failed counts and candidate/report hashes; earlier profile-busy evidence is retained as a refusal, not a passing native test.

Still unverified/unsupported: real-provider smoke/authenticated model compatibility; hosted/GitHub protection/CAS/PR/merge queues; LFS publication, submodule/symlink integration; actual Unity candidate tests/builds/licensing/cached dependencies and other Editors; installer lifecycle (waived); clean-machine/offline/closed-Unity/interactive picker/clipboard/suspend acceptance. Existing user Editors were preserved. Optional launch-only Unity package source and prior consumer compile/launch evidence are unchanged. No broader product-ready or complete acceptance-matrix claim is made. Stop at the Milestone 5 checkpoint.
