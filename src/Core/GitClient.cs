// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Diagnostics;
using System.Text;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace GeurtsGameForge.GitFlow;

/// <summary>Returns complete bounded command output separately from its real process exit code.</summary>
public sealed record CommandResult(int ExitCode, string StandardOutput, string StandardError);

/// <summary>Runs fixed read-only Git operations with bounded output, cancellation and hidden noninteractive children.</summary>
public sealed class GitClient(DiagnosticLog diagnostics, string? isolatedConfigurationDirectory = null)
{
    private const int MaximumOutputCharacters = 4 * 1024 * 1024;
    private readonly ConcurrentDictionary<string, (long Length, long Written, long Created, string Hash)> _workingVerification = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, (string Identifier, long Size)> _pointerVerification = new(StringComparer.Ordinal);

    /// <summary>Validates the executable by asking Git for its locally installed version.</summary>
    public async Task<string> VersionAsync(ApplicationPreferences preferences, CancellationToken cancellationToken = default)
    {
        var result = await RunAsync(Environment.CurrentDirectory, preferences, ["--version"], cancellationToken);
        RequireSuccess(result);
        return result.StandardOutput.Trim();
    }

    /// <summary>Resolves a selected directory to a real non-bare working tree without initializing anything.</summary>
    public async Task<string> ResolveRepositoryAsync(string directory, ApplicationPreferences preferences,
        CancellationToken cancellationToken = default)
    {
        if (!Directory.Exists(directory)) throw new DirectoryNotFoundException("The selected repository folder is unavailable.");
        var result = await RunAsync(directory, preferences, ["rev-parse", "--show-toplevel"], cancellationToken);
        RequireSuccess(result);
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(result.StandardOutput.TrimEnd('\r', '\n')));
    }

    /// <summary>Collects local status, cached branch metadata, registered worktrees and queue-reservation presence.</summary>
    public async Task<RepositorySnapshot> InspectAsync(RepositoryRegistration repository, ApplicationPreferences preferences,
        CancellationToken cancellationToken = default)
    {
        var root = await ResolveRepositoryAsync(repository.Path, preferences, cancellationToken);
        // These independent commands never refresh remote refs or acquire the queue engine's ownership.
        var statusTask = RunAsync(root, preferences, ["status", "--porcelain=v1", "-z", "--untracked-files=all"], cancellationToken);
        var branchTask = RunAsync(root, preferences, ["symbolic-ref", "--quiet", "--short", "HEAD"], cancellationToken);
        var commitTask = RunAsync(root, preferences, ["rev-parse", "--verify", "HEAD"], cancellationToken);
        var commonTask = RunAsync(root, preferences, ["rev-parse", "--path-format=absolute", "--git-common-dir"], cancellationToken);
        var branchesTask = RunAsync(root, preferences, ["for-each-ref", "--format=%(refname:short)", "refs/heads/", "refs/remotes/"], cancellationToken);
        var worktreesTask = RunAsync(root, preferences, ["worktree", "list", "--porcelain", "-z"], cancellationToken);
        var defaultTask = RunAsync(root, preferences, ["for-each-ref", "--format=%(symref)", "refs/remotes/"], cancellationToken);
        var trackingTask = RunAsync(root, preferences, ["rev-list", "--left-right", "--count", "HEAD...@{upstream}"], cancellationToken);
        await Task.WhenAll(statusTask, branchTask, commitTask, commonTask, branchesTask, worktreesTask, defaultTask, trackingTask);
        foreach (var result in new[] { statusTask.Result, commonTask.Result, branchesTask.Result, worktreesTask.Result, defaultTask.Result })
            RequireSuccess(result);
        if (branchTask.Result.ExitCode is not (0 or 1)) RequireSuccess(branchTask.Result);
        var branch = branchTask.Result.ExitCode == 0 ? branchTask.Result.StandardOutput.Trim() : "Detached HEAD";
        var commit = commitTask.Result.ExitCode == 0 ? commitTask.Result.StandardOutput.Trim() : null;
        if (commit is null && branchTask.Result.ExitCode != 0) RequireSuccess(commitTask.Result);
        var defaults = Lines(defaultTask.Result.StandardOutput).Distinct().ToArray();
        var defaultBranch = defaults.Length == 1 ? defaults[0] : "Unknown — no unique cached remote HEAD";
        var tracking = trackingTask.Result.ExitCode == 0
            ? trackingTask.Result.StandardOutput.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries) : [];
        var common = commonTask.Result.StandardOutput.TrimEnd('\r', '\n');
        var queue = File.Exists(Path.Combine(common, "gameforge_queue", "configuration.json"))
            ? "Existing publisher reservation detected. Queue health and remote ownership have not been checked."
            : "No local modern publisher reservation found. Remote and legacy queue state have not been checked.";
        return new RepositorySnapshot(root, common, branch, commit, defaultBranch,
            tracking.Length == 2 ? int.Parse(tracking[0]) : null, tracking.Length == 2 ? int.Parse(tracking[1]) : null,
            await CorrectLargeFileStatusAsync(root, common, preferences, ParseStatus(statusTask.Result.StandardOutput), cancellationToken), Lines(branchesTask.Result.StandardOutput),
            ParseWorktrees(worktreesTask.Result.StandardOutput), queue, DateTimeOffset.Now,
            (await FilterNamesAsync(root, preferences, cancellationToken)).Length == 0 ? "" :
            "Filter-free inspection: external clean/process filters are disabled. Filtered working-content comparisons may appear modified; selected LFS plans verify actual pointer/content state.");
    }

    /// <summary>Recognizes unchanged LFS working content without running a repository's clean filter or downloading.</summary>
    private async Task<IReadOnlyList<ChangedFile>> CorrectLargeFileStatusAsync(string root, string common, ApplicationPreferences preferences,
        IReadOnlyList<ChangedFile> changes, CancellationToken cancellationToken)
    {
        var candidates = changes.Where(file => file.WorkingStatus == 'M' && !file.IsUntracked && !file.IsConflict).ToArray();
        if (candidates.Length == 0) return changes;
        var attributes = await RunAsync(root, preferences, ["--literal-pathspecs", "check-attr", "-z", "--stdin", "filter"], cancellationToken,
            new(SensitiveOutput: true, Input: string.Join('\0', candidates.Select(file => file.Path)) + "\0"));
        RequireSuccess(attributes);
        var parts = attributes.StandardOutput.Split('\0');
        var largePaths = new HashSet<string>(StringComparer.Ordinal);
        for (var index = 0; index + 2 < parts.Length; index += 3) if (parts[index + 2] == "lfs") largePaths.Add(parts[index]);
        if (largePaths.Count == 0) return changes;
        var indexResult = await RunAsync(root, preferences, ["ls-files", "--stage", "-z"], cancellationToken, new(SensitiveOutput: true));
        RequireSuccess(indexResult);
        var entries = RepositoryOperations.IndexEntries(indexResult.StandardOutput);
        var corrected = changes.ToList();
        foreach (var file in candidates.Where(file => largePaths.Contains(file.Path)))
        {
            if (!entries.TryGetValue(file.Path, out var entry) || !entry.EndsWith(" 0", StringComparison.Ordinal)) continue;
            var identifier = entry.Split(' ')[1];
            if (!_pointerVerification.TryGetValue(identifier, out var pointer))
            {
                var sizeResult = await RunAsync(root, preferences, ["cat-file", "-s", identifier], cancellationToken, new(SensitiveOutput: true));
                RequireSuccess(sizeResult);
                if (!long.TryParse(sizeResult.StandardOutput.Trim(), out var pointerSize) || pointerSize > 1024)
                { _pointerVerification[identifier] = ("", 0); continue; }
                var blob = await RunAsync(root, preferences, ["cat-file", "blob", identifier], cancellationToken, new(SensitiveOutput: true));
                RequireSuccess(blob);
                var match = Regex.Match(blob.StandardOutput.Replace("\r\n", "\n"), @"\Aversion https://git-lfs.github.com/spec/v1\noid sha256:([a-f0-9]{64})\nsize ([0-9]+)\n\z");
                pointer = match.Success ? (match.Groups[1].Value, long.Parse(match.Groups[2].Value)) : ("", 0);
                if (_pointerVerification.Count > 4096) _pointerVerification.Clear();
                _pointerVerification[identifier] = pointer;
            }
            if (pointer.Identifier.Length == 0) continue;
            string full;
            try { full = RepositoryOperations.LiteralPath(new(root, common, common), file.Path); }
            catch (InvalidOperationException) { continue; }
            if (!File.Exists(full)) continue;
            var information = new FileInfo(full);
            if (information.Length != pointer.Size) continue;
            var stamp = (Length: information.Length, Written: information.LastWriteTimeUtc.Ticks, Created: information.CreationTimeUtc.Ticks);
            string hash;
            if (_workingVerification.TryGetValue(full, out var prior) && (prior.Length, prior.Written, prior.Created) == stamp) hash = prior.Hash;
            else
            {
                await using var stream = new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, true);
                hash = Convert.ToHexString(await SHA256.HashDataAsync(stream, cancellationToken));
                if (_workingVerification.Count > 1024) _workingVerification.Clear();
                _workingVerification[full] = (stamp.Length, stamp.Written, stamp.Created, hash);
            }
            if (hash != pointer.Identifier.ToUpperInvariant()) continue;
            var position = corrected.IndexOf(file);
            if (file.IndexStatus == ' ') corrected.RemoveAt(position);
            else corrected[position] = file with { WorkingStatus = ' ' };
        }
        return corrected;
    }

    /// <summary>Parses NUL-separated status so spaces, renames and unusual filenames retain their exact identities.</summary>
    public static IReadOnlyList<ChangedFile> ParseStatus(string porcelain)
    {
        var entries = porcelain.Split('\0');
        var files = new List<ChangedFile>();
        for (var index = 0; index < entries.Length; index++)
        {
            var entry = entries[index];
            if (entry.Length == 0) continue;
            if (entry.Length < 4 || entry[2] != ' ') throw new InvalidDataException("Git returned malformed status output.");
            string? original = null;
            if (entry[0] is 'R' or 'C' || entry[1] is 'R' or 'C')
            {
                if (++index >= entries.Length || entries[index].Length == 0)
                    throw new InvalidDataException("Git returned a rename without its original path.");
                original = entries[index];
            }
            files.Add(new ChangedFile(entry[3..], entry[0], entry[1], original));
        }
        return files;
    }

    /// <summary>Parses worktree records without following, adopting, pruning or deleting their directories.</summary>
    public static IReadOnlyList<WorktreeObservation> ParseWorktrees(string porcelain)
    {
        var result = new List<WorktreeObservation>();
        string? path = null;
        var branch = "Detached / bare";
        var locked = false;
        var prunable = false;
        foreach (var line in porcelain.Split('\0'))
        {
            if (line.Length == 0)
            {
                if (path is not null) result.Add(new WorktreeObservation(path, branch, locked, prunable));
                path = null; branch = "Detached / bare"; locked = false; prunable = false;
            }
            else if (line.StartsWith("worktree ", StringComparison.Ordinal)) path = line[9..];
            else if (line.StartsWith("branch ", StringComparison.Ordinal)) branch = line[7..];
            else if (line.StartsWith("locked", StringComparison.Ordinal)) locked = true;
            else if (line.StartsWith("prunable", StringComparison.Ordinal)) prunable = true;
        }
        return result;
    }

    /// <summary>Executes Git without a shell; output overflow, timeout and cancellation never become success.</summary>
    internal async Task<CommandResult> RunAsync(string root, ApplicationPreferences preferences,
        IReadOnlyList<string> arguments, CancellationToken cancellationToken, GitExecutionOptions? options = null)
    {
        preferences.Validate();
        var start = new ProcessStartInfo(preferences.GitExecutable)
        {
            WorkingDirectory = root, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true,
            StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8, StandardInputEncoding = new UTF8Encoding(false)
        };
        foreach (var key in start.Environment.Keys.Where(key => key.StartsWith("GIT_", StringComparison.OrdinalIgnoreCase)).ToArray())
            start.Environment.Remove(key);
        start.Environment["GIT_TERMINAL_PROMPT"] = "0";
        start.Environment["GCM_INTERACTIVE"] = "Never";
        start.Environment["GIT_PAGER"] = "cat";
        start.Environment["GIT_OPTIONAL_LOCKS"] = "0";
        start.Environment["GIT_NO_LAZY_FETCH"] = "1";
        start.Environment["GIT_LFS_SKIP_SMUDGE"] = "1";
        if (isolatedConfigurationDirectory is not null)
        {
            start.Environment["GIT_CONFIG_NOSYSTEM"] = "1";
            start.Environment["GIT_CONFIG_GLOBAL"] = Path.Combine(isolatedConfigurationDirectory, ".gitconfig");
            start.Environment["HOME"] = isolatedConfigurationDirectory;
        }
        if (options?.Environment is not null)
            foreach (var pair in options.Environment) start.Environment[pair.Key] = pair.Value;
        foreach (var argument in new[] { "--no-optional-locks", "-c", "core.fsmonitor=false", "-c", "core.untrackedCache=false" }.Concat(arguments))
            start.ArgumentList.Add(argument);
        if (options?.Mutation != true && (arguments.Contains("status") || arguments.Contains("diff")))
        {
            // Status and diff may otherwise run repository clean filters, even with --no-ext-diff.
            // Insert overrides before the command, never edit the user's persistent filter configuration.
            var original = start.ArgumentList.ToArray(); start.ArgumentList.Clear();
            foreach (var filter in await FilterNamesAsync(root, preferences, cancellationToken))
                foreach (var option in new[] { "clean=", "process=", "smudge=", "required=false" })
                { start.ArgumentList.Add("-c"); start.ArgumentList.Add(filter + "." + option); }
            foreach (var argument in original) start.ArgumentList.Add(argument);
        }
        var operation = (options?.OperationIdentifier is null ? "" : "[" + options.OperationIdentifier + "] ") + "git " + string.Join(' ', arguments);
        diagnostics.Write("INFO", operation, $"Started {(options?.Mutation == true ? "explicit operation" : "local read")}; executable: {preferences.GitExecutable}.", root);
        var clock = Stopwatch.StartNew();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(preferences.OperationTimeoutSeconds));
        using var progressStop = new CancellationTokenSource();
        var progressTask = MonitorProgressAsync(options?.ProgressPath, timeout, preferences.OperationTimeoutSeconds, progressStop.Token);
        using var process = new OwnedChildProcess(start);
        try
        {
            timeout.Token.ThrowIfCancellationRequested();
            process.Start();
            var inputTask = WriteInputAsync(process.StandardInput, options?.Input, timeout.Token);
            var outputTask = ReadBoundedAsync(process.StandardOutput, timeout.Token, options?.Transfer == true ? () => timeout.CancelAfter(TimeSpan.FromSeconds(preferences.OperationTimeoutSeconds)) : null);
            var errorTask = ReadBoundedAsync(process.StandardError, timeout.Token, options?.Transfer == true ? () => timeout.CancelAfter(TimeSpan.FromSeconds(preferences.OperationTimeoutSeconds)) : null);
            try
            {
                await process.WaitForExitAsync(timeout.Token);
                await process.ConfirmStoppedAsync();
                await Task.WhenAll(outputTask, errorTask, inputTask);
            }
            catch
            {
                process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync(CancellationToken.None);
                await process.ConfirmStoppedAsync();
                try { await Task.WhenAll(outputTask, errorTask, inputTask); }
                catch (OperationCanceledException) { /* Both readers belong to this cancelled command. */ }
                throw;
            }
            var output = outputTask.Result;
            var error = errorTask.Result;
            if ((output.Overflow || error.Overflow) && options?.AllowTruncatedOutput != true) throw new InvalidDataException("Git output exceeded the inspection limit; no partial status was accepted.");
            var result = new CommandResult(process.ExitCode, output.Text, error.Text);
            diagnostics.Write(result.ExitCode == 0 ? "INFO" : "NOTICE", operation,
                options?.SensitiveOutput == true ? $"stdout: {output.Text.Length} characters (content withheld); stderr: {error.Text.Length} characters (content withheld)." :
                $"stdout: {result.StandardOutput}\nstderr: {result.StandardError}", root, result.ExitCode, clock.ElapsedMilliseconds);
            return result;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            diagnostics.Write("ERROR", operation, "Timed out. Prior observations remain dated; refresh explicitly to inspect again.", root,
                durationMilliseconds: clock.ElapsedMilliseconds);
            throw new TimeoutException("Git inspection exceeded its configured timeout.");
        }
        catch (Exception exception)
        {
            diagnostics.Write("ERROR", operation, exception.Message, root, durationMilliseconds: clock.ElapsedMilliseconds);
            throw;
        }
        finally
        {
            progressStop.Cancel();
            await progressTask;
        }
    }

    /// <summary>Discovers configured filter names without executing filter commands or exposing their values.</summary>
    private async Task<string[]> FilterNamesAsync(string root, ApplicationPreferences preferences, CancellationToken cancellationToken)
    {
        var result = await RunAsync(root, preferences, ["config", "--name-only", "--get-regexp", @"^filter\..*\.(clean|process|smudge|required)$"], cancellationToken, new(SensitiveOutput: true));
        if (result.ExitCode == 1) return [];
        RequireSuccess(result);
        var names = Lines(result.StandardOutput).Select(key => key[..key.LastIndexOf('.')]).Distinct().ToArray();
        if (names.Any(name => !System.Text.RegularExpressions.Regex.IsMatch(name, @"^filter\.[A-Za-z0-9_.-]+$")))
            throw new InvalidOperationException("Configured filter names cannot be safely represented by the non-executing inspection adapter.");
        return names;
    }

    /// <summary>Uses actual LFS progress-file activity for transfer inactivity and bounded live diagnostics.</summary>
    private async Task MonitorProgressAsync(string? path, CancellationTokenSource deadline, int inactivitySeconds, CancellationToken stop)
    {
        if (path is null) return;
        long length = 0;
        try
        {
            while (true)
            {
                await Task.Delay(250, stop);
                if (!File.Exists(path)) continue;
                var current = new FileInfo(path).Length;
                if (current == length) continue;
                deadline.CancelAfter(TimeSpan.FromSeconds(inactivitySeconds));
                // The client owns this append-only progress stream; never infer a percentage from elapsed time.
                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                stream.Seek(Math.Max(length, current - 4096), SeekOrigin.Begin);
                using var reader = new StreamReader(stream);
                diagnostics.Write("INFO", "LFS transfer progress", await reader.ReadToEndAsync(stop));
                length = current;
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
        catch (IOException) { diagnostics.Write("NOTICE", "LFS transfer progress", "Progress file unavailable; transfer result remains independently checked."); }
    }

    /// <summary>Drains child pipes fully while bounding retained memory and detecting incomplete evidence.</summary>
    private static async Task<(string Text, bool Overflow)> ReadBoundedAsync(StreamReader reader, CancellationToken cancellationToken, Action? activity = null)
    {
        var buffer = new char[8192];
        var retained = new StringBuilder();
        var overflow = false;
        int count;
        while ((count = await reader.ReadAsync(buffer.AsMemory(), cancellationToken)) > 0)
        {
            activity?.Invoke();
            var available = MaximumOutputCharacters - retained.Length;
            if (count > available) overflow = true;
            if (available > 0) retained.Append(buffer, 0, Math.Min(count, available));
        }
        return (retained.ToString(), overflow);
    }

    /// <summary>Supplies NUL-delimited path selections or a message through a pipe, never through a shell.</summary>
    private static async Task WriteInputAsync(StreamWriter writer, string? input, CancellationToken cancellationToken)
    {
        try
        {
            if (input is not null) await writer.WriteAsync(input.AsMemory(), cancellationToken);
        }
        finally { writer.Close(); }
    }

    /// <summary>Reports command failures with redacted stderr and an actionable preservation instruction.</summary>
    private static void RequireSuccess(CommandResult result)
    {
        if (result.ExitCode != 0)
            throw new InvalidOperationException($"Git returned exit {result.ExitCode}: {DiagnosticLog.Redact(result.StandardError.Trim())}");
    }

    /// <summary>Splits ordinary ref output; filename-bearing outputs use the separate NUL parsers.</summary>
    private static string[] Lines(string text) => text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
}
