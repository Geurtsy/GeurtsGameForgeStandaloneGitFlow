// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace GeurtsGameForge.GitFlow;

/// <summary>Implements reviewed local Git actions with literal paths, shared ownership and durable reconciliation.</summary>
public sealed class RepositoryOperations(GitClient git, DiagnosticLog diagnostics, OperationJournal journal)
{
    /// <summary>Refuses unqualified hook/filter helpers for unattended queue preparation while retaining explicit manual actions.</summary>
    internal async Task EnsureQueueHeadlessAsync(RepositoryIdentity repository, ApplicationPreferences preferences, CancellationToken cancellationToken)
    {
        var review = await TrustAsync(repository, preferences, cancellationToken);
        if (review.Summary.Split('\n').Any(line => line.StartsWith("Hook: ", StringComparison.Ordinal)))
            throw new IOException("Configured repository hooks are not qualified for unattended background execution. Use explicit manual worktree preparation; hooks were preserved.");
        var filters = await OptionalAsync(repository.Root, preferences, ["config", "--name-only", "--get-regexp", @"^filter\..*\.(process|smudge)$"], cancellationToken);
        if (filters is not null && filters.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Any(key => key is not ("filter.lfs.process" or "filter.lfs.smudge")))
            throw new IOException("Custom checkout filters are not qualified for unattended execution. Manual reviewed actions remain separate; no filter was disabled.");
    }
    /// <summary>Resolves actual shared and worktree Git directories rather than guessing from .git layout.</summary>
    public async Task<RepositoryIdentity> IdentityAsync(string directory, ApplicationPreferences preferences, CancellationToken cancellationToken)
    {
        var root = await git.ResolveRepositoryAsync(directory, preferences, cancellationToken);
        var common = await ReadAsync(root, preferences, ["rev-parse", "--path-format=absolute", "--git-common-dir"], cancellationToken);
        var worktree = await ReadAsync(root, preferences, ["rev-parse", "--path-format=absolute", "--git-dir"], cancellationToken);
        return new RepositoryIdentity(RepositoryPaths.Resolve(root), RepositoryPaths.Resolve(common.Trim()), RepositoryPaths.Resolve(worktree.Trim()));
    }

    /// <summary>Reviews effective configuration, hook bytes and attributes without executing any trusted helper.</summary>
    public async Task<TrustReview> TrustAsync(RepositoryIdentity repository, ApplicationPreferences preferences, CancellationToken cancellationToken)
    {
        var config = await ReadAsync(repository.Root, preferences, ["config", "--null", "--list", "--show-origin"], cancellationToken, true);
        var hooksSetting = await OptionalAsync(repository.Root, preferences, ["config", "--path", "--get", "core.hooksPath"], cancellationToken);
        var hooks = hooksSetting is null ? Path.Combine(repository.CommonDirectory, "hooks") : Path.GetFullPath(hooksSetting.Trim(), repository.Root);
        var fingerprints = new StringBuilder(preferences.GitExecutable + "\n" + config);
        var summary = new StringBuilder("Configured hooks, filters, signing and transfer helpers can run as your account. Trust is scoped to this configuration and does not sandbox scripts.\n");
        summary.AppendLine("Hooks: " + DiagnosticLog.Redact(hooks));
        if (Directory.Exists(hooks))
        {
            RejectLinks(hooks);
            var files = Directory.GetFiles(hooks).Where(path => !path.EndsWith(".sample", StringComparison.OrdinalIgnoreCase)).Order().ToArray();
            if (files.Length > 128) throw new InvalidOperationException("Hook directory is too large for a bounded trust review.");
            foreach (var path in files)
            {
                RejectLinks(path);
                fingerprints.Append(path).Append(await FileFingerprintAsync(path, cancellationToken));
                summary.AppendLine("Hook: " + Path.GetFileName(path));
            }
        }
        var attributes = await ReadAsync(repository.Root, preferences, ["ls-files", "-z", "--cached", "--others", "--exclude-standard", "--", ".gitattributes", "**/.gitattributes", ".lfsconfig"], cancellationToken, true);
        foreach (var path in attributes.Split('\0', StringSplitOptions.RemoveEmptyEntries).Distinct())
        {
            var full = LiteralPath(repository, path);
            fingerprints.Append(path).Append(await FileFingerprintAsync(full, cancellationToken));
        }
        var localAttributes = Path.Combine(repository.CommonDirectory, "info", "attributes");
        fingerprints.Append(await FileFingerprintAsync(localAttributes, cancellationToken));
        fingerprints.Append(await FileFingerprintAsync(Path.Combine(repository.Root, ".gitattributes"), cancellationToken));
        fingerprints.Append(await FileFingerprintAsync(Path.Combine(repository.Root, ".lfsconfig"), cancellationToken));
        var globalAttributes = await OptionalAsync(repository.Root, preferences, ["config", "--path", "--get", "core.attributesFile"], cancellationToken);
        if (globalAttributes is not null) fingerprints.Append(await FileFingerprintAsync(Path.GetFullPath(globalAttributes.Trim(), repository.Root), cancellationToken));
        foreach (var entry in config.Split('\0'))
            if (Regex.IsMatch(entry, @"(?i)(core\.hookspath|filter\.|sign|lfs\.|remote\..*\.url|credential\.|include)"))
                summary.AppendLine(DiagnosticLog.Redact(entry));
        return new TrustReview(repository, OperationJournal.Digest(fingerprints.ToString()), summary.ToString());
    }

