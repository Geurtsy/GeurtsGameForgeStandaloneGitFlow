// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using GeurtsGameForge.GitFlow.Companion;
using UnityEditor;
using UnityEngine;

/// <summary>Runs only in a marked disposable authoring fixture; it imports real metadata and exercises hidden native project selection.</summary>
public static class GitFlowUnitySmoke
{
    /// <summary>Checks real menu discovery and starts only the known companion in its explicit hidden startup-check mode.</summary>
    public static void Run()
    {
        string project = Directory.GetParent(Application.dataPath).FullName;
        if (!File.Exists(Path.Combine(project, "gitflow-disposable-fixture.txt"))) throw new InvalidOperationException("Disposable fixture marker required.");
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        int menus = 0;
        foreach (MethodInfo method in typeof(GitFlowCompanionLauncher).GetMethods(BindingFlags.Public | BindingFlags.Static))
            menus += method.GetCustomAttributes(typeof(MenuItem), false).Length;
        if (menus != 2) throw new InvalidOperationException("Expected exactly the two passive menu actions.");
        bool gitPackage = File.Exists(Path.Combine(project, "require-git-package.txt"));
        if (gitPackage)
        {
            UnityEditor.PackageManager.PackageInfo package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(GitFlowCompanionLauncher).Assembly);
            if (package == null || package.source != UnityEditor.PackageManager.PackageSource.Git || package.name != "com.geurts.gameforge.gitflow.companion" || package.version != "0.5.0") throw new InvalidOperationException("Actual consumer did not resolve the exact Git package.");
        }
        string executable = File.ReadAllText(Path.Combine(project, "companion-path.txt")).Trim();
        string report = Path.Combine(project, "native-selection.json");
        string data = project + "-desktop-data";
        ProcessStartInfo launch = ProjectLaunchArguments.Create(executable, project);
        if (launch.UseShellExecute || !launch.Arguments.StartsWith("--select-project ", StringComparison.Ordinal)) throw new InvalidOperationException("Launch contract differs.");
        // Only this marked fixture appends the existing hidden acceptance flags; normal menu launch has project selection alone.
        launch.Arguments += " --data-directory " + ProjectLaunchArguments.Quote(data) + " --startup-check " + ProjectLaunchArguments.Quote(report);
        using (Process process = Process.Start(launch))
        {
            if (process == null || !process.WaitForExit(30000)) throw new InvalidOperationException("Owned native smoke did not finish.");
            if (process.ExitCode != 0) throw new InvalidOperationException("Actual native startup failed: " + process.ExitCode);
        }
        Startup observed = JsonUtility.FromJson<Startup>(File.ReadAllText(report));
        if (!observed.nativeWindowCreated || !observed.milestoneFiveControlsLoaded || observed.repositoryCount != 1 || observed.unityAssemblyLoaded || !observed.codexStatus.StartsWith("Not checked", StringComparison.Ordinal) || !observed.queueStatus.Contains("startup hold true")) throw new InvalidOperationException("Selection silently ran work or did not bind the fixture repository.");
        File.WriteAllText(Path.Combine(project, "unity-smoke-result.json"), "{\"state\":\"PASSED\",\"unity\":\"" + Application.unityVersion + "\",\"gitPackage\":" + (gitPackage ? "true" : "false") + ",\"menuActions\":2,\"nativeLaunches\":1,\"modelTurns\":0,\"visualChecks\":false}");
    }

    /// <summary>Reads only the explicit native test's nonsecret independent-host status fields.</summary>
    [Serializable]
    private sealed class Startup
    {
        public bool nativeWindowCreated;
        public bool milestoneFiveControlsLoaded;
        public int repositoryCount;
        public bool unityAssemblyLoaded;
        public string codexStatus;
        public string queueStatus;
    }
}
