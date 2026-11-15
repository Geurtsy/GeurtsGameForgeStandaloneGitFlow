# Geurts Game Forge Standalone GitFlow

A Windows desktop app for viewing and managing your existing Work Queue, inspecting Git changes and keeping track of checks and waiting tasks. Unity is not required.

## Download and install

**[Download the Windows installer — 0.8.1](https://github.com/Geurtsy/GeurtsGameForgeStandaloneGitFlow-Downloads/releases/download/v0.8.1/GeurtsGameForge-GitFlow-0.8.1-Setup-win-x64.exe)**

[Latest release and downloads](https://github.com/Geurtsy/GeurtsGameForgeStandaloneGitFlow-Downloads/releases/latest) · [Portable ZIP — 0.8.1](https://github.com/Geurtsy/GeurtsGameForgeStandaloneGitFlow-Downloads/releases/download/v0.8.1/GeurtsGameForge-GitFlow-0.8.1-win-x64.zip)

The installer is attached to the separate public **Downloads** repository. Application source stays in this private repository. You do not need to download or build the source code.

### Requirements

- Windows 11, 64-bit.
- [Git for Windows](https://git-scm.com/install/windows), installed separately.
- No GitHub account is needed for installer downloads or app updates. Private source access is separate from the public download feed.
- Access to the Git repositories you want to use. Their Work Queue must already be configured to manage queued work.

Unity, Python and a .NET SDK are not required for ordinary Git inspection or app updates. The .NET runtime is included. Python 3.11+ is needed only to control an existing Python-based queue worker; its configuration is preserved.

### First installation

1. Install Git for Windows if it is not already installed.
2. Download the Windows installer above without signing in to GitHub.
3. Close any open GitFlow windows, then run the installer. It installs for your Windows account without requiring administrator access.
4. Open **Geurts Game Forge GitFlow** from the Start menu.
5. Choose **Add repository** and select an existing local Git checkout. GitFlow discovers its existing Work Queue, including linked worktrees.

Installing or opening GitFlow does not start the queue worker. Settings, credentials, existing tasks and history remain separate from application binaries. The app does not migrate or replace your existing queue.

### Updating later

Open **Settings → App updates → Check for updates**, then choose **Update and restart** when a newer release is available. Save settings and form edits first, and close other GitFlow windows. The app downloads and verifies the installer, closes normally and reopens with the same saved data folder. The independent queue worker keeps running.

Updates read the public Downloads feed anonymously and never query Git credential storage. Credentials for your own private game repositories remain separate. Updates never run automatically at startup. Extracted portable copies can check releases; install with Setup once to enable in-place updates and restart.

## Work Queue

- **Happening now** shows the current task and named checks.
- **Waiting** shows tasks queued for processing.
- **All tasks and history** shows newest additions first, with undated tasks last. Waiting tasks remain in submission order.
- Expand **All tasks and history**, **Task details** or **Troubleshooting** when you need more information.
- Queue controls require reviewing and confirming their effects. Adding a task or starting the worker can apply and publish changes under your existing settings.

Version 0.7.1 fixed a yellow warning that appeared on every successful queue read. Routine scope notes now stay in technical details; actual unreadable status, malformed records and failed refreshes still produce warnings.

## Status and support

The installer is unsigned. Installer installation/upgrade/removal and physical restart tests remain **not run**, at the owner's request. Compilation, focused fixture checks, hidden native startup and anonymous public download verification are recorded separately; they do not certify a physical Windows installation. Keep interrupted-update records for diagnosis.

[Operational details](Docs/UserGuide.md) · [Update and recovery contract](Docs/ApplicationUpdates.md) · [0.8.1 verification](https://github.com/Geurtsy/GeurtsGameForgeStandaloneGitFlow/blob/main/Release/Validation-0.8.1.json)

<details>
<summary>Source and development</summary>

Windows source checkout: `C:/gf-standalone`. Build with .NET SDK 10 and the locked dependency files. `Build.ps1 -Only Nonvisual` runs the desktop workflow in disposable repositories. The focused existing-queue checks use `--only='Existing queue'`. See [project instructions](https://github.com/Geurtsy/GeurtsGameForgeStandaloneGitFlow/blob/main/AGENTS.md) and the [update/release contract](Docs/ApplicationUpdates.md) for publication commands, preservation boundaries and required evidence.

Public distributions contain only installer/portable binaries, required runtime configuration and third-party notices. Debug symbols, development scripts, verification tools and Unity source bundles stay private. The downloads repository and its automatic source archives contain only its public README and attributes.

The source originated from verified GitFlow 0.6.2. Previous milestone evidence remains in the original development checkout; current standalone release evidence is under `Release/`. The native desktop scheduler is retired. Archived former-native tasks remain viewable without being silently restarted or migrated. Only approved binary distributions and public download documentation are published publicly; the original Forge source is unaffected.

</details>
