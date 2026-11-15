# Standalone GitFlow source instructions

Version: 0.7.0. This repository owns the Windows desktop application, installer and private release feed. It is independent of the Unity packages and existing game publisher.

Before editing, read the authoritative GeurtsGameForge_Commandments AGENTS.md and its selected owners. Prefer ../GeurtsGameForge_Commandments/AGENTS.md; the official source is https://github.com/Geurtsy/GeurtsGameForge_Commandments/blob/main/AGENTS.md. On the current development machine, the verified source checkout is C:/Users/david_3oqzree/Documents/GitHub/GeurtsGameForge/.local/gitflow-commandments-reference at 069aebbfa71af45778080c1f39482765532e386d (0.75.0; freshness unknown). Do not install managed content or mix revisions to satisfy this route.

Keep ordinary GitFlow use independent of Unity and Python. Preserve the existing publisher's sole scheduling/ownership authority. Never start/stop live runners, activate production queues, mutate game repositories, migrate history or call external model providers as a side effect of app/update work. Use disposable fixtures. Installer lifecycle tests remain skipped by user instruction until explicitly reinstated; compilation is not an installation test. No visual checks.

Versions and locked dependencies are in Directory.Build.props and project lock files. Build.ps1 runs zero-warning compilation and a selected acceptance scenario. New updater tests are selected with -Only 'Private app updates'; desktop workflow with -Only Nonvisual. Reuse unchanged queue/provider evidence. Authenticated release checks/downloads must use disposable storage and never run the downloaded installer during verification.

Only this private repository (Geurtsy/GeurtsGameForgeStandaloneGitFlow) is an authorized publication destination for this standalone task. Never push this implementation to the original Forge repository. Preserve immutable releases; no force push or asset replacement. Release/Publish-PrivateRelease.ps1 requires clean committed source, matching source/artifact validation and remote main, then publishes a draft only after all expected assets are verified. App updates are explicit user actions, never startup jobs. Preserve settings, credentials, tasks/history, queue workers and interrupted-install evidence.

Protocol snapshots and Unity-owned .meta files retain imported bytes through .gitattributes exceptions. Preserve their existing serialized whitespace; scope formatting checks to changed first-party text rather than rewriting imported material.