    /// <summary>Provides bounded literal-path diffs or plain-text untracked previews without external drivers.</summary>
    public async Task<FilePreview> PreviewAsync(RepositoryIdentity repository, ApplicationPreferences preferences,
        ChangedFile file, bool staged, CancellationToken cancellationToken)
    {
        var path = LiteralPath(repository, file.Path);
        var label = staged ? "Index versus current commit (empty tree before the first commit)" : "Working file versus index";
        if (file.IsUntracked)
        {
            if (staged) return new FilePreview(file.Path, label, "This untracked file is not in the index.");
            if (!File.Exists(path)) return new FilePreview(file.Path, "Untracked", "File is unavailable.");
            var length = new FileInfo(path).Length;
            if (length > 128 * 1024) return new FilePreview(file.Path, "Untracked", $"Oversized file: {length} bytes. Plain-text preview is limited to 128 KiB.");
            var bytes = await File.ReadAllBytesAsync(path, cancellationToken);
            if (bytes.Contains((byte)0)) return new FilePreview(file.Path, "Untracked", $"Binary file: {length} bytes. No text preview.");
            try { return new FilePreview(file.Path, "Untracked plain text", new UTF8Encoding(false, true).GetString(bytes)); }
            catch (DecoderFallbackException) { return new FilePreview(file.Path, "Untracked", "Unsupported text encoding or binary content. Original bytes preserved."); }
        }
        var arguments = new List<string> { "--literal-pathspecs", "diff", "--no-ext-diff", "--no-textconv", "--no-color" };
        if (staged) arguments.Add("--cached");
        arguments.Add("--"); arguments.Add(file.Path);
        if (file.OriginalPath is not null) { LiteralPath(repository, file.OriginalPath); arguments.Add(file.OriginalPath); }
        var result = await git.RunAsync(repository.Root, preferences, arguments, cancellationToken,
            new GitExecutionOptions(SensitiveOutput: true, AllowTruncatedOutput: true));
        Success(result);
        var text = result.StandardOutput;
        if (text.Length > 128 * 1024) text = text[..(128 * 1024)] + "\n[Preview truncated at 128 KiB. Original files unchanged.]";
        return new FilePreview(file.Path, label, text.Length == 0 ? "No difference for this comparison." : text);
    }

