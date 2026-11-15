// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace GeurtsGameForge.GitFlow;

/// <summary>Implements the version-pinned official stdio adapter without copying credentials or choosing fallback providers.</summary>
public sealed partial class CodexAdapter
{
    public const string ToolVersion = "codex-cli 0.168.0";
    public const string ExecutableHash = "AD8296F7D95EEA56BC4BAB33CEF025EB000340A7252DDB83DD41041EBCC65D0B";
    public const string SchemaHash = "4040E8389938E24430FCB123529767359B787A18DED97A70750CD5BB1FD5FDB2";
    public const string PolicyVersion = "gitflow-m4-policy-3";
    public string ProfileDirectory { get; }
    public CodexConnection? Connection { get; private set; }
    public string ConnectionFailure { get; private set; } = "";
    internal Func<ProcessStartInfo>? FixtureProcess;
    internal bool FixtureQualified;
    internal bool EvaluateNewContract;
    private string SelectedToolVersion => EvaluateNewContract ? "codex-cli 0.168.0" : ToolVersion;
    private string SelectedExecutableHash => EvaluateNewContract ? "AD8296F7D95EEA56BC4BAB33CEF025EB000340A7252DDB83DD41041EBCC65D0B" : ExecutableHash;
    private readonly SemaphoreSlim _accountGate = new(1, 1);
    private bool _executing;
    private const string ProfileConfiguration = """
        cli_auth_credentials_store = "file"
        approval_policy = "on-request"
        approvals_reviewer = "user"
        default_permissions = ":read-only"
        web_search = "disabled"
        [windows]
        sandbox = "mxc"
        [features]
        apps = false
        hooks = false
        plugins = false
        remote_plugin = false
        multi_agent = false
        multi_agent_v2 = false
        memories = false
        skill_search = false
        skill_mcp_dependency_install = false
        browser_use = false
        computer_use = false
        image_generation = false
        goals = false
        shell_snapshot = false
        """;
    internal static readonly string[] DisabledFeatures = ["apps", "hooks", "plugins", "remote_plugin", "multi_agent", "multi_agent_v2", "memories", "skill_search", "skill_mcp_dependency_install", "browser_use", "computer_use", "image_generation", "goals", "guardian_approval", "shell_snapshot", "in_app_updates"];

    /// <summary>Chooses a dedicated provider-owned profile outside repositories; construction performs no provider calls.</summary>
    public CodexAdapter(string directory)
    {
        QueueStore.ValidateLocation(directory);
        ProfileDirectory = Path.GetFullPath(directory);
    }

