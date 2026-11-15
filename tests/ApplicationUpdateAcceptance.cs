// IMPORTANT: Follow the selected Geurts technical, automation and folder ownership instructions.
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GeurtsGameForge.GitFlow;

internal static partial class Program
{
    /// <summary>Verifies the actual private release transport in fresh disposable storage, without launching any downloaded file.</summary>
    private static async Task<int> InspectApplicationUpdateAsync(string[] arguments)
    {
        if (arguments.Length != 2) throw new ArgumentException("Use --inspect-application-update CURRENT_VERSION.");
        var directory = Path.Combine(Path.GetTempPath(), "gitflow-update-" + Guid.NewGuid().ToString("N")[..10]); Directory.CreateDirectory(directory);
        using var client = GitHubUpdates.CreateClient(); var updates = new GitHubUpdates(client);
        var credential = await GitHubUpdateCredentials.ReadAsync("git", directory, CancellationToken.None);
        var release = await updates.CheckAsync(arguments[1], credential, CancellationToken.None);
        var installer = release is null ? null : await updates.DownloadAsync(release, arguments[1], credential, Path.Combine(directory, "download"), CancellationToken.None);
        var report = new { repository = GitHubUpdates.Repository, currentVersion = arguments[1], release, installer, installerExecuted = false, fixture = directory, observedAt = DateTimeOffset.UtcNow };
        await File.WriteAllTextAsync(Path.Combine(directory, "private-update-read.json"), JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine(JsonSerializer.Serialize(new { fixture = directory, release = release?.Version, downloadedAndVerified = installer is not null, installerExecuted = false })); return 0;
    }

    /// <summary>Exercises private-download authorization, exact asset verification and safe handoff failures without installing software or using real credentials.</summary>
    private static async Task ApplicationUpdatesAsync()
    {
        var directory = Path.Combine(_root, "updates"); Directory.CreateDirectory(directory);
        var content = Encoding.UTF8.GetBytes("Synthetic fixture installer. Never execute this file.");
        var digest = Convert.ToHexString(SHA256.HashData(content));
        var metadata = UpdateMetadata("0.8.0", content.Length, digest);
        using var handler = new UpdateFixtureTransport(async (request, cancellationToken) =>
        {
            await Task.Yield(); cancellationToken.ThrowIfCancellationRequested();
            if (request.RequestUri!.Host == "api.github.com")
            {
                Assert(request.Headers.Authorization?.Parameter == "synthetic_credential", "Private API did not receive the intended fixture credential.");
                if (request.RequestUri.AbsolutePath.EndsWith("assets/21")) return new HttpResponseMessage(HttpStatusCode.Redirect) { Headers = { Location = new Uri("https://release-assets.githubusercontent.com/fixture-installer") } };
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(metadata) };
            }
            Assert(request.RequestUri.Host == "release-assets.githubusercontent.com" && request.Headers.Authorization is null, "Credential leaked to download storage.");
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(content) };
        });
        using var client = new HttpClient(handler); var updates = new GitHubUpdates(client);
        var release = await updates.CheckAsync("0.7.0", "synthetic_credential", CancellationToken.None) ?? throw new IOException("New release was hidden.");
        var installer = await updates.DownloadAsync(release, "0.7.0", "synthetic_credential", Path.Combine(directory, "download"), CancellationToken.None);
        Assert(File.ReadAllBytes(installer).SequenceEqual(content), "Verified installer bytes changed.");
        using (var document = JsonDocument.Parse(metadata)) Assert(GitHubUpdates.ReadRelease(document.RootElement, "0.9.0") is null, "A downgrade was offered.");
        using (var document = JsonDocument.Parse(metadata.Replace("sha256:" + digest, "sha256:missing")))
        {
            try { GitHubUpdates.ReadRelease(document.RootElement, "0.7.0"); throw new InvalidOperationException("Missing digest accepted."); } catch (IOException) { }
        }
        using (var badHandler = new UpdateFixtureTransport((request, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = request.RequestUri!.AbsolutePath.EndsWith("assets/21") ? new ByteArrayContent(Encoding.UTF8.GetBytes(new string('x', content.Length))) : new StringContent(metadata) })))
        using (var badClient = new HttpClient(badHandler))
        {
            var target = Path.Combine(directory, "bad-download");
            try { await new GitHubUpdates(badClient).DownloadAsync(release, "0.7.0", "synthetic_credential", target, CancellationToken.None); throw new InvalidOperationException("Corrupt download accepted."); } catch (IOException) { }
            Assert(!File.Exists(Path.Combine(target, release.AssetName)), "Corrupt bytes became an executable update.");
        }
        using (var hostileHandler = new UpdateFixtureTransport((request, _) => Task.FromResult(request.RequestUri!.AbsolutePath.EndsWith("assets/21") ? new HttpResponseMessage(HttpStatusCode.Redirect) { Headers = { Location = new Uri("https://untrusted.invalid/update") } } : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(metadata) })))
        using (var hostileClient = new HttpClient(hostileHandler))
        {
            try { await new GitHubUpdates(hostileClient).DownloadAsync(release, "0.7.0", "synthetic_credential", Path.Combine(directory, "redirect"), CancellationToken.None); throw new InvalidOperationException("Untrusted redirect accepted."); } catch (IOException) { }
        }
        using (var cancelled = new CancellationTokenSource())
        {
            cancelled.Cancel();
            try { await updates.DownloadAsync(release, "0.7.0", "synthetic_credential", Path.Combine(directory, "cancelled"), cancelled.Token); throw new InvalidOperationException("Cancelled update continued."); } catch (OperationCanceledException) { }
        }
        // All installer/restart effects below are fixture adapters. No real Setup, registry change or desktop close occurs.
        foreach (var outcome in new[] { "success", "installer_failure", "tampered", "parent_open", "verify_failure" })
        {
            var stage = Path.Combine(directory, outcome); Directory.CreateDirectory(stage);
            var application = Path.Combine(stage, "installed"); var data = Path.Combine(stage, "data"); Directory.CreateDirectory(application); Directory.CreateDirectory(data);
            var manifest = Path.Combine(application, "installation.manifest");
            File.WriteAllLines(manifest, new[] { "geurts_gitflow_installation_v1", ApplicationUpdateHandoff.ApplicationIdentity, "0.7.0", "file|" + ApplicationUpdateHandoff.ExecutableName });
            File.WriteAllText(Path.Combine(application, ApplicationUpdateHandoff.ExecutableName), "Synthetic installed app");
            foreach (var name in new[] { "settings.json", "queue.sqlite3", "history.json", "auth.json" }) File.WriteAllText(Path.Combine(data, name), "preserve fixture " + name);
            var before = Directory.GetFiles(data).ToDictionary(path => Path.GetFileName(path)!, path => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))));
            var staged = Path.Combine(stage, release.AssetName); File.WriteAllBytes(staged, content);
            var plan = new ApplicationUpdatePlan(1, release.Version, staged, digest, content.Length, application, data, Environment.ProcessId, DateTime.UtcNow.Ticks);
            var planPath = Path.Combine(stage, "plan.json"); File.WriteAllText(planPath, JsonSerializer.Serialize(plan));
            var host = new UpdateFixtureHost(application, outcome);
            var code = await ApplicationUpdateHandoff.ApplyAsync(planPath, host, CancellationToken.None);
            Assert((code == 0) == (outcome == "success"), "Unexpected fixture update outcome: " + outcome);
            Assert(host.Restarted == (outcome == "success") && (!host.Restarted || host.RestartData == data), "Failed update restarted or changed its data folder.");
            Assert(host.InstallCalls == (outcome is "parent_open" or "tampered" ? 0 : 1), "Installer ran before parent shutdown or after tampering.");
            foreach (var entry in before) Assert(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(data, entry.Key!)))) == entry.Value, "Update mutated preserved fixture settings/tasks/history/credentials.");
            using var receipt = JsonDocument.Parse(File.ReadAllText(Path.Combine(stage, "result.json")));
            Assert(receipt.RootElement.GetProperty("state").GetString() == (outcome == "success" ? "Restart pending" : "Failed"), "Launch acknowledgment was presented as verified startup.");
        }
    }

    /// <summary>Creates GitHub-shaped release data containing synthetic installer identities only.</summary>
    private static string UpdateMetadata(string version, long size, string digest) => JsonSerializer.Serialize(new { id = 10, draft = false, prerelease = false, tag_name = "v" + version, body = "Fixture release notes", assets = new[] { new { id = 21, name = $"GeurtsGameForge-GitFlow-{version}-Setup-win-x64.exe", size, digest = "sha256:" + digest, state = "uploaded" } } });

    /// <summary>Supplies deterministic HTTP responses without opening sockets or contacting GitHub.</summary>
    private sealed class UpdateFixtureTransport(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        /// <summary>Routes one request through fixture assertions and synthetic response data.</summary>
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => respond(request, cancellationToken);
    }

    /// <summary>Models shutdown, install, verification and restart effects exclusively in a disposable directory.</summary>
    private sealed class UpdateFixtureHost(string installationDirectory, string outcome) : IApplicationUpdateHost
    {
        public string InstallationDirectory => installationDirectory;
        public bool Restarted { get; private set; }
        public string RestartData { get; private set; } = "";
        public int InstallCalls { get; private set; }
        private bool _parentExited;

        /// <summary>Models an exact parent exit, retained open parent or installer tampering before dispatch.</summary>
        public Task WaitForParentAsync(ApplicationUpdatePlan plan, CancellationToken cancellationToken)
        {
            if (outcome == "parent_open") throw new OperationCanceledException("Fixture parent remained open.");
            if (outcome == "tampered") File.AppendAllText(plan.Installer, "changed after approval");
            _parentExited = true; return Task.CompletedTask;
        }

        /// <summary>Records fixture dispatch and changes only its synthetic version manifest.</summary>
        public Task<int> InstallAsync(ApplicationUpdatePlan plan, string logPath, CancellationToken cancellationToken)
        {
            Assert(_parentExited, "Installer dispatched before desktop exit."); InstallCalls++;
            if (outcome == "installer_failure") return Task.FromResult(5);
            var manifest = Path.Combine(installationDirectory, "installation.manifest"); var lines = File.ReadAllLines(manifest); lines[2] = plan.Version; File.WriteAllLines(manifest, lines);
            return Task.FromResult(0);
        }

        /// <summary>Models post-install failure independently of an installer exit code.</summary>
        public void VerifyInstalled(ApplicationUpdatePlan plan)
        {
            if (outcome == "verify_failure") throw new IOException("Fixture binary verification failed.");
            Assert(File.ReadAllLines(Path.Combine(installationDirectory, "installation.manifest"))[2] == plan.Version, "Fixture installer did not apply the expected version.");
        }

        /// <summary>Records the exact restart profile without starting a process.</summary>
        public void Restart(ApplicationUpdatePlan plan, string receipt) { Restarted = true; RestartData = plan.DataDirectory; }
    }
}