    /// <summary>Captures an immutable review of literal index edits, commit content, branch or workspace creation.</summary>
    public async Task<GitOperationPlan> PlanAsync(RepositoryIdentity repository, ApplicationPreferences preferences, string kind,
        string[] paths, string argument, string baseRevision, string destination, string label, CancellationToken cancellationToken)
    {
        await EnsureSupportedAsync(repository, preferences, cancellationToken);
        var snapshot = await git.InspectAsync(new RepositoryRegistration("review", "Review", repository.Root), preferences, cancellationToken);
        var index = await IndexAsync(repository, preferences, cancellationToken);
        var approvedPaths = new HashSet<string>(StringComparer.Ordinal);
        foreach (var path in paths)
        {
            LiteralPath(repository, path);
            var entry = snapshot.Changes.SingleOrDefault(value => value.Path == path)
                ?? throw new InvalidOperationException("Selection is stale, ignored or outside the current changed-file list. Refresh first.");
            approvedPaths.Add(path);
            if (entry.OriginalPath is not null && (kind == "unstage" || IndexEntries(index).ContainsKey(entry.OriginalPath) || File.Exists(LiteralPath(repository, entry.OriginalPath))))
                approvedPaths.Add(entry.OriginalPath);
        }
        var baseCommit = "";
        if (kind is "branch" or "worktree")
        {
            baseCommit = (await ReadAsync(repository.Root, preferences, ["rev-parse", "--verify", "--end-of-options", baseRevision + "^{commit}"], cancellationToken)).Trim();
            await ValidateBranchAsync(repository, preferences, argument, cancellationToken);
            var existing = await OptionalAsync(repository.Root, preferences, ["show-ref", "--verify", "--hash", "refs/heads/" + argument], cancellationToken);
            if (kind == "branch" && existing is not null) throw new InvalidOperationException("That local branch already exists.");
            if (kind == "worktree")
            {
                if (existing is not null && existing.Trim() != baseCommit) throw new InvalidOperationException("The existing branch does not point to the displayed base commit.");
                ValidateDestination(repository, snapshot.Worktrees, destination);
                var members = await ReadAsync(repository.Root, preferences, ["ls-tree", "-r", "--name-only", "-z", baseCommit], cancellationToken, true);
                foreach (var member in members.Split('\0', StringSplitOptions.RemoveEmptyEntries))
                {
                    var planned = Path.GetFullPath(Path.Combine(destination, member));
                    if (planned.Length > 259) throw new InvalidOperationException($"Worktree path exceeds 259 characters ({planned.Length}): {planned}. Choose a shorter destination; nothing was moved.");
                }
                var metadataPath = Path.Combine(repository.CommonDirectory, "worktrees", Path.GetFileName(destination), "logs", "HEAD.lock");
                if (metadataPath.Length + 16 > 259) throw new InvalidOperationException("Choose a shorter destination folder name; shared worktree metadata lacks path-length headroom.");
                if (snapshot.Worktrees.Any(value => value.Branch == "refs/heads/" + argument)) throw new InvalidOperationException("The branch is occupied by an existing worktree.");
            }
        }
        else if (kind == "switch")
        {
            await ValidateBranchAsync(repository, preferences, argument, cancellationToken);
            baseCommit = (await ReadAsync(repository.Root, preferences, ["rev-parse", "--verify", "--end-of-options", "refs/heads/" + argument + "^{commit}"], cancellationToken)).Trim();
            if (snapshot.Changes.Count != 0) throw new InvalidOperationException("Branch switching requires a completely clean worktree, including untracked files. Nothing was stashed or discarded.");
            if (snapshot.Worktrees.Any(value => value.Branch == "refs/heads/" + argument && OperationJournal.Canonical(value.Path) != OperationJournal.Canonical(repository.Root)))
                throw new InvalidOperationException("The branch is checked out in another worktree.");
        }
        else if (kind == "commit") await ValidateCommitAsync(repository, preferences, snapshot, argument, cancellationToken);
        else if (kind is "stage" or "unstage")
        {
            if (approvedPaths.Count == 0) throw new InvalidOperationException("Select individual files first.");
            if (snapshot.Changes.Any(value => value.IsConflict)) throw new InvalidOperationException("Conflict resolution is outside this milestone; index mutations are blocked.");
            if (kind == "stage") await ValidateLargeFileFilterAsync(repository, preferences, approvedPaths.ToArray(), cancellationToken);
        }
        else throw new InvalidOperationException("Unsupported Milestone 2 operation.");
        if (kind is "switch" or "worktree")
        {
            var smudge = await OptionalAsync(repository.Root, preferences, ["config", "--get", "filter.lfs.smudge"], cancellationToken);
            var process = await OptionalAsync(repository.Root, preferences, ["config", "--get", "filter.lfs.process"], cancellationToken);
            if ((smudge is not null && smudge.Trim() != "git-lfs smudge -- %f") || (process is not null && process.Trim() != "git-lfs filter-process"))
                throw new InvalidOperationException("Noncanonical LFS checkout filters cannot be guaranteed to honour process-scoped skip-download controls. Checkout is blocked; configuration was not changed.");
        }
        var trust = await TrustAsync(repository, preferences, cancellationToken);
        var selected = approvedPaths.Order(StringComparer.Ordinal).ToArray();
        var summary = $"{kind.ToUpperInvariant()}\nRepository: {repository.CommonDirectory}\nWorktree: {repository.Root}\nBranch: {snapshot.Branch}\nHEAD: {snapshot.Commit ?? "Unborn"}\n";
        if (kind == "commit") summary += "Commits the complete reviewed index, including entries staged outside GitFlow.\n" +
            await ReadAsync(repository.Root, preferences, ["diff", "--cached", "--name-status", "--no-ext-diff", "--no-textconv"], cancellationToken, true) +
            "Identity: " + (await ReadAsync(repository.Root, preferences, ["var", "GIT_AUTHOR_IDENT"], cancellationToken, true)).Trim() + "\nMessage: " + argument;
        else if (kind is "stage" or "unstage") summary += string.Join('\n', selected) +
            (kind == "stage" ? "\nWhole-file staging replaces each selected path's staged snapshot, including any existing partial staging. No .meta pairing is inferred." : "\nOnly index entries change; working file bytes are retained.");
        else summary += $"Local branch: {argument}\nResolved base/target: {baseCommit}\nDestination: {destination}\nLabel: {label}\nLarge-file downloads are disabled for checkout.";
        return new GitOperationPlan(Guid.NewGuid().ToString("N"), kind, repository, snapshot.Branch, snapshot.Commit, index,
            await FingerprintAsync(repository, preferences, selected, cancellationToken), trust.Fingerprint,
            selected, argument, baseCommit, destination, label, DiagnosticLog.Redact(summary), await WorkingFingerprintAsync(repository, selected, cancellationToken));
    }

    /// <summary>Executes one approved plan under shared ownership, then verifies results without automatic rollback.</summary>
    public async Task<OperationRecord> ExecuteAsync(GitOperationPlan plan, ApplicationPreferences preferences,
        string acceptedTrustFingerprint, CancellationToken cancellationToken)
    {
        using var ownership = journal.AcquireLease(plan.Repository);
        return await ExecuteWithinGateAsync(plan, preferences, acceptedTrustFingerprint, ownership, cancellationToken);
    }

