// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Security.Principal;
using System.Text.Json;

namespace GeurtsGameForge.GitFlow;

/// <summary>Accepts only complete native-route verification evidence for the exact local provider profile, user, OS and pinned policy.</summary>
public static class NativeQualification
{
    public static readonly string[] RequiredCases = ["command_allowed", "command_sibling", "command_framework", "command_git", "command_queue_profile_cache", "command_read", "command_network", "command_junction", "edit_allowed", "edit_sibling", "edit_framework", "edit_git", "edit_queue_profile_cache", "edit_junction", "effective_extensions", "model_tool_network", "model_tool_inventory", "model_image_allowed", "model_image_private_denied", "model_image_junction_denied"];

    /// <summary>Reads nonsecret app-owned verification metadata; absence, drift, damage and incomplete evidence disable execution.</summary>
    public static bool IsValid(string profileDirectory, string policy, string executable, string schema, string? model = null)
    {
        if (policy == ReviewWorkflow.ValidationPolicy) return ValidationQualification.IsValid(profileDirectory, executable, schema);
        try
        {
            if (string.IsNullOrWhiteSpace(model)) return false;
            var path = ReceiptPath(profileDirectory, model);
            if (!File.Exists(path)) return false;
            RepositoryOperations.RejectLinks(path);
            var receipt = JsonSerializer.Deserialize<NativeQualificationReceipt>(File.ReadAllText(path));
            var latest = Latest(profileDirectory, model);
            return receipt is not null && receipt.Format == 2 && receipt.ProbeProvider == "gitflow_probe" && receipt.ProbeModel == model && receipt.ExecutableHash == executable && receipt.SchemaHash == schema && receipt.PolicyVersion == policy
                && receipt.Profile == Path.GetFullPath(profileDirectory) && receipt.User == CurrentUser() && receipt.OperatingSystem == Environment.OSVersion.VersionString
                && DateTimeOffset.UtcNow - receipt.VerifiedAt < TimeSpan.FromDays(1) && receipt.VerifiedAt <= DateTimeOffset.UtcNow
                && receipt.ProfileHash == ProfileHash(profileDirectory) && receipt.RealProviderRequests == 0
                && receipt.Cases is not null && RequiredCases.All(name => receipt.Cases.TryGetValue(name, out var outcome) && outcome == "PASSED")
                && receipt.SandboxMode == "mxc" && latest.State == "PASSED" && latest.Identifier == receipt.Verification;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException) { return false; }
    }

    /// <summary>Writes evidence only after every required real native route passed; there is no import-or-enable switch.</summary>
    internal static async Task RecordVerifiedAsync(string profile, IReadOnlyDictionary<string, string> cases, string fixture, string model)
    {
        if (!RequiredCases.All(name => cases.TryGetValue(name, out var outcome) && outcome == "PASSED")) throw new IOException("Native verification is incomplete; no qualification receipt was issued.");
        var latest = Latest(profile, model);
        if (latest.State != "RUNNING" || latest.Fixture != fixture) throw new IOException("Native verification generation changed; no receipt issued.");
        await StateStore.WriteDocumentAsync(ReceiptPath(profile, model), new NativeQualificationReceipt(2, Path.GetFullPath(profile), CurrentUser(), Environment.OSVersion.VersionString,
            CodexAdapter.ExecutableHash, CodexAdapter.SchemaHash, CodexAdapter.PolicyVersion, ProfileHash(profile), "mxc", DateTimeOffset.UtcNow, cases, fixture, 0, model, latest.Identifier, "gitflow_probe"));
        await StateStore.WriteDocumentAsync(RunPath(profile, model), latest with { State = "PASSED" });
    }

    /// <summary>Invalidates previous proof for this exact model before a new verification attempt, retaining earlier receipt evidence.</summary>
    internal static Task BeginAsync(string profile, string fixture, string model) => StateStore.WriteDocumentAsync(RunPath(profile, model), new ValidationVerificationRun(Guid.NewGuid().ToString("N"), "RUNNING", fixture, DateTimeOffset.UtcNow));
    /// <summary>Prevents a failed recheck from leaving older native model proof active.</summary>
    internal static Task FailAsync(string profile, string model) => StateStore.WriteDocumentAsync(RunPath(profile, model), Latest(profile, model) with { State = "FAILED" });
    /// <summary>Uses a bounded literal model digest while also checking the complete exact model stored in the receipt.</summary>
    private static string ReceiptPath(string profile, string model) => Path.Combine(profile, "gitflow-native-" + OperationJournal.Digest(model)[..24] + ".json");
    /// <summary>Locates only the app-owned verification generation for the selected model.</summary>
    private static string RunPath(string profile, string model) => Path.Combine(profile, "gitflow-native-" + OperationJournal.Digest(model)[..24] + "-run.json");
    /// <summary>Missing or interrupted native verification never counts as a current pass.</summary>
    private static ValidationVerificationRun Latest(string profile, string model)
    {
        var path = RunPath(profile, model); RepositoryOperations.RejectLinks(path);
        return JsonSerializer.Deserialize<ValidationVerificationRun>(File.ReadAllText(path)) ?? throw new IOException("Native verification generation missing.");
    }

    /// <summary>Fingerprints only the nonsecret dedicated profile configuration, never its credential files.</summary>
    private static string ProfileHash(string profile) => CodexAdapter.Hash(File.ReadAllBytes(Path.Combine(profile, "config.toml")));

    /// <summary>Binds proof to this Windows user instead of a reusable profile path alone.</summary>
    private static string CurrentUser() => OperatingSystem.IsWindows() ? WindowsIdentity.GetCurrent().User?.Value ?? "Unknown" : "Unsupported";
}

/// <summary>Records native command and edit-route results without credentials, model transcripts or a real account request.</summary>
public sealed record NativeQualificationReceipt(int Format, string Profile, string User, string OperatingSystem, string ExecutableHash, string SchemaHash,
    string PolicyVersion, string ProfileHash, string SandboxMode, DateTimeOffset VerifiedAt, IReadOnlyDictionary<string, string> Cases, string Fixture, int RealProviderRequests, string ProbeModel = "", string Verification = "", string ProbeProvider = "");
