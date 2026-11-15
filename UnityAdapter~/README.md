# GitFlow Companion Launcher 0.5.0

Optional passive Editor package for the separately installed standalone companion. It contains two native Unity menu actions and a shared launch-argument contract, not a runtime brick, God dashboard, inspector, serializer, console, queue owner or Unity dependency of the desktop. This is the explicitly scoped standalone handoff; no God/Odin/QC substitute is introduced.

Identity `com.geurts.gameforge.gitflow.companion`; minimum Unity 6000.6.3f1. Editor-only assembly `GeurtsGameForge.GitFlow.Companion.Editor`, no runtime/vendor references. Unpublished local candidate: no catalogue pin or consumer installation is claimed.

After separately authorized Git-based package adoption, choose Tools / Geurts Game Forge / GitFlow / Select companion executable, then Open GitFlow for this project. Select the installed `GeurtsGameForge.GitFlow.exe` version 0.5.0 or newer. Only the literal existing project path is passed with `--select-project`; registration/selection starts no queue, validation, agent, Unity job, upload or migration. No custom source edits or scene objects are required. An unavailable companion produces a native error/selection flow; the launcher never pretends it is connected.

The single per-user EditorPrefs key `GeurtsGameForge.GitFlow.Companion.Executable` stores only an external application path. Reopening/closing Unity has no queue/lifetime effect. Remove the optional package through the project's deliberate package workflow; no desktop, legacy runner, cache or credentials are removed. Do not install or update any existing game as part of source verification.

Supported developer API: `ProjectLaunchArguments.Create(executable, project)` returns a validated shell-free ProcessStartInfo; callers own starting/disposing that Process. `GitFlowCompanionLauncher.OpenForThisProject()` is the Editor action. The quoted-argument implementation compiles in both Unity's C# 9 subset and the desktop; no .NET 10 assembly is imported into Unity.

Unity generates all imported `.meta` files in a disposable authoring project. `Tests~/` contains the independent authoring/hidden-native smoke, not normal package startup code. Full version/source-matched evidence and unperformed installation/provider qualification are retained in the owning GitFlow checkpoint; compilation alone is not an installed consumer or gameplay test. No visual checks are performed.
