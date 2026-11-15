# Geurts Game Forge GitFlow — Downloads

A Windows desktop app for viewing your existing Work Queue, checking what is running and waiting, and working with Git repositories. Unity is not required.

**All tasks and history** is sorted by the date each task was added, newest first. Tasks without a date appear last. The waiting queue keeps submission order.

## Download

**[Download the Windows installer — 0.8.1](https://github.com/Geurtsy/GeurtsGameForgeStandaloneGitFlow-Downloads/releases/download/v0.8.1/GeurtsGameForge-GitFlow-0.8.1-Setup-win-x64.exe)**

[Latest release](https://github.com/Geurtsy/GeurtsGameForgeStandaloneGitFlow-Downloads/releases/latest) · [Portable ZIP — 0.8.1](https://github.com/Geurtsy/GeurtsGameForgeStandaloneGitFlow-Downloads/releases/download/v0.8.1/GeurtsGameForge-GitFlow-0.8.1-win-x64.zip)

**No GitHub account or sign-in is needed to download GitFlow or use its in-app updates.** This repository contains download information and release files. The application's source repository remains private.

## Install

1. Use Windows 11, 64-bit. Install [Git for Windows](https://git-scm.com/install/windows) for normal Git workflows if you do not already have it.
2. Download the installer above. Close any open GitFlow windows, then run Setup. It installs for your Windows account without requiring administrator access.
3. Open **Geurts Game Forge GitFlow** from the Start menu.
4. Choose **Add repository** and select an existing local Git checkout.

The .NET runtime is included. You do not need a .NET SDK, Unity or a GitHub account for installation. Access to your own private game repositories is separate and still uses their normal Git permissions. Python is required only to control an existing Python-based queue worker; the app does not create or replace that worker.

## Update

Open **Settings → App updates → Check for updates → Update and restart**. Save any settings or form edits first and close other GitFlow windows. The app checks the downloaded installer before running it, closes normally and reopens with the same saved data folder. Existing tasks and history are preserved; the independent queue worker keeps running.

Updates use this public download feed without GitHub credentials. Nothing updates automatically at startup. If the service is temporarily busy or rate-limited, try again later. Portable copies can check releases; install with Setup once to enable in-place updates.

Versions 0.7.x use the earlier private feed. Existing authorized users can update to 0.8.0 through that feed, or anyone can install this public Setup once. From 0.8.0 onward, app updates need no GitHub account.

## Important status

Installers are unsigned. Actual Windows installation/upgrade/removal and physical restart tests remain unverified because the owner requested those tests be skipped. Compilation, disposable-fixture checks, hidden native startup, package-content checks and anonymous download verification are separate evidence. Keep interrupted-update records for diagnosis; use the same or newer Setup to repair incomplete application replacement.

No project, queue, credential or task-history migration is performed by app installation or update. Optional model-provider features retain their own separate account and usage requirements.
