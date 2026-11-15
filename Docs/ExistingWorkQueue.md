Current 0.6.0: [Queue unification](QueueUnification.md) is authoritative for the existing publisher controller and preserved native archive. The separate native scheduler is retired. Older checkpoint statements below are historical.

# Existing Work Queue integration — GitFlow 0.5.2

The prior desktop rendered only its application-owned SQLite queue. The selected game already used the GitFlow publisher protocol, storing request control refs and local publisher configuration/status in the common Git directory. Zero native rows did not mean that existing queue was empty.

## Supported use and API

Select/register the existing repository, or use its Refresh action. Work Queue / Existing repository Work Queue automatically observes local refs and shared metadata, including when the selected folder is a Unity child or linked worktree. No Unity, Python or Codex process is needed. Search, filter any reported state, page through 100 rows and select a request to inspect inert attempt/receipt metadata. Completed, failed, blocked and unknown records are retained.

Local cached refs have unknown remote freshness. Select an existing remote and deliberately use Refresh selected remote queue to read its advertised refs and exact control objects. Only a new temporary gfqo_* bare observation directory receives the advertised control commits and their referenced tree/blob objects; parent history is shallow. It does not fetch a game branch. Source refs, FETCH_HEAD, index, configuration and publisher files are not written. HTTPS without embedded credentials and absolute local remotes are supported; SSH and executable transports remain unavailable. Existing trusted Git credential lookup stays noninteractive. Missing access is an unavailable observation, never an automatic sign-in or empty queue.

Core entry: ExistingWorkQueue.ReadAsync(repository, preferences, cancellationToken, remote: null). Null means offline cached discovery; an explicitly named remote enables network/object reads. ExistingQueueSnapshot retains repository/common storage identity, timestamp, scope, requests, available remotes, reported owner/setup and findings. Each ExistingQueueRequest retains the exact control commit and source refs. The desktop and acceptance fixtures use this same service. No external task is converted into QueueTask or inserted into the native scheduler. ExistingQueueActionAsync provides explicit desktop observation/page actions.

## Coverage and ownership

- Recognizes schema-1 request.json records under gameforge/queue and the gameforge/integration-lease namespace in local and cached remote refs. Same ID plus exact object is grouped; divergent objects remain separate visible observations.
- Publisher configuration and state.json are bounded ordinary file reads from the common Git directory. Configured is recorded setup only. A reported PID/stage or lease timestamp does not prove process health, ownership, expiry or takeover eligibility. A released lease is displayed as released, not busy.
- Explicit remote observation is a dated advertisement, not perpetual current state. A concurrent publisher can advance after observation. Reported integrated outcomes do not independently verify delivered ancestry, validation artifacts or receipt integrity.
- Unsupported schema/malformed/missing/oversized request records remain unavailable rows. Legacy codex/queue or integration-lock refs are detected but not parsed/adopted. No cached refs, missing publisher status and failed inspection remain distinct from a successful remote observation advertising zero records.
- Queue records are data. No runner path, commands or raw diagnostics are executed or displayed. Known inert fields are projected with credential/address redaction and bounded history. Limits: 4096 control refs, one MiB per blob, 16 MiB aggregate request data, native read batches at most two MiB/16 blobs, 90-second observation deadline, existing per-command timeout/output limits. Excess/failed coverage is unavailable, never a certified partial/empty queue.
- Existing owner retains dispatch, pause/resume, retry, cancellation, recovery, validation and publication. Native controls operate separately created native tasks only. No cutover, live import, publication or legacy runner change is implemented or authorized here.

## Build, launch and evidence

Source: C:/gf-gitflow-m5/Tools/GitFlow, branch codex/gitflow-milestone5; changes remain uncommitted and unpublished. Commandments source remains the clean local authoritative reference 0.75.0 / 069aebbfa71af45778080c1f39482765532e386d, freshness unknown. Only this tool's code, metadata, documentation and artifacts changed. The generic Commandments, Unity adapter package, installed game packages/catalogue and publisher sources are unaffected.

```powershell
Set-Location 'C:/gf-gitflow-m5/Tools/GitFlow'
./Build.ps1 -Publish -Only 'Existing queue' -InstallerCompiler 'C:/gf-buildtools/Inno7.1.1/ISCC.exe'
./artifacts/0.5.2/verification-win-x64/GitFlow.Acceptance.exe --only=Nonvisual
& './artifacts/0.5.2/win-x64/GeurtsGameForge.GitFlow.exe' --data-directory 'C:/gf-gitflow-m5-verification' --select-project 'C:/Dev/MerchantsGambit'
```

Preserve existing versioned artifacts; packaging deliberately refuses overwrites. Installer and desktop remain unsigned. Installer lifecycle tests remain NOT RUN at user request. No external-provider account/usage approval was granted or used. The prior Milestone 5 sandbox/provider limits remain documented in Milestone5.md; unchanged sandbox contracts were not requalified for this queue-only correction.

Evidence/ExistingQueue-0.5.2.json records actual focused tests, build/package hashes and read-only game observation. Evidence/ExistingQueue-MerchantsGambit-0.5.2.json is a dated local projection, not current remote authority. Fixture mutations and object downloads occur only in disposable repositories. The live publisher may advance independently; no live processor was started/stopped, polled through integration, adopted or modified.

Remote refresh was exercised against a disposable local bare server. Live HTTPS authentication/helper behavior remains unverified. No live remote objects were downloaded during this correction.