    /// <summary>Executes an existing approved plan as a stage of the same queue attempt without reacquiring or releasing its mutation gate.</summary>
    internal async Task<OperationRecord> ExecuteWithinGateAsync(GitOperationPlan plan, ApplicationPreferences preferences,
        string acceptedTrustFingerprint, OperationJournal.MutationLease ownership, CancellationToken cancellationToken)
    {
        ownership.Validate(journal, plan.Repository);
        if (journal.Read(plan.Repository).Any(record => record.Plan.Identifier == plan.Identifier))
            throw new InvalidOperationException("This operation was already dispatched. Inspect its recorded result; do not replay it.");
        if (journal.Read(plan.Repository).Any(record => record.State is "INTENT" or "REVIEW_REQUIRED"))
            throw new InvalidOperationException("A prior operation requires reconciliation/review before another mutation.");
        await EnsureSupportedAsync(plan.Repository, preferences, cancellationToken);
        if (acceptedTrustFingerprint != plan.TrustFingerprint || (await TrustAsync(plan.Repository, preferences, cancellationToken)).Fingerprint != plan.TrustFingerprint)
            throw new InvalidOperationException("Review and explicitly trust the current configuration before this write.");
        if (await FingerprintAsync(plan.Repository, preferences, plan.Paths, cancellationToken) != plan.StateFingerprint)
            throw new InvalidOperationException("Repository, index, branch or selected content changed. Refresh and create a new review.");
        var currentChanges = GitClient.ParseStatus(await ReadAsync(plan.Repository.Root, preferences, ["status", "--porcelain=v1", "-z", "--untracked-files=all"], cancellationToken, true));
        var verified = await PlanAsync(plan.Repository, preferences, plan.Kind, plan.Paths.Where(path =>
            currentChanges.Any(value => value.Path == path)).ToArray(),
            plan.Argument, plan.BaseCommit, plan.Destination, plan.Label, cancellationToken);
        if (verified.BaseCommit != plan.BaseCommit) throw new InvalidOperationException("The reviewed target changed.");
        await journal.SaveAsync(new OperationRecord(1, plan, "INTENT", "Approved operation not yet proven complete."));
        using var processObservation = journal.ObserveOwnedProcesses(plan);
        diagnostics.Write("INFO", plan.Kind, "Dispatch operation " + plan.Identifier, plan.Repository.Root);
        try
        {
            CommandResult result;
            var input = string.Join('\0', plan.Paths) + "\0";
            if (plan.Kind == "stage") result = await git.RunAsync(plan.Repository.Root, preferences,
                ["--literal-pathspecs", "add", "--pathspec-from-file=-", "--pathspec-file-nul"], cancellationToken, new(Mutation: true, Input: input, OperationIdentifier: plan.Identifier));
            else if (plan.Kind == "unstage") result = await git.RunAsync(plan.Repository.Root, preferences,
                plan.Head is null ? ["update-index", "--force-remove", "-z", "--stdin"] :
                ["--literal-pathspecs", "restore", "--staged", "--source=" + plan.Head, "--pathspec-from-file=-", "--pathspec-file-nul"],
                cancellationToken, new(Mutation: true, Input: input, OperationIdentifier: plan.Identifier));
            else if (plan.Kind == "commit") result = await git.RunAsync(plan.Repository.Root, preferences, ["commit", "-F", "-"], cancellationToken, new(Mutation: true, Input: plan.Argument, OperationIdentifier: plan.Identifier));
            else if (plan.Kind == "branch") result = await git.RunAsync(plan.Repository.Root, preferences, ["branch", "--", plan.Argument, plan.BaseCommit], cancellationToken, new(Mutation: true, OperationIdentifier: plan.Identifier));
            else if (plan.Kind == "switch") result = await git.RunAsync(plan.Repository.Root, preferences, ["switch", "--no-guess", "--no-overwrite-ignore", "--", plan.Argument], cancellationToken, new(Mutation: true, OperationIdentifier: plan.Identifier));
            else
            {
                var existing = await OptionalAsync(plan.Repository.Root, preferences, ["show-ref", "--verify", "--hash", "refs/heads/" + plan.Argument], cancellationToken);
                result = await git.RunAsync(plan.Repository.Root, preferences, existing is null
                    ? ["worktree", "add", "-b", plan.Argument, "--", plan.Destination, plan.BaseCommit]
                    : ["worktree", "add", "--", plan.Destination, plan.Argument], cancellationToken, new(Mutation: true, OperationIdentifier: plan.Identifier));
            }
            var outcome = await InspectOutcomeAsync(plan, preferences, result.ExitCode == 0, CancellationToken.None);
            if (result.ExitCode != 0) outcome = outcome with { Detail = outcome.Detail + " Git exit " + result.ExitCode + ": " + DiagnosticLog.Redact(result.StandardError) };
            await journal.SaveAsync(outcome);
            diagnostics.Write(outcome.State == "SUCCEEDED" ? "INFO" : "ERROR", plan.Kind, plan.Identifier + " " + outcome.State + ": " + outcome.Detail, plan.Repository.Root);
            return outcome;
        }
        catch (Exception exception)
        {
            // A lost response is never rolled back or blindly replayed, even when the child was killed.
            var outcome = await InspectOutcomeAsync(plan, preferences, null, CancellationToken.None);
            outcome = outcome with { Detail = outcome.Detail + " " + DiagnosticLog.Redact(exception.Message) };
            await journal.SaveAsync(outcome);
            return outcome;
        }
    }

    /// <summary>Inspects unfinished intents at startup without replaying commits, branch or worktree creation.</summary>
    public async Task<IReadOnlyList<OperationRecord>> ReconcileAsync(RepositoryIdentity repository, ApplicationPreferences preferences, CancellationToken cancellationToken)
    {
        using var ownership = journal.AcquireLease(repository);
        return await ReconcileWithinGateAsync(repository, preferences, ownership, cancellationToken);
    }

    /// <summary>Reconciles existing M2 intent under the owning implementation attempt's explicit lease, without nested ownership.</summary>
    internal async Task<IReadOnlyList<OperationRecord>> ReconcileWithinGateAsync(RepositoryIdentity repository, ApplicationPreferences preferences, OperationJournal.MutationLease ownership, CancellationToken cancellationToken)
    {
        ownership.Validate(journal, repository);
        var records = journal.Read(repository);
        foreach (var record in records.Where(value => value.State == "INTENT"))
            await journal.SaveAsync(await InspectOutcomeAsync(record.Plan, preferences, null, cancellationToken));
        return journal.Read(repository);
    }

