// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GeurtsGameForge.GitFlow;

/// <summary>Binds one deliberate existing-runner action to exact configuration, modules, interpreter and source identities.</summary>
public sealed record PublisherControlPlan(string Identifier, string Action, string Repository, string CommonDirectory,
    string Remote, string Python, string Runner, string ConfigurationHash, string BundleHash, string PythonHash,
    string Source, string Title, string Summary, string Size, string[] Dependencies, bool ProviderUsage, string Review,
    IReadOnlyDictionary<string, string> Files);

/// <summary>Reports actual controller outcomes without claiming that launch, submission or graceful-stop intent means completed work.</summary>
public sealed record PublisherControlResult(string State, string Detail, string EvidenceDirectory, int? ProcessIdentifier = null);

/// <summary>Controls only the repository's preserved configured publisher; contains no scheduler, migration or queue-processing implementation.</summary>
public sealed class ExistingQueueControl(GitClient git, string evidenceDirectory)
{
    private static readonly string[] Required = ["GitFlowQueue.py", "GitFlowLease.py", "GitFlowRepair.py", "GitFlowModels.py", "GitFlowUnity.py", "GitFlowProcess.py", "GitFlowStorage.py", "GitFlowCapture.py", "GitFlowObserve.py", "GitFlowPublisher.py", "GitFlowDeployment.py", "GitFlowRepairWorkspace.py", "GitFlowSession.py"];

    /// <summary>Finds an existing Windows Python installation without executing it or installing dependencies.</summary>
    public static string FindPython() => (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator)
        .Select(path => Path.Combine(path.Trim('"'), "python.exe")).FirstOrDefault(File.Exists) ?? "";

