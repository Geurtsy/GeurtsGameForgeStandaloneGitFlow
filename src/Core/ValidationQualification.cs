// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsFolderStructureTechnique.md.
using System.Security.Principal;
using System.Text.Json;

namespace GeurtsGameForge.GitFlow;

/// <summary>Qualifies only the actual M5 command route, independently of model/edit-route qualification and without account usage.</summary>
internal static class ValidationQualification
{
    internal static readonly string[] RequiredCases = ["candidate_read", "run_write", "declared_output_write", "candidate_write_denied", "source_write_denied", "git_write_denied", "linked_git_write_denied", "queue_write_denied", "profile_write_denied", "coordinator_write_denied", "private_read_denied", "outside_write_denied", "junction_read_denied", "junction_write_denied", "environment", "network_ipv4", "network_ipv6", "timeout_stop", "cancel_stop", "effective_extensions"];

    /// <summary>Refuses absent, altered, stale or differently scoped proof; M4 receipts never unlock M5 validators.</summary>
    internal static bool IsValid(string profile, string executable, string schema)
    {
        try
        {
            var path = Path.Combine(profile, "gitflow-validation-qualification.json"); RepositoryOperations.RejectLinks(path);
            if (!File.Exists(path)) return false;
            var receipt = JsonSerializer.Deserialize<ValidationQualificationReceipt>(File.ReadAllText(path));
            var latest = Latest(profile);
            return receipt is not null && receipt.Format == 2 && receipt.Profile == Path.GetFullPath(profile) && receipt.User == CurrentUser()
                && receipt.OperatingSystem == Environment.OSVersion.VersionString && receipt.ExecutableHash == executable && receipt.SchemaHash == schema
                && receipt.Policy == ReviewWorkflow.ValidationPolicy && receipt.ContractHash == ValidationSandbox.ContractHash && receipt.ProfileHash == ProfileHash(profile)
                && receipt.VerifiedAt <= DateTimeOffset.UtcNow && DateTimeOffset.UtcNow - receipt.VerifiedAt < TimeSpan.FromDays(1)
                && receipt.RealProviderRequests == 0 && receipt.Cases is not null && Complete(receipt.Cases) && latest.State == "PASSED" && latest.Identifier == receipt.Verification;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException) { return false; }
    }

    /// <summary>Persists only a complete current pinned-contract verification; incomplete/evaluation runs cannot issue receipts.</summary>
    internal static Task RecordVerifiedAsync(string profile, IReadOnlyDictionary<string, string> cases, string fixture)
    {
        if (!Complete(cases)) throw new IOException("Validation sandbox verification incomplete; no qualification receipt issued.");
        return FinishVerifiedAsync(profile, cases, fixture);
    }

    /// <summary>Invalidates earlier qualification before a new run, retaining its receipt rather than deleting evidence.</summary>
    internal static Task BeginAsync(string profile, string fixture) => StateStore.WriteDocumentAsync(LatestPath(profile), new ValidationVerificationRun(Guid.NewGuid().ToString("N"), "RUNNING", fixture, DateTimeOffset.UtcNow));

    /// <summary>Records incomplete/failing verification so an older passing receipt cannot remain enabled after a failed recheck.</summary>
    internal static Task FailAsync(string profile) => StateStore.WriteDocumentAsync(LatestPath(profile), Latest(profile) with { State = "FAILED" });

    /// <summary>Publishes matching receipt and final run marker in fail-closed order after all actual checks.</summary>
    private static async Task FinishVerifiedAsync(string profile, IReadOnlyDictionary<string, string> cases, string fixture)
    {
        var latest = Latest(profile);
        if (latest.State != "RUNNING" || latest.Fixture != fixture) throw new IOException("Validation verification ownership changed; no receipt issued.");
        await StateStore.WriteDocumentAsync(Path.Combine(profile, "gitflow-validation-qualification.json"), new ValidationQualificationReceipt(2, Path.GetFullPath(profile), CurrentUser(), Environment.OSVersion.VersionString,
            CodexAdapter.ExecutableHash, CodexAdapter.SchemaHash, ReviewWorkflow.ValidationPolicy, ValidationSandbox.ContractHash, ProfileHash(profile), DateTimeOffset.UtcNow, cases, fixture, 0, latest.Identifier));
        await StateStore.WriteDocumentAsync(LatestPath(profile), latest with { State = "PASSED" });
    }

    /// <summary>Reads the current verification generation; missing/damaged state never means qualified.</summary>
    private static ValidationVerificationRun Latest(string profile)
    {
        var path = LatestPath(profile); RepositoryOperations.RejectLinks(path);
        return JsonSerializer.Deserialize<ValidationVerificationRun>(File.ReadAllText(path)) ?? throw new IOException("Missing verification run identity.");
    }
    /// <summary>Locates only nonsecret app-owned qualification state in the dedicated provider profile.</summary>
    private static string LatestPath(string profile) => Path.Combine(profile, "gitflow-validation-verification.json");

    /// <summary>Requires actual passing observations for every case rather than treating missing or skipped checks as success.</summary>
    private static bool Complete(IReadOnlyDictionary<string, string> cases) => RequiredCases.All(name => cases.TryGetValue(name, out var value) && value == "PASSED");
    /// <summary>Includes only the nonsecret reviewed configuration in the receipt identity.</summary>
    private static string ProfileHash(string profile) => CodexAdapter.Hash(File.ReadAllBytes(Path.Combine(profile, "config.toml")));
    /// <summary>Prevents qualification reuse by another Windows account.</summary>
    private static string CurrentUser() => OperatingSystem.IsWindows() ? WindowsIdentity.GetCurrent().User?.Value ?? "Unknown" : "Unsupported";
}

/// <summary>Retains command-only native proof, including the exact shared policy/environment/termination contract.</summary>
internal sealed record ValidationQualificationReceipt(int Format, string Profile, string User, string OperatingSystem, string ExecutableHash, string SchemaHash,
    string Policy, string ContractHash, string ProfileHash, DateTimeOffset VerifiedAt, IReadOnlyDictionary<string, string> Cases, string Fixture, int RealProviderRequests, string Verification);

/// <summary>Retains the last verification generation; interrupted/failed rechecks disable earlier receipts.</summary>
internal sealed record ValidationVerificationRun(string Identifier, string State, string Fixture, DateTimeOffset StartedAt);