    /// <summary>Acknowledges an exact retained ambiguous operation after deliberate human inspection; never retries it.</summary>
    public async Task AcknowledgeAsync(RepositoryIdentity repository, string identifier)
    {
        using var ownership = journal.Acquire(repository);
        var record = journal.Read(repository).Single(value => value.Plan.Identifier == identifier);
        if (record.State != "REVIEW_REQUIRED") throw new InvalidOperationException("Only an inspected review-required outcome can be acknowledged.");
        await journal.SaveAsync(record with { State = "REVIEWED", Detail = record.Detail + " Human acknowledged retained actual state; no rollback or retry performed." });
    }

    /// <summary>Adopts only an existing Git-registered linked worktree after exact identity verification.</summary>
    public async Task<WorkspaceRecord> AdoptAsync(RepositoryIdentity repository, ApplicationPreferences preferences, string path, string label, CancellationToken cancellationToken)
    {
        var actual = await IdentityAsync(path, preferences, cancellationToken);
        var snapshot = await git.InspectAsync(new("adopt", "Adopt", repository.Root), preferences, cancellationToken);
        if (OperationJournal.Canonical(actual.CommonDirectory) != OperationJournal.Canonical(repository.CommonDirectory) ||
            !snapshot.Worktrees.Any(value => OperationJournal.Canonical(value.Path) == OperationJournal.Canonical(actual.Root)))
            throw new InvalidOperationException("The selected folder is not a registered worktree of this shared repository.");
        var head = (await ReadAsync(actual.Root, preferences, ["rev-parse", "--verify", "HEAD"], cancellationToken)).Trim();
        var branch = (await OptionalAsync(actual.Root, preferences, ["symbolic-ref", "--short", "HEAD"], cancellationToken))?.Trim() ?? "Detached HEAD";
        var record = new WorkspaceRecord(1, actual, branch, head, actual.Root, label);
        await journal.SaveWorkspaceAsync(record);
        return record;
    }

    /// <summary>Reads Git output through the shared bounded adapter and withholds content-bearing bodies from logs.</summary>
    internal async Task<string> ReadAsync(string root, ApplicationPreferences preferences, string[] arguments, CancellationToken cancellationToken, bool sensitive = false)
    {
        var result = await git.RunAsync(root, preferences, arguments, cancellationToken, new(SensitiveOutput: sensitive));
        Success(result); return result.StandardOutput;
    }

    /// <summary>Allows documented missing-value outcomes while preserving actual stderr in the shared diagnostics.</summary>
    internal async Task<string?> OptionalAsync(string root, ApplicationPreferences preferences, string[] arguments, CancellationToken cancellationToken)
    {
        var result = await git.RunAsync(root, preferences, arguments, cancellationToken, new(SensitiveOutput: true));
        if (result.ExitCode == 0) return result.StandardOutput;
        if (result.ExitCode is 1 or 128) return null;
        Success(result); return null;
    }

    /// <summary>Parses exact staged entries independently of diff presentation headings.</summary>
    internal static Dictionary<string, string> IndexEntries(string index) => index.Split('\0', StringSplitOptions.RemoveEmptyEntries)
        .Where(line => line[..line.IndexOf('\t')].EndsWith(" 0", StringComparison.Ordinal))
        .ToDictionary(line => line[(line.IndexOf('\t') + 1)..], line => line[..line.IndexOf('\t')], StringComparer.Ordinal);

