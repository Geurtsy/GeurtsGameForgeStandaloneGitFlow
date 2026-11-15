// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Diagnostics;
using GeurtsGameForge.GitFlow;

/// <summary>Provides controlled local LFS transfer fixtures without production remotes or credentials.</summary>
internal static partial class Program
{
    /// <summary>Creates a repository using installed LFS filters and a fixture-owned shared cache.</summary>
    private static async Task<(string Root, RepositoryOperations Operations, LargeFileService LargeFiles, OperationJournal Journal, RepositoryIdentity Identity)> LargeFixtureAsync(string name, string? endpoint = null)
    {
        var root = await RepositoryAsync(name);
        var cache = Path.Combine(_root, "shared-lfs-cache");
        await GitAsync(root, "config", "lfs.storage", cache);
        await GitAsync(root, "lfs", "install", "--local");
        if (endpoint is not null)
        {
            await GitAsync(root, "remote", "add", "fixture", "http://127.0.0.1:9/unused-git");
            await GitAsync(root, "config", "remote.fixture.lfsurl", endpoint);
        }
        await File.WriteAllTextAsync(Path.Combine(root, ".gitattributes"), "*.asset filter=lfs diff=lfs merge=lfs -text\n");
        await File.WriteAllBytesAsync(Path.Combine(root, "first café.asset"), Encoding.UTF8.GetBytes(name + " first real asset bytes\n"));
        await File.WriteAllBytesAsync(Path.Combine(root, "second.asset"), Encoding.UTF8.GetBytes(name + " second real asset bytes\n"));
        await GitAsync(root, "add", "--", ".gitattributes", "first café.asset", "second.asset");
        await GitAsync(root, "commit", "-m", "LFS fixture");
        foreach (var path in new[] { "first café.asset", "second.asset" })
            await File.WriteAllTextAsync(Path.Combine(root, path), (await GitAsync(root, "show", "HEAD:" + path)) + "\n");
        var log = new DiagnosticLog(Path.Combine(_root, "lfs-logs-" + name));
        var client = new GitClient(log, _root);
        var journal = new OperationJournal(Path.Combine(_root, "coordination"));
        var operations = new RepositoryOperations(client, log, journal);
        var identity = await operations.IdentityAsync(root, new(), default);
        return (root, operations, new LargeFileService(client, operations, log, journal), journal, identity);
    }

    /// <summary>Proves cached checkout does not contact a server, overwrite modified files or repeatedly hash cache objects.</summary>
    private static async Task LargeFileCachedAsync()
    {
        using var server = new TransferFixture();
        var fixture = await LargeFixtureAsync("m2-lfs-cached", server.Endpoint);
        var originalSecond = await File.ReadAllBytesAsync(Path.Combine(fixture.Root, "second.asset"));
        await File.WriteAllTextAsync(Path.Combine(fixture.Root, "second.asset"), "modified working asset\n");
        var plan = await fixture.LargeFiles.PlanAsync(fixture.Identity, new(), ["first café.asset", "second.asset"], "fixture", default);
        Assert(plan.Entries.Single(value => value.Path == "first café.asset").Status == "VERIFIED_LOCAL", "Existing cached object was not verified.");
        Assert(!plan.Entries.Single(value => value.Path == "second.asset").Eligible, "Modified asset remained eligible.");
        var hashes = fixture.LargeFiles.IntegrityChecks;
        await fixture.LargeFiles.PlanAsync(fixture.Identity, new(), ["first café.asset", "second.asset"], "fixture", default);
        Assert(fixture.LargeFiles.IntegrityChecks == hashes, "Unchanged cache objects were rehashed.");
        var result = await fixture.LargeFiles.ExecuteAsync(plan, new(), plan.Operation.TrustFingerprint, false, default);
        Assert(result.State == "SUCCEEDED", "Cached materialisation failed: " + result.Detail);
        Assert(server.RequestedObjects.Count == 0 && server.BatchRequests == 0, "Cached-only contacted the network.");
        Assert((await File.ReadAllTextAsync(Path.Combine(fixture.Root, "first café.asset"))).Contains("real asset bytes"), "Pointer was not populated.");
        Assert(await File.ReadAllTextAsync(Path.Combine(fixture.Root, "second.asset")) == "modified working asset\n", "Modified asset was overwritten.");
        var observed = await Client("lfs-filter-free-status").InspectAsync(Registration(fixture.Root), new(), default);
        Assert(!observed.Changes.Any(value => value.Path == "first café.asset") && observed.Changes.Any(value => value.Path == "second.asset"), "Filter-free status failed to distinguish verified materialised content from modified LFS content.");
        Assert(originalSecond.Length != 0, "Fixture pointer was invalid.");
        // The second repository uses the same fixture cache, which must remain intact without pruning.
        var cache = plan.MediaDirectory;
        var preservedObject = plan.Entries[0].CachePath;
        var bytes = await File.ReadAllBytesAsync(preservedObject);
        var other = await LargeFixtureAsync("m2-lfs-shared");
        Assert(File.Exists(preservedObject) && (await File.ReadAllBytesAsync(preservedObject)).SequenceEqual(bytes), "Another repository modified shared cache objects.");
        await File.WriteAllBytesAsync(Path.Combine(other.Root, "first café.asset"), bytes);
        await GitAsync(other.Root, "add", "first café.asset"); await GitAsync(other.Root, "commit", "-m", "reuse identical fixture object");
        await File.WriteAllTextAsync(Path.Combine(other.Root, "first café.asset"), (await GitAsync(other.Root, "show", "HEAD:first café.asset")) + "\n");
        var sharedPlan = await other.LargeFiles.PlanAsync(other.Identity, new(), ["first café.asset"], "", default);
        Assert(sharedPlan.MediaDirectory == cache && sharedPlan.Entries.Single().CachePath == preservedObject && sharedPlan.Entries.Single().Status == "VERIFIED_LOCAL", "An identical object in the shared cache was not reused.");
        File.Delete(preservedObject);
        var destination = Path.Combine(_root, "missing-lfs-worktree");
        var parentBytes = await File.ReadAllBytesAsync(Path.Combine(fixture.Root, "first café.asset"));
        await ActAsync(fixture.Operations, fixture.Root, "worktree", argument: "feature/missing-lfs", destination: destination);
        Assert((await File.ReadAllTextAsync(Path.Combine(destination, "first café.asset"))).StartsWith("version https://git-lfs"), "Worktree creation silently materialised/downloaded a missing object.");
        Assert(server.BatchRequests == 0 && server.RequestedObjects.Count == 0, "Worktree creation downloaded LFS objects.");
        Assert((await File.ReadAllBytesAsync(Path.Combine(fixture.Root, "first café.asset"))).SequenceEqual(parentBytes), "Worktree creation changed the primary checkout's LFS data.");
    }

