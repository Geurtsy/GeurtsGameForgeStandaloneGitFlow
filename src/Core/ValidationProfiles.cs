// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
namespace GeurtsGameForge.GitFlow;

/// <summary>Builds supported structured no-network profiles for both desktop controls and developer callers.</summary>
public static class ValidationProfiles
{
    /// <summary>Selects an actual candidate project without allowing shell text, restore or undeclared output/resource scopes.</summary>
    public static ValidationProfile DotnetTests(string candidate, string relativeProject, string executable, string[] resources)
    {
        if (Path.IsPathRooted(relativeProject)) throw new IOException("Use a candidate-relative .csproj.");
        var project = Path.GetFullPath(relativeProject, candidate); RepositoryOperations.RejectLinks(project);
        if (!AgentScope.Contains(candidate, project) || !File.Exists(project) || !project.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase)) throw new IOException("Choose an existing candidate-relative .csproj.");
        var parent = Path.GetRelativePath(candidate, Path.GetDirectoryName(project)!);
        return new("dotnet_tests", "1.0.0", "native_tests", executable,
            ["test", relativeProject, "--no-restore", "-warnaserror", "--logger", "trx;LogFileName=results.trx", "--results-directory", "{run}"], ".",
            [Path.Combine(parent, "bin"), Path.Combine(parent, "obj")], resources, "trx", 900, true, true, ["feature_acceptance", "sensitive_content_review"]);
    }
}