    /// <summary>Prepares an action from ordinary bounded local files; reviewing never imports Python modules, changes a stop marker or contacts a provider.</summary>
    public async Task<PublisherControlPlan> ReviewAsync(string repository, ApplicationPreferences preferences, string python,
        string action, string title = "", string summary = "", string size = "patch", string[]? dependencies = null, CancellationToken cancellationToken = default)
    {
        if (action is not ("submit" or "request-stop" or "resume-service" or "start-service")) throw new InvalidOperationException("Unsupported publisher action. Cancellation/retry/configuration changes are not inferred.");
        var root = await git.ResolveRepositoryAsync(repository, preferences, cancellationToken);
        var common = await GitValueAsync(root, preferences, ["rev-parse", "--path-format=absolute", "--git-common-dir"], cancellationToken);
        var configPath = Path.Combine(common, "gameforge_queue", "configuration.json");
        using var document = ReadDocument(configPath, out var configHash); var config = document.RootElement;
        if (config.GetProperty("schema").GetInt32() != 1) throw new IOException("Unsupported publisher configuration; preserve it for its owner.");
        var runner = config.GetProperty("runner").GetString() ?? "";
        var workspace = config.GetProperty("workspace_root").GetString() ?? "";
        var remote = config.GetProperty("remote").GetString() ?? "";
        if (!Regex.IsMatch(remote, "^[A-Za-z0-9_][A-Za-z0-9_.-]{0,63}$")) throw new IOException("Unsupported configured remote name.");
        if (!Path.IsPathFullyQualified(python) || !File.Exists(python)) throw new IOException("Select an existing absolute python.exe. Queue inspection needs no Python.");
        RepositoryOperations.RejectLinks(python); RepositoryOperations.RejectLinks(runner);
        if (!Path.IsPathFullyQualified(runner) || Path.GetFileName(runner) != "GitFlowQueue.py") throw new IOException("Configured publisher entry is unavailable.");
        var folder = Path.GetDirectoryName(runner)!;
        var files = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var path in Directory.GetFiles(folder, "GitFlow*.py")) { RepositoryOperations.RejectLinks(path); files[path] = Hash(path); }
        if (Required.Any(name => !files.ContainsKey(Path.Combine(folder, name)))) throw new IOException("Configured publisher bundle is incomplete; no runner was adopted or upgraded.");
        var hashes = files.ToDictionary(pair => Path.GetFileName(pair.Key), pair => pair.Value.ToLowerInvariant());
        var canonical = JsonSerializer.Serialize(new SortedDictionary<string, string>(hashes, StringComparer.Ordinal), new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }).Replace("\r\n", "\n", StringComparison.Ordinal) + "\n";
        var bundleHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical))).ToLowerInvariant();
        if (bundleHash != config.GetProperty("runner_hash").GetString()) throw new IOException("Configured publisher module identity differs. Recorded " + config.GetProperty("runner_hash").GetString() + "; observed " + bundleHash + ". Preserve the deployment and use its stopped-owner upgrade procedure.");
        var manifestPath = Path.Combine(folder, "deployment.json");
        string manifestHash;
        using (var manifest = ReadDocument(manifestPath, out manifestHash))
        {
            var value = manifest.RootElement;
            if (value.GetProperty("schema").GetInt32() != 1 || value.GetProperty("runner_hash").GetString() != bundleHash ||
                value.GetProperty("source_runner").GetString() != config.GetProperty("runner_source").GetString() ||
                value.GetProperty("files").EnumerateObject().Count() != hashes.Count || value.GetProperty("files").EnumerateObject().Any(pair => !hashes.TryGetValue(pair.Name, out var hash) || hash != pair.Value.GetString()))
                throw new IOException("Configured publisher deployment manifest is incompatible; preserve it.");
        }
        if (!Path.GetFullPath(folder).StartsWith(Path.TrimEndingDirectorySeparator(Path.GetFullPath(workspace)) + Path.DirectorySeparatorChar + "Runner" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new IOException("Configured publisher is outside its reserved immutable deployment.");
        var ownerPath = Path.Combine(workspace, "ownership.json");
        string ownerHash;
        using (var owner = ReadDocument(ownerPath, out ownerHash))
            if (!JsonElement.DeepEquals(config, owner.RootElement)) throw new IOException("Publisher workspace ownership marker differs; no ownership was acquired.");
        var remoteUrl = await GitValueAsync(root, preferences, ["remote", "get-url", remote], cancellationToken);
        if (remoteUrl != config.GetProperty("remote_url").GetString()) throw new IOException("Configured remote changed; owner reconciliation is required.");
        var source = action == "submit" ? await GitValueAsync(root, preferences, ["rev-parse", "HEAD"], cancellationToken) : "";
        if (action == "submit" && (title.Trim().Length == 0 || summary.Trim().Length == 0 || size is not ("patch" or "minor" or "major"))) throw new IOException("Supply title, summary and patch/minor/major scope for the exact committed source.");
        dependencies ??= [];
        if (dependencies.Any(value => !Regex.IsMatch(value, "^request_[0-9a-f]{40}$"))) throw new IOException("Dependencies must be existing exact request IDs.");
        if (new[] { title, summary }.Any(value => DiagnosticLog.Redact(value) != value)) throw new IOException("Remove credentials from request text.");
        files[configPath] = configHash; files[ownerPath] = ownerHash; files[manifestPath] = manifestHash;
        var provider = action is "start-service" or "submit" && config.TryGetProperty("policy", out var policy) && policy.TryGetProperty("repair", out var repair) && repair.TryGetProperty("enabled", out var enabled) && enabled.ValueKind == JsonValueKind.True;
        var consequence = action switch
        {
            "submit" => "Publish one idempotent request for the exact source commit to the existing remote queue. No staging, commit or main merge. An already-running publisher may immediately process it under its current policy.",
            "request-stop" => "Write the existing runner's graceful stop request. The current owned request may finish and publish before shutdown. This is not immediate cancellation or stopped-owner proof.",
            "resume-service" => "Ask the existing runner to clear a proven stopped-owner marker under its service/processor locks. This alone does not start work or retry blocked requests.",
            _ => "Launch only the configured existing publisher service. Its native service lock and shared Git lease retain authority. It can validate, merge and publish under its preserved policy; it continues after this app exits. A live owner refuses a duplicate service."
        };
        var review = $"Action: {action}\nRepository: {root}\nCommon Git directory: {common}\nRemote: {remote}\nWorkspace: {workspace}\nRunner: {runner}\nVerified module bundle: {bundleHash}\nPython: {python}\nConfiguration: {files[configPath]}\n{consequence}\n";
        if (action == "submit") review += $"Source: {source}\nRequest: request_{source}\nTitle: {title}\nSummary: {summary}\nScope: {size}\nDependencies: {string.Join(", ", dependencies)}\nUncommitted files are excluded; no automatic capture or commit.\n";
        if (provider)
        {
            var repairPolicy = config.GetProperty("policy").GetProperty("repair");
            review += "Configured automatic provider repair is enabled for this repository content. Primary model: " + DiagnosticLog.Redact(repairPolicy.TryGetProperty("model", out var model) ? model.ToString() : "unknown") + "; reasoning: " + DiagnosticLog.Redact(repairPolicy.TryGetProperty("effort", out var effort) ? effort.ToString() : "unknown") + "; configured repair window seconds: " + (repairPolicy.TryGetProperty("window_seconds", out var window) ? window.ToString() : "unknown") + ". The entire preserved policy, including any existing fallback choices, is bound by the configuration identity above. Separate explicit account/workspace and usage acknowledgement is required; credentials remain with that publisher. Costs and entitlement are not verified here.\n";
        }
        return new(Guid.NewGuid().ToString("N"), action, root, common, remote, python, runner, files[configPath], bundleHash, Hash(python), source, title, summary, size, dependencies, provider, review, files);
    }

    /// <summary>Revalidates one reviewed action and invokes the verified owner's API once; persistent service lifetime belongs to that owner.</summary>
    public async Task<PublisherControlResult> ExecuteAsync(PublisherControlPlan plan, ApplicationPreferences preferences,
        bool confirmed, string providerAccount = "", bool providerUsageConfirmed = false, CancellationToken cancellationToken = default)
    {
        if (!confirmed) throw new IOException("Approve the exact displayed publisher action first.");
        if (plan.ProviderUsage && (!providerUsageConfirmed || string.IsNullOrWhiteSpace(providerAccount))) throw new IOException("Name and explicitly approve the existing publisher's configured provider account/workspace and usage, or use its existing operator route.");
        if (Hash(plan.Python) != plan.PythonHash) throw new IOException("Python changed after review.");
        var current = await ReviewAsync(plan.Repository, preferences, plan.Python, plan.Action, plan.Title, plan.Summary, plan.Size, plan.Dependencies, cancellationToken);
        if (current.ProviderUsage != plan.ProviderUsage) throw new IOException("Provider usage policy changed; review again.");
        if (current.CommonDirectory != plan.CommonDirectory || current.Source != plan.Source || current.BundleHash != plan.BundleHash || current.ConfigurationHash != plan.ConfigurationHash || !current.Files.OrderBy(pair => pair.Key).SequenceEqual(plan.Files.OrderBy(pair => pair.Key)))
            throw new IOException("Publisher inputs changed after review; review again. No action was dispatched.");
        // Deny module/config replacement throughout short dispatch. Never hold service/processor/lease locks ourselves.
        var locks = new List<FileStream>();
        try
        {
            foreach (var pair in plan.Files)
            {
                var stream = new FileStream(pair.Key, FileMode.Open, FileAccess.Read, FileShare.Read); locks.Add(stream);
                if (Convert.ToHexString(SHA256.HashData(stream)) != pair.Value) throw new IOException("Publisher input changed while acquiring reviewed files.");
            }
            var directory = Path.Combine(evidenceDirectory, plan.Identifier);
            if (directory.Length + 60 >= 260) throw new IOException("Select a shorter application data directory.");
            Directory.CreateDirectory(directory);
            using (new FileStream(Path.Combine(directory, "dispatched.once"), FileMode.CreateNew, FileAccess.Write, FileShare.None)) { }
            var bridgePath = Path.Combine(directory, "PublisherBridge.py");
            using (var resource = typeof(ExistingQueueControl).Assembly.GetManifestResourceStream("GitFlow.Core.PublisherBridge.py") ?? throw new IOException("Publisher bridge missing."))
            await using (var output = new FileStream(bridgePath, FileMode.CreateNew, FileAccess.Write, FileShare.None)) await resource.CopyToAsync(output, cancellationToken);
            var planPath = Path.Combine(directory, "review.json");
            await File.WriteAllTextAsync(planPath, JsonSerializer.Serialize(new { plan, providerAccount = DiagnosticLog.Redact(providerAccount), providerUsageConfirmed }), cancellationToken);
            var start = new ProcessStartInfo(plan.Python) { WorkingDirectory = directory, UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = plan.Action != "start-service", RedirectStandardError = plan.Action != "start-service" };
            foreach (var name in start.Environment.Keys.Where(key => key.StartsWith("PYTHON", StringComparison.OrdinalIgnoreCase) || key.StartsWith("GIT_", StringComparison.OrdinalIgnoreCase)).ToArray()) start.Environment.Remove(name);
            start.Environment["GIT_TERMINAL_PROMPT"] = "0"; start.Environment["GCM_INTERACTIVE"] = "Never"; start.Environment["GIT_EDITOR"] = "false"; start.Environment["GIT_SEQUENCE_EDITOR"] = "false";
            foreach (var argument in new[] { "-I", "-S", "-B", bridgePath, planPath }) start.ArgumentList.Add(argument);
            cancellationToken.ThrowIfCancellationRequested();
            if (plan.Action == "start-service")
            {
                using var service = Process.Start(start) ?? throw new IOException("Publisher service launch failed.");
                service.StandardInput.Close();
                // Do not put an existing persistent service in a kill-on-window-close job or kill it when a UI wait ends.
                await Task.Delay(1000, CancellationToken.None);
                if (service.HasExited) return new("LAUNCH_EXITED", "Existing service exited/refused launch (exit " + service.ExitCode + "). Inspect retained outcome; no retry was started.", directory, service.Id);
                return new("LAUNCH_REQUESTED", "Existing publisher launch requested. PID is not ownership/health proof; inspect its actual queue status. Closing this app leaves it running.", directory, service.Id);
            }
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken); timeout.CancelAfter(TimeSpan.FromSeconds(60));
            using var process = new OwnedChildProcess(start); process.Start(); process.StandardInput.Close();
            var outputTask = ReadBoundedAsync(process.StandardOutput, timeout.Token); var errorTask = ReadBoundedAsync(process.StandardError, timeout.Token);
            try { await process.WaitForExitAsync(timeout.Token); await process.ConfirmStoppedAsync(); await Task.WhenAll(outputTask, errorTask); }
            catch { process.Kill(true); await process.WaitForExitAsync(CancellationToken.None); await process.ConfirmStoppedAsync(); throw new IOException("Publisher action interrupted; effects may have completed. Inspect the same request/owner before any new action; no automatic retry."); }
            var resultPath = Path.Combine(directory, "outcome.json");
            if (process.ExitCode != 0 || !File.Exists(resultPath)) throw new IOException("Publisher action failed (exit " + process.ExitCode + "). Evidence retained at " + directory + "; no automatic retry.");
            using var result = ReadDocument(resultPath);
            return new(result.RootElement.GetProperty("state").GetString() ?? "UNKNOWN", DiagnosticLog.Redact(result.RootElement.GetProperty("detail").GetString() ?? ""), directory);
        }
        finally { foreach (var stream in locks) stream.Dispose(); }
    }

    /// <summary>Drains bounded public controller output; raw backend diagnostics stay in its local evidence file.</summary>
    private static async Task ReadBoundedAsync(StreamReader reader, CancellationToken cancellationToken)
    {
        var buffer = new char[4096]; var count = 0;
        while (await reader.ReadAsync(buffer, cancellationToken) is var read && read > 0) { count += read; if (count > 1024 * 1024) throw new IOException("Publisher controller output exceeded its bound."); }
    }

    /// <summary>Reads a bounded ordinary JSON file without executing configured paths.</summary>
    private static JsonDocument ReadDocument(string path)
        => ReadDocument(path, out _);

    /// <summary>Binds parsed metadata to the hash of those same captured bytes, even if the owner atomically replaces its file.</summary>
    private static JsonDocument ReadDocument(string path, out string hash)
    {
        RepositoryOperations.RejectLinks(path);
        if (new FileInfo(path).Length > 1024 * 1024) throw new IOException("Publisher metadata exceeds its one MiB bound.");
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var memory = new MemoryStream(); stream.CopyTo(memory);
        if (memory.Length > 1024 * 1024) throw new IOException("Publisher metadata grew beyond its bound.");
        var bytes = memory.ToArray(); hash = Convert.ToHexString(SHA256.HashData(bytes));
        var offset = bytes.AsSpan().StartsWith(new byte[] { 239, 187, 191 }) ? 3 : 0;
        return JsonDocument.Parse(bytes.AsMemory(offset), new JsonDocumentOptions { MaxDepth = 64 });
    }

    /// <summary>Obtains one literal Git identity while withholding content-bearing output.</summary>
    private async Task<string> GitValueAsync(string root, ApplicationPreferences preferences, string[] arguments, CancellationToken cancellationToken)
    {
        var value = await git.RunAsync(root, preferences, arguments, cancellationToken, new(SensitiveOutput: true));
        if (value.ExitCode != 0) throw new IOException("Publisher review could not resolve " + arguments[0] + ".");
        return value.StandardOutput.TrimEnd('\r', '\n');
    }

    /// <summary>Fingerprints the actual executable or metadata bytes used by one current review.</summary>
    private static string Hash(string path) { using var stream = File.OpenRead(path); return Convert.ToHexString(SHA256.HashData(stream)); }
}