    /// <summary>Uses the real installed LFS client against a local basic-transfer fixture and checks exact object requests.</summary>
    private static async Task LargeFileDownloadAsync()
    {
        using var server = new TransferFixture();
        var fixture = await LargeFixtureAsync("m2-lfs-download", server.Endpoint);
        var first = await fixture.LargeFiles.PlanAsync(fixture.Identity, new(), ["first café.asset"], "fixture", default);
        var selected = first.Entries.Single();
        server.Objects[selected.ObjectIdentifier] = await File.ReadAllBytesAsync(selected.CachePath);
        File.Delete(selected.CachePath); // Fixture owns this disposable cache; the application never deletes it.
        await GitAsync(fixture.Root, "config", "lfs.fetchrecentalways", "true");
        await GitAsync(fixture.Root, "config", "lfs.fetchrecentrefsdays", "1000");
        await GitAsync(fixture.Root, "config", "lfs.fetchinclude", "*");
        var plan = await fixture.LargeFiles.PlanAsync(fixture.Identity, new(), [selected.Path], "fixture", default);
        await ExpectFailureAsync(() => fixture.LargeFiles.ExecuteAsync(plan, new(), plan.Operation.TrustFingerprint, false, default), "Cached-only downloaded a missing object.");
        Assert(server.BatchRequests == 0, "Cached-only contacted the endpoint.");
        var result = await fixture.LargeFiles.ExecuteAsync(plan, new(), plan.Operation.TrustFingerprint, true, default);
        Assert(result.State == "SUCCEEDED", "Scoped download/materialisation failed: " + result.Detail);
        Assert(server.RequestedObjects.All(value => value == selected.ObjectIdentifier) && server.RequestedObjects.Count == 1, "Transfer scope expanded or duplicated object requests.");
        Assert((await File.ReadAllTextAsync(Path.Combine(fixture.Root, "second.asset"))).StartsWith("version https://git-lfs"), "Unselected pointer was materialised.");
        Assert(Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(Path.Combine(fixture.Root, selected.Path)))) == selected.ObjectIdentifier.ToUpperInvariant(), "Downloaded bytes were not verified.");
        await ExpectFailureAsync(() => fixture.LargeFiles.ExecuteAsync(plan, new(), plan.Operation.TrustFingerprint, true, default), "Completed download was replayed.");
        Assert(server.RequestedObjects.Count == 1, "Repeat click downloaded again.");
    }

    /// <summary>Preserves corrupt objects, refused scopes and valid partial cache data through transfer cancellation/failure.</summary>
    private static async Task LargeFileFailuresAsync()
    {
        using var server = new TransferFixture();
        var fixture = await LargeFixtureAsync("m2-lfs-failures", server.Endpoint);
        var original = await fixture.LargeFiles.PlanAsync(fixture.Identity, new(), ["first café.asset"], "fixture", default);
        var selected = original.Entries.Single();
        var valid = await File.ReadAllBytesAsync(selected.CachePath);
        await File.WriteAllTextAsync(selected.CachePath, "corrupted fixture object");
        var corrupt = await fixture.LargeFiles.PlanAsync(fixture.Identity, new(), [selected.Path], "fixture", default);
        Assert(corrupt.Entries.Single().Status == "CORRUPT", "Corrupt cache data was accepted.");
        await ExpectFailureAsync(() => fixture.LargeFiles.ExecuteAsync(corrupt, new(), corrupt.Operation.TrustFingerprint, true, default), "Corrupt shared cache object was automatically replaced.");
        Assert(await File.ReadAllTextAsync(selected.CachePath) == "corrupted fixture object", "Corrupt cache evidence was deleted.");
        File.Delete(selected.CachePath);
        var missing = await fixture.LargeFiles.PlanAsync(fixture.Identity, new(), [selected.Path], "fixture", default);
        var failed = await fixture.LargeFiles.ExecuteAsync(missing, new(), missing.Operation.TrustFingerprint, true, default);
        Assert(failed.State == "REVIEW_REQUIRED" && (await File.ReadAllTextAsync(Path.Combine(fixture.Root, selected.Path))).StartsWith("version https://git-lfs"), "Transfer failure fabricated populated content.");
        await fixture.Operations.AcknowledgeAsync(fixture.Identity, missing.Operation.Identifier);
        server.Objects[selected.ObjectIdentifier] = valid; server.DelayMilliseconds = 3000; server.ResetDownloadSignal();
        missing = await fixture.LargeFiles.PlanAsync(fixture.Identity, new(), [selected.Path], "fixture", default);
        using var cancellation = new CancellationTokenSource();
        var execution = fixture.LargeFiles.ExecuteAsync(missing, new(), missing.Operation.TrustFingerprint, true, cancellation.Token);
        await server.DownloadStarted.Task.WaitAsync(TimeSpan.FromSeconds(30));
        cancellation.Cancel();
        var cancelled = await execution;
        Assert(cancelled.State == "REVIEW_REQUIRED", "Cancelled transfer was labelled successful.");
        Assert((await File.ReadAllTextAsync(Path.Combine(fixture.Root, selected.Path))).StartsWith("version https://git-lfs"), "Cancelled transfer replaced a pointer with blank content.");
        await fixture.Operations.AcknowledgeAsync(fixture.Identity, missing.Operation.Identifier);
        await File.WriteAllBytesAsync(selected.CachePath, valid);
        var log = new DiagnosticLog(Path.Combine(_root, "injected-lfs-failures"));
        var client = new GitClient(log, _root);
        var operations = new RepositoryOperations(client, log, fixture.Journal);
        var service = new LargeFileService(client, operations, log, fixture.Journal);
        var preferences = new ApplicationPreferences { GitExecutable = Environment.ProcessPath! };
        foreach (var failureMode in new[] { "disk full", "permission denied" })
        {
            try
            {
                Environment.SetEnvironmentVariable("GITFLOW_ACCEPTANCE_FORWARD_GIT", failureMode);
                var failurePlan = await service.PlanAsync(fixture.Identity, preferences, [selected.Path], "fixture", default);
                var failureResult = await service.ExecuteAsync(failurePlan, preferences, failurePlan.Operation.TrustFingerprint, false, default);
                Assert(failureResult.State == "REVIEW_REQUIRED" && failureResult.Detail.Contains(failureMode), "Injected filesystem failure was not visible.");
                Assert((await File.ReadAllBytesAsync(selected.CachePath)).SequenceEqual(valid), "Filesystem failure corrupted usable cache data.");
                Assert((await File.ReadAllTextAsync(Path.Combine(fixture.Root, selected.Path))).StartsWith("version https://git-lfs"), "Failed checkout created a blank asset.");
                await fixture.Operations.AcknowledgeAsync(fixture.Identity, failurePlan.Operation.Identifier);
            }
            finally { Environment.SetEnvironmentVariable("GITFLOW_ACCEPTANCE_FORWARD_GIT", null); }
        }
    }

    /// <summary>Forwards real Git operations except one deterministic checkout failure; never invokes production endpoints.</summary>
    private static int ForwardGit(string[] arguments, string failureMode)
    {
        if (failureMode.StartsWith("queue_delay|", StringComparison.Ordinal) && arguments.Contains("status"))
        { File.AppendAllText(failureMode[12..], "started\n"); Thread.Sleep(60000); return 0; }
        if (arguments.Contains("lfs") && arguments.Contains("checkout")) { Console.Error.WriteLine(failureMode); return 1; }
        var start = new ProcessStartInfo("git") { UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        using var child = Process.Start(start)!;
        var output = child.StandardOutput.ReadToEndAsync(); var error = child.StandardError.ReadToEndAsync();
        child.StandardInput.Write(Console.In.ReadToEnd()); child.StandardInput.Close();
        child.WaitForExit(); Console.Out.Write(output.GetAwaiter().GetResult()); Console.Error.Write(error.GetAwaiter().GetResult());
        return child.ExitCode;
    }

    /// <summary>Implements only a disposable loopback LFS test endpoint; production uses the installed LFS client.</summary>
    private sealed class TransferFixture : IDisposable
    {
        private readonly HttpListener _listener = new();
        private readonly CancellationTokenSource _stop = new();
        private readonly Task _server;
        public ConcurrentDictionary<string, byte[]> Objects { get; } = new();
        public ConcurrentBag<string> RequestedObjects { get; } = new();
        public int BatchRequests;
        public int DelayMilliseconds;
        public string Endpoint { get; }
        public TaskCompletionSource<bool> DownloadStarted { get; private set; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>Creates a fresh signal so cancellation is injected after the actual download request starts.</summary>
        public void ResetDownloadSignal() => DownloadStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>Binds a temporary loopback-only port without contacting any production provider.</summary>
        public TransferFixture()
        {
            var reservation = new TcpListener(IPAddress.Loopback, 0); reservation.Start();
            var port = ((IPEndPoint)reservation.LocalEndpoint).Port; reservation.Stop();
            Endpoint = $"http://127.0.0.1:{port}/lfs";
            _listener.Prefixes.Add($"http://127.0.0.1:{port}/"); _listener.Start();
            _server = ServeAsync();
        }

        /// <summary>Serves real batch/object requests and retains exact requested object identities.</summary>
        private async Task ServeAsync()
        {
            try
            {
                while (!_stop.IsCancellationRequested)
                {
                    var context = await _listener.GetContextAsync().WaitAsync(_stop.Token);
                    _ = RespondAsync(context);
                }
            }
            catch (Exception exception) when (exception is OperationCanceledException or HttpListenerException or ObjectDisposedException) { }
        }

        /// <summary>Returns a standard basic-transfer response or a deliberately unavailable/delayed object.</summary>
        private async Task RespondAsync(HttpListenerContext context)
        {
            try
            {
                if (context.Request.Url!.AbsolutePath.EndsWith("/objects/batch", StringComparison.Ordinal))
                {
                    Interlocked.Increment(ref BatchRequests);
                    using var request = await JsonDocument.ParseAsync(context.Request.InputStream, cancellationToken: _stop.Token);
                    var objects = request.RootElement.GetProperty("objects").EnumerateArray().Select(value =>
                    {
                        var identifier = value.GetProperty("oid").GetString()!;
                        return new { oid = identifier, size = value.GetProperty("size").GetInt64(), actions = new { download = new { href = Endpoint + "/objects/" + identifier } } };
                    }).ToArray();
                    var body = JsonSerializer.SerializeToUtf8Bytes(new { transfer = "basic", objects });
                    context.Response.ContentType = "application/vnd.git-lfs+json";
                    context.Response.ContentLength64 = body.Length; await context.Response.OutputStream.WriteAsync(body, _stop.Token);
                }
                else
                {
                    var identifier = context.Request.Url.Segments.Last(); RequestedObjects.Add(identifier);
                    DownloadStarted.TrySetResult(true);
                    if (!Objects.TryGetValue(identifier, out var body)) context.Response.StatusCode = 404;
                    else
                    {
                        if (DelayMilliseconds > 0) await Task.Delay(DelayMilliseconds, _stop.Token);
                        context.Response.ContentLength64 = body.Length;
                        await context.Response.OutputStream.WriteAsync(body, _stop.Token);
                    }
                }
            }
            catch (Exception exception) when (exception is IOException or HttpListenerException or OperationCanceledException or ObjectDisposedException) { }
            finally { try { context.Response.Close(); } catch (ObjectDisposedException) { } }
        }

        /// <summary>Stops only this fixture's listener and retains all repository/cache evidence.</summary>
        public void Dispose()
        {
            _stop.Cancel(); _listener.Close(); _server.GetAwaiter().GetResult();
            _stop.Dispose();
        }
    }
}