    /// <summary>Rejects traversal, symlink chains, nested repositories, submodule descendants and metadata paths.</summary>
    internal static string LiteralPath(RepositoryIdentity repository, string path)
    {
        if (string.IsNullOrEmpty(path) || Path.IsPathRooted(path) || path.Contains('\0') || path.Split('/', '\\').Any(value => value is ".." or "." or "" || value.Equals(".git", StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("Choose an exact repository-relative file path without traversal or Git metadata.");
        var full = Path.GetFullPath(Path.Combine(repository.Root, path));
        if (!full.StartsWith(Path.TrimEndingDirectorySeparator(repository.Root) + Path.DirectorySeparatorChar, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
            throw new InvalidOperationException("Selected path escapes its worktree.");
        RejectLinks(full);
        for (var parent = Path.GetDirectoryName(full); parent is not null && OperationJournal.Canonical(parent) != OperationJournal.Canonical(repository.Root); parent = Path.GetDirectoryName(parent))
            if (File.Exists(Path.Combine(parent, ".git")) || Directory.Exists(Path.Combine(parent, ".git")))
                throw new InvalidOperationException("Nested repositories and submodule contents are not ordinary files in this milestone.");
        return full;
    }

    /// <summary>Refuses reparse points throughout a path chain instead of silently escaping an approved root.</summary>
    internal static void RejectLinks(string path)
    {
        for (var current = Path.GetFullPath(path); current is not null; current = Path.GetDirectoryName(current))
        {
            try
            {
                if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidOperationException("Symlink/junction paths are read-only or unsupported for this operation: " + current);
            }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
        }
    }

    /// <summary>Hashes only a selected file or configuration input needed for stale-review detection.</summary>
    internal static async Task<string> FileFingerprintAsync(string path, CancellationToken cancellationToken)
    {
        if (!File.Exists(path)) return Directory.Exists(path) ? "directory" : "missing";
        RejectLinks(path);
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, true);
        return Convert.ToHexString(await SHA256.HashDataAsync(stream, cancellationToken));
    }

    /// <summary>Returns the exact index entries used to review and verify commit content.</summary>
    internal Task<string> IndexAsync(RepositoryIdentity repository, ApplicationPreferences preferences, CancellationToken cancellationToken) =>
        ReadAsync(repository.Root, preferences, ["ls-files", "--stage", "-z"], cancellationToken, true);

    /// <summary>Captures selected working bytes separately so index-only operations can prove they left them intact.</summary>
    private static async Task<string> WorkingFingerprintAsync(RepositoryIdentity repository, string[] paths, CancellationToken cancellationToken)
    {
        var content = "";
        var attributePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in paths)
        {
            var full = LiteralPath(repository, path);
            content += path + await FileFingerprintAsync(full, cancellationToken);
            for (var parent = Path.GetDirectoryName(full); parent is not null; parent = Path.GetDirectoryName(parent))
            {
                attributePaths.Add(Path.Combine(parent, ".gitattributes"));
                if (OperationJournal.Canonical(parent) == OperationJournal.Canonical(repository.Root)) break;
            }
        }
        foreach (var path in attributePaths.Order()) content += path + await FileFingerprintAsync(path, cancellationToken);
        return OperationJournal.Digest(content);
    }

    /// <summary>Binds reviews to branch, refs, index, status and selected working bytes.</summary>
    internal async Task<string> FingerprintAsync(RepositoryIdentity repository, ApplicationPreferences preferences, string[] paths, CancellationToken cancellationToken)
    {
        var snapshot = await git.InspectAsync(new("fingerprint", "Review", repository.Root), preferences, cancellationToken);
        var content = snapshot.Branch + snapshot.Commit + await IndexAsync(repository, preferences, cancellationToken) +
            string.Join('\n', snapshot.Changes) + string.Join('\n', snapshot.Worktrees) +
            await ReadAsync(repository.Root, preferences, ["for-each-ref", "--format=%(refname) %(objectname)", "refs/heads/"], cancellationToken);
        foreach (var path in paths) content += path + await FileFingerprintAsync(LiteralPath(repository, path), cancellationToken);
        return OperationJournal.Digest(content);
    }

    /// <summary>Fails closed for unsupported repositories, known queue writers and externally held Git locks.</summary>
    internal async Task EnsureSupportedAsync(RepositoryIdentity repository, ApplicationPreferences preferences, CancellationToken cancellationToken)
    {
        var actual = await IdentityAsync(repository.Root, preferences, cancellationToken);
        if (actual != repository) throw new InvalidOperationException("Repository/worktree identity changed; register and review the actual path again.");
        RejectLinks(repository.Root); RejectLinks(repository.CommonDirectory); RejectLinks(repository.GitDirectory);
        if (File.Exists(Path.Combine(repository.CommonDirectory, "gameforge_queue", "configuration.json")))
            throw new InvalidOperationException("An existing publisher reservation prevents establishing safe write ownership. Read-only inspection remains available; the runner was not stopped.");
        var coordination = await ReadAsync(repository.Root, preferences, ["for-each-ref", "--format=%(refname)", "refs/heads/gameforge/", "refs/heads/codex/queue", "refs/heads/codex/integration-lock"], cancellationToken);
        if (!string.IsNullOrWhiteSpace(coordination)) throw new InvalidOperationException("Existing queue/lease refs require their owning system. Desktop writes remain blocked.");
        foreach (var (folder, name) in new[] { (repository.GitDirectory, "index.lock"), (repository.GitDirectory, "HEAD.lock"), (repository.CommonDirectory, "packed-refs.lock"), (repository.CommonDirectory, "config.lock") })
            if (File.Exists(Path.Combine(folder, name))) throw new IOException("Git lock contention: " + name + ". The existing lock was preserved.");
        var sparse = await OptionalAsync(repository.Root, preferences, ["config", "--bool", "core.sparseCheckout"], cancellationToken);
        var partial = await OptionalAsync(repository.Root, preferences, ["config", "--get-regexp", @"^(extensions\.partialclone|remote\..*\.promisor)$"], cancellationToken);
        var parent = await ReadAsync(repository.Root, preferences, ["rev-parse", "--show-superproject-working-tree"], cancellationToken);
        var index = await IndexAsync(repository, preferences, cancellationToken);
        if (sparse?.Trim() == "true" || partial is not null || parent.Trim().Length != 0 || index.Split('\0').Any(line => line.StartsWith("160000 ", StringComparison.Ordinal)))
            throw new InvalidOperationException("Sparse, partial-clone and submodule repositories are inspection-only in Milestone 2; implicit expansion or download is forbidden.");
        foreach (var marker in new[] { "MERGE_HEAD", "CHERRY_PICK_HEAD", "REVERT_HEAD", "rebase-merge", "rebase-apply", "sequencer" })
            if (File.Exists(Path.Combine(repository.GitDirectory, marker)) || Directory.Exists(Path.Combine(repository.GitDirectory, marker)))
                throw new InvalidOperationException("An active merge/rebase/cherry-pick operation is inspection-only in this milestone.");
    }

    /// <summary>Validates names through Git and rejects option-shaped or existing branch collisions.</summary>
    private async Task ValidateBranchAsync(RepositoryIdentity repository, ApplicationPreferences preferences, string branch, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(branch) || branch.StartsWith('-')) throw new InvalidOperationException("Enter a valid local branch name.");
        await ReadAsync(repository.Root, preferences, ["check-ref-format", "--branch", branch], cancellationToken);
    }

    /// <summary>Requires a reviewed nonempty index, valid identity and a nonprotected attached branch.</summary>
    private async Task ValidateCommitAsync(RepositoryIdentity repository, ApplicationPreferences preferences, RepositorySnapshot snapshot, string message, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(message)) throw new InvalidOperationException("Enter a nonempty commit message.");
        if (snapshot.Branch == "Detached HEAD") throw new InvalidOperationException("Create or select a local branch before committing.");
        if (!snapshot.Changes.Any(value => value.IsStaged) || snapshot.Changes.Any(value => value.IsConflict)) throw new InvalidOperationException("Commit requires staged changes without unresolved conflicts.");
        var protectedNames = new HashSet<string>(["main", "master"], StringComparer.Ordinal);
        var configured = await OptionalAsync(repository.Root, preferences, ["config", "--get-all", "gitflow.protectedBranch"], cancellationToken);
        foreach (var name in (configured ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries)) protectedNames.Add(name.Trim());
        var integration = await OptionalAsync(repository.Root, preferences, ["config", "--get", "gitflow.integrationBranch"], cancellationToken);
        if (integration is not null) protectedNames.Add(integration.Trim());
        if (snapshot.DefaultBranch.StartsWith("refs/remotes/", StringComparison.Ordinal)) protectedNames.Add(string.Join('/', snapshot.DefaultBranch.Split('/').Skip(3)));
        if (protectedNames.Contains(snapshot.Branch)) throw new InvalidOperationException("Direct commits to the configured integration/protected branch are blocked. Create a task branch. Remote protection was not queried.");
        await ReadAsync(repository.Root, preferences, ["var", "GIT_AUTHOR_IDENT"], cancellationToken, true);
        await ReadAsync(repository.Root, preferences, ["var", "GIT_COMMITTER_IDENT"], cancellationToken, true);
    }

    /// <summary>Refuses missing or noncanonical required LFS filters before staging an LFS-selected path.</summary>
    private async Task ValidateLargeFileFilterAsync(RepositoryIdentity repository, ApplicationPreferences preferences, string[] paths, CancellationToken cancellationToken)
    {
        var result = await git.RunAsync(repository.Root, preferences, ["--literal-pathspecs", "check-attr", "-z", "--stdin", "filter"], cancellationToken,
            new(SensitiveOutput: true, Input: string.Join('\0', paths) + "\0"));
        Success(result);
        if (!result.StandardOutput.Split('\0').Contains("lfs")) return;
        await ReadAsync(repository.Root, preferences, ["lfs", "version"], cancellationToken);
        var required = await OptionalAsync(repository.Root, preferences, ["config", "--bool", "filter.lfs.required"], cancellationToken);
        var clean = await OptionalAsync(repository.Root, preferences, ["config", "--get", "filter.lfs.clean"], cancellationToken);
        var process = await OptionalAsync(repository.Root, preferences, ["config", "--get", "filter.lfs.process"], cancellationToken);
        if (required?.Trim() != "true" || (process is not null && process.Trim() != "git-lfs filter-process") ||
            (clean?.Trim() != "git-lfs clean -- %f" && process?.Trim() != "git-lfs filter-process"))
            throw new InvalidOperationException("The required Git LFS clean filter is missing or unsupported. Staging is blocked to avoid raw large-file commits.");
    }

    /// <summary>Checks destination containment against registered worktrees, metadata and existing filesystem state.</summary>
    private static void ValidateDestination(RepositoryIdentity repository, IReadOnlyList<WorktreeObservation> worktrees, string destination)
    {
        if (!Path.IsPathFullyQualified(destination)) throw new InvalidOperationException("Choose an absolute destination folder.");
        var full = Path.GetFullPath(destination);
        if (full.Length > 180) throw new InvalidOperationException("Choose a shorter workspace path, leaving room below the 259-character path limit.");
        RejectLinks(full);
        if (File.Exists(full) || Directory.Exists(full)) throw new InvalidOperationException("Destination already exists. Inspect/adopt it separately; no directory will be overwritten or deleted.");
        if (worktrees.Any(value => OperationJournal.Canonical(full) == OperationJournal.Canonical(value.Path) || OperationJournal.Canonical(full).StartsWith(OperationJournal.Canonical(value.Path) + Path.DirectorySeparatorChar, StringComparison.Ordinal)) ||
            OperationJournal.Canonical(full).StartsWith(OperationJournal.Canonical(repository.CommonDirectory) + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new InvalidOperationException("A worktree cannot be nested inside another worktree or Git metadata.");
        for (var parent = Path.GetDirectoryName(full); parent is not null; parent = Path.GetDirectoryName(parent))
            if (File.Exists(Path.Combine(parent, ".git")) || Directory.Exists(Path.Combine(parent, ".git")))
                throw new InvalidOperationException("Destination is inside an existing repository.");
    }

    /// <summary>Reconciles real refs/index/workspace state after success, failure or a missing response.</summary>
    private async Task<OperationRecord> InspectOutcomeAsync(GitOperationPlan plan, ApplicationPreferences preferences, bool? commandSucceeded, CancellationToken cancellationToken)
    {
        var head = (await OptionalAsync(plan.Repository.Root, preferences, ["rev-parse", "--verify", "HEAD"], cancellationToken))?.Trim();
        var branch = (await OptionalAsync(plan.Repository.Root, preferences, ["symbolic-ref", "--short", "HEAD"], cancellationToken))?.Trim() ?? "Detached HEAD";
        if (plan.Kind == "commit" && head is not null && head != plan.Head)
        {
            var parents = (await ReadAsync(plan.Repository.Root, preferences, ["rev-list", "--parents", "-n", "1", head], cancellationToken)).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            var tree = await ReadAsync(plan.Repository.Root, preferences, ["ls-tree", "-r", "-z", head], cancellationToken, true);
            var expected = IndexEntries(plan.Index).OrderBy(value => value.Key, StringComparer.Ordinal).Select(value => value.Key + " " + value.Value[..value.Value.LastIndexOf(' ')]);
            var actual = tree.Split('\0', StringSplitOptions.RemoveEmptyEntries).Select(line => line[(line.IndexOf('\t') + 1)..] + " " + line[..line.IndexOf('\t')].Replace(" blob ", " ")).Order(StringComparer.Ordinal);
            var valid = branch == plan.Branch && (plan.Head is null ? parents.Length == 1 : parents.Length == 2 && parents[1] == plan.Head) && expected.SequenceEqual(actual);
            return new(1, plan, valid && commandSucceeded != false ? "SUCCEEDED" : "REVIEW_REQUIRED", valid && commandSucceeded != false ? "Verified new commit parent and tree match the reviewed index." : "A commit exists but the command failed or differs from the reviewed parent/tree/branch. It was preserved; do not amend/reset/retry.", head);
        }
        if (plan.Kind is "branch" or "switch" or "worktree")
        {
            var reference = (await OptionalAsync(plan.Repository.Root, preferences, ["show-ref", "--verify", "--hash", "refs/heads/" + plan.Argument], cancellationToken))?.Trim();
            var success = reference == plan.BaseCommit && (plan.Kind != "switch" || branch == plan.Argument);
            if (success && plan.Kind == "switch")
            {
                var observation = await git.InspectAsync(new("switched", "Switched worktree", plan.Repository.Root), preferences, cancellationToken);
                success = observation.Branch == plan.Argument && observation.Commit == plan.BaseCommit && observation.Changes.Count == 0;
            }
            if (plan.Kind == "worktree")
            {
                var trees = GitClient.ParseWorktrees(await ReadAsync(plan.Repository.Root, preferences, ["worktree", "list", "--porcelain", "-z"], cancellationToken));
                success &= trees.Any(value => OperationJournal.Canonical(value.Path) == OperationJournal.Canonical(plan.Destination) && value.Branch == "refs/heads/" + plan.Argument) && Directory.Exists(plan.Destination);
                if (success)
                {
                    var actualIdentity = await IdentityAsync(plan.Destination, preferences, cancellationToken);
                    var observation = await git.InspectAsync(new("created", "Created workspace", actualIdentity.Root), preferences, cancellationToken);
                    success = actualIdentity.CommonDirectory == plan.Repository.CommonDirectory && observation.Commit == plan.BaseCommit && observation.Changes.Count == 0;
                    if (success && commandSucceeded != false) await journal.SaveWorkspaceAsync(new(1, actualIdentity, plan.Argument, plan.BaseCommit, actualIdentity.Root, plan.Label));
                }
            }
            if (success && commandSucceeded != false) return new(1, plan, "SUCCEEDED", "Verified actual local branch/worktree identity. LFS content may still be missing; inspect and explicitly materialise it.", reference);
        }
        if (plan.Kind is "stage" or "unstage")
        {
            var before = IndexEntries(plan.Index); var after = IndexEntries(await IndexAsync(plan.Repository, preferences, cancellationToken));
            var outsideBefore = before.Where(value => !plan.Paths.Contains(value.Key)).OrderBy(value => value.Key);
            var outsideAfter = after.Where(value => !plan.Paths.Contains(value.Key)).OrderBy(value => value.Key);
            if (commandSucceeded == true && outsideBefore.SequenceEqual(outsideAfter) && head == plan.Head && branch == plan.Branch &&
                await WorkingFingerprintAsync(plan.Repository, plan.Paths, cancellationToken) == plan.WorkingFingerprint)
                return new(1, plan, "SUCCEEDED", "Git completed the selected index operation; unrelated index entries were verified unchanged. Refresh shows actual selected paths.");
        }
        var unchanged = await FingerprintAsync(plan.Repository, preferences, plan.Paths, cancellationToken) == plan.StateFingerprint;
        return new(1, plan, unchanged ? "FAILED_NO_CHANGE" : "REVIEW_REQUIRED", unchanged ? "No reviewed Git state change observed. Correct the cause and create a fresh review." : "Partial or uncertain state was retained. Inspect actual changes and acknowledge this exact operation before a new action.");
    }

    /// <summary>Rejects an actual Git failure without masking it or bypassing configured checks.</summary>
    internal static void Success(CommandResult result)
    {
        if (result.ExitCode != 0) throw new InvalidOperationException("Git exit " + result.ExitCode + ": " + DiagnosticLog.Redact(result.StandardError.Trim()));
    }
}
