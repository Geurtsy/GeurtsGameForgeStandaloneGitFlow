# Geurts Game Forge Standalone GitFlow 0.7.0

Private source and releases: [Geurtsy/GeurtsGameForgeStandaloneGitFlow](https://github.com/Geurtsy/GeurtsGameForgeStandaloneGitFlow). Settings > App updates provides explicit private-release checks and Update and restart. Install 0.7.0 with Setup once; future updates retain the same data directory and leave the independent publisher running. [Update/release contract](Docs/ApplicationUpdates.md).

Standalone Windows x64 controller for the repository's existing Work Queue. One authoritative Git-backed queue and publisher; the separate native desktop scheduler has been removed from the product assembly. Normal Git inspection and controls do not require Unity. Python is required only to invoke the existing configured publisher. Opening/closing/selecting/refreshing never starts/stops a service or approves publication/provider usage.

Work Queue opens with Happening now, named checks and Waiting. All tasks/history, task details, queue controls and troubleshooting are collapsed. Task rows use everyday status labels; technical identities, process lifetimes and exact check evidence remain available in details/troubleshooting. Activity log is collapsed and returns its space to the workspace. See [interface contract](Docs/QueueInterface.md) and unchanged [status semantics](Docs/QueueStatus.md).

Work Queue discovers existing records and owner evidence through the common Git directory, including linked worktrees. Review and explicitly approve exact-source submission, graceful stop, stopped-marker resume or service start. The existing publisher retains its configuration, workspace, native service lock, shared lease, task IDs, attempts, validation and automatic publication policy. Start/submission may execute that policy after explicit confirmation; provider-enabled actions additionally require a named account/workspace and usage acknowledgement.

Former native SQLite files remain untouched. A read-only archive captures stable copies to inspect retained tasks, attempts, operations, processes, results, events and review history. Pending/active records are not silently cancelled, migrated or resumed. No native queue database is created, upgraded or opened by SQLite at app startup.

[Operational Help](Docs/UserGuide.md) · [Existing queue/control contract](Docs/ExistingWorkQueue.md) · [Unification checkpoint](Docs/QueueUnification.md). Historical M2–M5 source/evidence remains retained; its retired desktop scheduler/manual-integration controls do not describe this current workflow.

Launch the extracted folder's GeurtsGameForge.GitFlow.exe. Optional --select-project registers/selects only the literal existing repository. Optional --data-directory selects a separate short local data folder. Installed app data/credentials remain outside the payload; no startup updater, service or startup task is installed. Explicitly started existing publisher services continue independently after this app closes.

Artifacts are unsigned and unpublished. Installer lifecycle tests remain NOT RUN at the user's request. No live runner, production queue, game files or implementation publication was changed during fixture testing.
