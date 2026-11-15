// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GeurtsGameForge.GitFlow;

/// <summary>Builds explicit optional Unity profiles from actual project metadata without installing, licensing or starting an Editor.</summary>
public static class UnityValidation
{
    /// <summary>Discovers exact Unity/Test Framework versions and produces only the supported isolated Edit Mode test command.</summary>
    public static ValidationProfile EditModeProfile(string candidate, string relativeProject, string editorExecutable)
    {
        var project = Project(candidate, relativeProject);
        var versionText = File.ReadAllText(Path.Combine(project, "ProjectSettings", "ProjectVersion.txt"));
        var match = Regex.Match(versionText, @"(?m)^m_EditorVersion:\s*(\S+)");
        var supported = match.Success ? Regex.Match(match.Groups[1].Value, @"^6000\.(6|7)\.(\d+)f\d+$") : Match.Empty;
        if (!supported.Success || supported.Groups[1].Value == "6" && int.Parse(supported.Groups[2].Value) < 3) throw new IOException("Unity version unsupported by the 6000.6.3f1-or-newer stable command profile; project version was preserved.");
        var editor = Path.GetFullPath(editorExecutable); RepositoryOperations.RejectLinks(editor);
        if (!File.Exists(editor) || !Directory.GetParent(editor)!.Parent!.Name.Equals(match.Groups[1].Value, StringComparison.Ordinal)) throw new IOException("Select the installed Unity.exe matching ProjectVersion.txt exactly.");
        var lockPath = Path.Combine(project, "Packages", "packages-lock.json");
        using var packageLock = JsonDocument.Parse(File.ReadAllText(lockPath));
        if (!packageLock.RootElement.GetProperty("dependencies").TryGetProperty("com.unity.test-framework", out var framework) || string.IsNullOrWhiteSpace(CodexAdapter.Text(framework, "version"))) throw new IOException("Resolved Unity Test Framework is unavailable; no dependency acquisition was attempted.");
        var manifest = Path.Combine(project, "Packages", "manifest.json");
        using var packages = JsonDocument.Parse(File.ReadAllText(manifest));
        if (!packages.RootElement.GetProperty("dependencies").TryGetProperty("com.unity.test-framework", out _)) throw new IOException("Unity tests are not configured in the actual candidate project.");
        return new("unity_editmode", "1.0.0", "unity_tests", editor,
            ["-batchmode", "-nographics", "-projectPath", "{candidate}/" + relativeProject.Replace('\\', '/'), "-runTests", "-testPlatform", "EditMode", "-testResults", "{run}/results.xml", "-logFile", "{run}/editor.log"],
            relativeProject, [Join(relativeProject, "Library"), Join(relativeProject, "Temp"), Join(relativeProject, "Logs"), Join(relativeProject, "obj")], [], "nunit", 1800, true, true, ["feature_acceptance"]);
    }

    /// <summary>Checks project-in-use and immutable version/package requirements immediately before an explicitly authorized native launch.</summary>
    internal static void Preflight(string candidate, ValidationProfile profile)
    {
        var project = Project(candidate, profile.WorkingDirectory);
        if (File.Exists(Path.Combine(project, "Temp", "UnityLockfile"))) throw new IOException("Unity project is in use; preserve the Editor and choose a fresh isolated candidate.");
        if (profile.Kind != "unity_tests") throw new IOException("Unity player build unsupported without a separately reviewed existing build entry point and structured build-result contract.");
        EditModeProfile(candidate, profile.WorkingDirectory, profile.Executable);
        // Licensing/modules/restore availability are not inferred from an installed executable. Missing native capability remains blocked.
    }

    /// <summary>Resolves an existing literal candidate project and rejects traversal or links.</summary>
    private static string Project(string candidate, string relative)
    {
        if (Path.IsPathRooted(relative)) throw new IOException("Unity project must be candidate-relative.");
        var path = Path.GetFullPath(relative, candidate); RepositoryOperations.RejectLinks(path);
        if (!AgentScope.Contains(candidate, path) || !Directory.Exists(path)) throw new IOException("Isolated candidate Unity project is unavailable."); return path;
    }

    /// <summary>Preserves candidate-relative output names without duplicating the current-directory prefix.</summary>
    private static string Join(string project, string output) => project == "." ? output : Path.Combine(project, output);
}