    /// <summary>Builds a sanitized child environment and refuses version drift before any App Server request.</summary>
    internal async Task<ProcessStartInfo> StartInfoAsync(CodexSettings settings, CancellationToken cancellationToken)
    {
        if (FixtureProcess is not null) return FixtureProcess();
        var executable = Path.GetFullPath(settings.Executable);
        if (!File.Exists(executable) || !string.Equals(Path.GetExtension(executable), ".exe", StringComparison.OrdinalIgnoreCase)) throw new IOException("Select the installed official codex.exe; scripts and PATH fallbacks are unsupported.");
        if (Hash(File.ReadAllBytes(executable)) != SelectedExecutableHash) throw new IOException("Codex executable differs from the pinned contract. Requalification required; no fallback.");
        Directory.CreateDirectory(ProfileDirectory);
        RepositoryOperations.RejectLinks(ProfileDirectory);
        var configuration = Path.Combine(ProfileDirectory, "config.toml");
        var text = ProfileConfiguration.Replace("\r\n", "\n");
        var legacy = text.Replace("default_permissions = \":read-only\"", "sandbox_mode = \"read-only\"");
        if (File.Exists(configuration) && File.ReadAllText(configuration).Replace("\r\n", "\n").Trim() == legacy.Trim())
        {
            // Upgrade only the exact old application-owned nonsecret configuration, retaining the original bytes.
            var backup = configuration + ".0.4.0.backup";
            if (!File.Exists(backup)) File.Copy(configuration, backup);
            File.WriteAllText(configuration, text, new UTF8Encoding(false));
        }
        if (File.Exists(configuration) && File.ReadAllText(configuration).Replace("\r\n", "\n").Trim() != text.Trim()) throw new IOException("Dedicated Codex profile configuration changed. Inspect it; GitFlow will not overwrite external settings.");
        if (!File.Exists(configuration)) File.WriteAllText(configuration, text, new UTF8Encoding(false));
        foreach (var name in new[] { "AGENTS.md", "AGENTS.override.md", "hooks.json", "plugins", "mcp.json", "rules" })
            if (File.Exists(Path.Combine(ProfileDirectory, name)) || Directory.Exists(Path.Combine(ProfileDirectory, name))) throw new IOException("Unexpected instructions/extensions in the dedicated provider profile: " + name);
        var skillRoot = Path.Combine(ProfileDirectory, "skills");
        if (Directory.Exists(skillRoot) && Directory.EnumerateFileSystemEntries(skillRoot).Any(path => Path.GetFileName(path) != ".system")) throw new IOException("Custom skills exist in the dedicated profile; review them separately.");
        var start = new ProcessStartInfo(executable) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = ProfileDirectory };
        start.Environment.Clear();
        foreach (var key in new[] { "SystemRoot", "SystemDrive", "WINDIR", "COMSPEC", "PATH", "PATHEXT", "USERPROFILE", "LOCALAPPDATA", "APPDATA", "TEMP", "TMP", "HOMEDRIVE", "HOMEPATH", "PROGRAMFILES", "PROGRAMFILES(X86)", "PROGRAMDATA" })
            if (Environment.GetEnvironmentVariable(key) is { } value) start.Environment[key] = value;
        start.Environment["CODEX_HOME"] = ProfileDirectory;
        var version = new ProcessStartInfo(executable) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = ProfileDirectory };
        version.Environment.Clear(); foreach (var entry in start.Environment) version.Environment[entry.Key] = entry.Value;
        version.ArgumentList.Add("--version");
        using (var child = new OwnedChildProcess(version))
        {
            child.Start();
            var output = child.StandardOutput.ReadToEndAsync(cancellationToken);
            var error = child.StandardError.ReadToEndAsync(cancellationToken);
            try { await child.WaitForExitAsync(cancellationToken).WaitAsync(TimeSpan.FromSeconds(10), cancellationToken); }
            catch { await child.ConfirmStoppedAsync(true); throw; }
            await child.ConfirmStoppedAsync();
            if ((await output).Trim() != SelectedToolVersion || child.ExitCode != 0) throw new IOException("Codex version check failed; adapter disabled.");
            await error;
        }
        foreach (var argument in new[] { "app-server", "--listen", "stdio://", "--strict-config" }) start.ArgumentList.Add(argument);
        // The CLI seeds bundled skills in a new provider home. Disable those paths in this child, without deleting them or changing another client.
        var systemSkills = Path.Combine(skillRoot, ".system");
        var disabledSkills = new List<string>();
        if (Directory.Exists(systemSkills))
        foreach (var path in Directory.EnumerateFiles(systemSkills, "SKILL.md", SearchOption.AllDirectories))
        {
            RepositoryOperations.RejectLinks(path);
            if (disabledSkills.Count >= 128) throw new IOException("Bundled skill inventory exceeds the supported bound.");
            disabledSkills.Add("{path=" + JsonSerializer.Serialize(path) + ",enabled=false}");
        }
        foreach (var setting in DisabledFeatures.Select(name => "features." + name + "=false").Append("skills.config=[" + string.Join(',', disabledSkills) + "]")) { start.ArgumentList.Add("-c"); start.ArgumentList.Add(setting); }
        return start;
    }

    /// <summary>Initializes exactly one owned connection with only the required beta permission-profile surface opted in.</summary>
    internal async Task<AppServerTransport> OpenAsync(CodexSettings settings, CancellationToken cancellationToken = default, AgentConsent? consent = null)
    {
        var start = await StartInfoAsync(settings, cancellationToken);
        if (consent is not null && FixtureProcess is null) ApplyPolicy(start, consent);
        var transport = new AppServerTransport(start);
        try
        {
            var result = await transport.RequestAsync("initialize", new { clientInfo = new { name = "geurts_gitflow", title = "Geurts Game Forge GitFlow", version = "0.6.1" }, capabilities = new { experimentalApi = true } }, cancellationToken);
            if (!result.TryGetProperty("userAgent", out _)) throw new AppServerException("Unrecognized initialize response.");
            await transport.NotifyAsync("initialized", cancellationToken: cancellationToken);
            return transport;
        }
        catch { await transport.DisposeAsync(); throw; }
    }

    /// <summary>Materializes the same explicit native profile for production connections and controlled real-executable verification.</summary>
    internal static void ApplyPolicy(ProcessStartInfo start, AgentConsent consent)
    {
        var roots = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { [consent.Workspace] = "read", [consent.TaskArea] = "write" };
        foreach (var path in consent.ProtectedPaths) roots[path] = consent.DeniedReadPaths?.Contains(path, StringComparer.OrdinalIgnoreCase) == true ? "deny" : "read";
        // CLI override paths split on dots literally. Put quoted filesystem keys inside a TOML value, not in the override path.
        var filesystem = "{\":minimal\"=\"read\"," + string.Join(',', roots.Select(pair => JsonSerializer.Serialize(pair.Key) + "=" + JsonSerializer.Serialize(pair.Value))) + "}";
        foreach (var setting in new[] { "default_permissions=\"gitflow-task\"", "permissions.gitflow-task={filesystem=" + filesystem + ",network={enabled=false}}" })
        { start.ArgumentList.Add("-c"); start.ArgumentList.Add(setting); }
    }

    /// <summary>Explicitly checks local authentication, sandbox readiness and the actual paginated model catalogue without inference.</summary>
    public async Task<CodexConnection> CheckAsync(CodexSettings settings, CancellationToken cancellationToken = default)
    {
        if (!await _accountGate.WaitAsync(0, cancellationToken)) throw new IOException("Provider profile is in use; finish or cancel its current action first.");
        try
        {
            if (_executing) throw new IOException("An agent attempt owns this profile; account checks/changes must wait.");
            using var profileFile = AcquireProfileFile();
            Connection = null; ConnectionFailure = "";
            await using var transport = await OpenAsync(settings, cancellationToken);
            var account = await transport.RequestAsync("account/read", new { refreshToken = false }, cancellationToken);
            var identity = AccountIdentity(account);
            var sandbox = await transport.RequestAsync("windowsSandbox/readiness", new { }, cancellationToken);
            var requirements = await transport.RequestAsync("configRequirements/read", new { }, cancellationToken);
            var models = new List<CodexModel>(); var cursors = new HashSet<string>(); string? cursor = null;
            do
            {
                var page = await transport.RequestAsync("model/list", new { cursor, limit = 100, includeHidden = false }, cancellationToken);
                foreach (var item in page.GetProperty("data").EnumerateArray())
                {
                    if (models.Count >= 1000) throw new AppServerException("Model catalogue exceeded the supported bound.");
                    models.Add(new(item.GetProperty("model").GetString()!, item.GetProperty("displayName").GetString()!, item.GetProperty("supportedReasoningEfforts").EnumerateArray().Select(value => value.GetProperty("reasoningEffort").GetString()!).ToArray(), item.GetProperty("defaultReasoningEffort").GetString()!));
                }
                cursor = Text(page, "nextCursor");
                if (cursor is not null && !cursors.Add(cursor)) throw new AppServerException("Model catalogue cursor repeated.");
            } while (cursor is not null);
            var readiness = sandbox.GetProperty("status").GetString()!;
            var required = requirements.TryGetProperty("requirements", out var value) && value.ValueKind != JsonValueKind.Null;
            Connection = new(identity.Reference.Length == 0 ? "SIGNED_OUT" : "AUTHENTICATED", SelectedToolVersion, identity.Reference, identity.Mode, "Unknown: workspace identity not exposed by this contract", models.ToArray(), readiness,
                required ? "Managed requirements present: execution qualification required" : "Catalogue is availability metadata; entitlement is not verified by a model turn", DateTimeOffset.UtcNow, SelectedExecutableHash, EvaluateNewContract ? "4040E8389938E24430FCB123529767359B787A18DED97A70750CD5BB1FD5FDB2" : SchemaHash);
            return Connection;
        }
        catch (Exception exception) { Connection = null; ConnectionFailure = DiagnosticLog.Redact(exception.Message); throw; }
        finally { _accountGate.Release(); }
    }

    /// <summary>Reduces provider-owned account status to a nonsecret reference without touching credential files.</summary>
    internal static (string Reference, string Mode) AccountIdentity(JsonElement response)
    {
        var account = response.GetProperty("account");
        if (account.ValueKind == JsonValueKind.Null) return ("", "Signed out");
        var mode = account.GetProperty("type").GetString()!;
        if (mode != "chatgpt") return ("", "Unsupported auth mode: " + mode);
        var email = Text(account, "email"); var plan = Text(account, "planType");
        if (string.IsNullOrWhiteSpace(email)) return ("", "ChatGPT account identity unavailable");
        return ("chatgpt:" + Hash(Encoding.UTF8.GetBytes(email.Trim().ToLowerInvariant() + "|" + plan)), mode);
    }

    /// <summary>Returns the deliberate execution gate; no setting can turn unverified native protection into permission.</summary>
    public string ExecutionBlocker(CodexSettings settings, AgentConsent? consent = null)
    {
        if (EvaluateNewContract) return "Side-by-side evaluation is metadata/native-fixture only; production dispatch is disabled for this contract";
        var connection = Connection;
        if (ConnectionFailure.Length > 0) return "Codex status check failed: " + ConnectionFailure;
        if (connection is null) return "Check Codex authentication/models explicitly first";
        if (connection.State != "AUTHENTICATED") return "Codex is signed out or account identity is unsupported";
        if (DateTimeOffset.UtcNow - connection.ObservedAt > TimeSpan.FromMinutes(10)) return "Refresh stale Codex account/model status";
        var modelSelection = consent?.Model ?? settings.DefaultModel; var reasoningSelection = consent?.Reasoning ?? settings.DefaultReasoning;
        if (!connection.Models.Any(model => model.Identifier == modelSelection && model.Reasoning.Contains(reasoningSelection))) return "Selected model/reasoning is unavailable; choose from the actual catalogue";
        if (connection.SandboxStatus != "ready") return "Windows Codex sandbox: " + connection.SandboxStatus + "; explicit provider setup/qualification required";
        if (!(FixtureProcess is not null && FixtureQualified) && !NativeQualification.IsValid(ProfileDirectory, PolicyVersion, ExecutableHash, SchemaHash, modelSelection)) return "Native shell AND native file-edit scope isolation has not been qualified for this executable/profile/policy and exact selected model. Run explicit sandbox verification; no bypass is available";
        if (consent is not null && (consent.AccountReference != connection.AccountReference || consent.ExecutableHash != connection.ExecutableHash || consent.SchemaHash != connection.SchemaHash)) return "Reviewed account/tool contract changed; renew task consent";
        return "";
    }

    /// <summary>Locks account identity while an attempt or human approval wait is active.</summary>
    internal async Task<IDisposable> OwnProfileAsync(CancellationToken cancellationToken)
    {
        if (!await _accountGate.WaitAsync(0, cancellationToken)) throw new IOException("Provider profile is in use; finish or cancel its current action first.");
        if (_executing) { _accountGate.Release(); throw new IOException("Provider profile is already in use."); }
        try { var profileFile = AcquireProfileFile(); _executing = true; return new ProfileLease(this, profileFile); }
        catch { _accountGate.Release(); throw; }
    }

    /// <summary>Starts a deliberate provider-managed device login; caller keeps the device code only in ephemeral UI.</summary>
    public async Task<CodexLogin> BeginLoginAsync(CodexSettings settings, bool confirmedDedicatedProfile, CancellationToken cancellationToken = default)
    {
        if (!confirmedDedicatedProfile) throw new IOException("Confirm sign-in affects the dedicated GitFlow provider profile before login.");
        var lease = await OwnProfileAsync(cancellationToken);
        AppServerTransport? transport = null;
        try
        {
            transport = await OpenAsync(settings, cancellationToken);
            var result = await transport.RequestAsync("account/login/start", new { type = "chatgptDeviceCode" }, cancellationToken);
            var url = new Uri(result.GetProperty("verificationUrl").GetString()!);
            if (url.Scheme != "https" || url.UserInfo.Length > 0 || url.Host is not ("auth.openai.com" or "auth0.openai.com" or "chatgpt.com")) throw new AppServerException("Provider login URL is not a verified official authentication origin.");
            Connection = null;
            return new(transport, lease, result.GetProperty("loginId").GetString()!, url.AbsoluteUri, result.GetProperty("userCode").GetString()!);
        }
        catch { if (transport is not null) await transport.DisposeAsync(); lease.Dispose(); throw; }
    }

    /// <summary>Logs out only after explicit confirmation, and never during execution or another authentication action.</summary>
    public async Task LogoutAsync(CodexSettings settings, bool confirmedDedicatedProfile, CancellationToken cancellationToken = default)
    {
        if (!confirmedDedicatedProfile) throw new IOException("Confirm provider-owned sign-out in the dedicated GitFlow profile.");
        using var lease = await OwnProfileAsync(cancellationToken);
        await using var transport = await OpenAsync(settings, cancellationToken);
        await transport.RequestAsync("account/logout", new { }, cancellationToken); Connection = null;
    }

    /// <summary>Extracts optional protocol text without manufacturing identities.</summary>
    internal static string? Text(JsonElement value, string property) => value.TryGetProperty(property, out var text) && text.ValueKind == JsonValueKind.String ? text.GetString() : null;
    /// <summary>Hashes nonsecret contract material; authentication secrets never enter this method.</summary>
    internal static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));

    /// <summary>Releases the account interlock only after the owned connection is gone.</summary>
    private sealed class ProfileLease(CodexAdapter adapter, IDisposable profileFile) : IDisposable
    {
        private CodexAdapter? _adapter = adapter;
        /// <summary>Releases the interlock once.</summary>
        public void Dispose() { var owner = Interlocked.Exchange(ref _adapter, null); if (owner is null) return; profileFile.Dispose(); owner._executing = false; owner._accountGate.Release(); }
    }

    /// <summary>Prevents another process or smoke harness from switching the same dedicated account during an active attempt.</summary>
    private FileStream AcquireProfileFile()
    {
        Directory.CreateDirectory(ProfileDirectory); RepositoryOperations.RejectLinks(ProfileDirectory);
        try { return new FileStream(Path.Combine(ProfileDirectory, "gitflow_profile.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
        catch (IOException) { throw new IOException("Another process owns this Codex profile; finish its account action or attempt first."); }
    }
}

/// <summary>Owns one interactive provider login; codes/URLs are never serialized into diagnostics or the queue.</summary>
public sealed class CodexLogin(AppServerTransport transport, IDisposable lease, string identifier, string verificationUrl, string userCode) : IAsyncDisposable
{
    public string VerificationUrl { get; } = verificationUrl;
    public string UserCode { get; } = userCode;
    /// <summary>Waits only for this login's completion notification, ignoring other connection metadata.</summary>
    public async Task<bool> WaitAsync(CancellationToken cancellationToken)
    {
        await foreach (var message in transport.Events.ReadAllAsync(cancellationToken))
            if (CodexAdapter.Text(message, "method") == "account/login/completed" && message.TryGetProperty("params", out var data) && CodexAdapter.Text(data, "loginId") == identifier) return data.GetProperty("success").GetBoolean();
        throw new AppServerException("Login connection ended without a confirmed outcome.");
    }
    /// <summary>Cancels only the issued login identity before closing its owned process.</summary>
    public async ValueTask DisposeAsync()
    {
        try { await transport.RequestAsync("account/login/cancel", new { loginId = identifier }, timeoutSeconds: 5); }
        catch (Exception exception) when (exception is IOException or TimeoutException) { }
        finally { try { await transport.DisposeAsync(); } finally { lease.Dispose(); } }
    }
}
