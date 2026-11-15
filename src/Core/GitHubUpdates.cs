// IMPORTANT: Follow the selected Geurts technical, automation and folder ownership instructions.
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GeurtsGameForge.GitFlow;

/// <summary>Binds a stable public release to one exact installer asset and GitHub-provided digest.</summary>
public sealed record ApplicationUpdateRelease(string Version, long ReleaseIdentifier, long AssetIdentifier, string AssetName, long Size, string Sha256, string Notes);

/// <summary>Reads public release metadata and downloads verified installers without credentials, Git or account access.</summary>
public sealed class GitHubUpdates(HttpClient client)
{
    public const string Repository = "Geurtsy/GeurtsGameForgeStandaloneGitFlow-Downloads";
    public const long MaximumInstallerSize = 512L * 1024 * 1024;
    private const string ApiRoot = "https://api.github.com/repos/" + Repository;

    /// <summary>Constructs a redirect-controlled HTTP transport; network calls occur only after a user action.</summary>
    public static HttpClient CreateClient() => new(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromMinutes(10) };

    /// <summary>Parses only numeric stable versions, rejecting ambiguous tags and downgrade requests.</summary>
    public static Version ParseVersion(string value) => Regex.IsMatch(value, @"^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)$") && Version.TryParse(value, out var parsed) ? parsed : throw new IOException("The release has an unsupported version number.");

    /// <summary>Checks the public downloads repository anonymously; application source remains in a separate private repository.</summary>
    public async Task<ApplicationUpdateRelease?> CheckAsync(string currentVersion, CancellationToken cancellationToken)
    {
        using var document = await MetadataAsync(ApiRoot + "/releases/latest", cancellationToken);
        return ReadRelease(document.RootElement, currentVersion);
    }

    /// <summary>Validates the exact release asset, retaining unknown, draft or incomplete releases as errors instead of update success.</summary>
    public static ApplicationUpdateRelease? ReadRelease(JsonElement value, string currentVersion)
    {
        if (value.GetProperty("draft").GetBoolean() || value.GetProperty("prerelease").GetBoolean()) throw new IOException("Only published stable releases can update GitFlow.");
        var tag = value.GetProperty("tag_name").GetString() ?? "";
        if (!tag.StartsWith('v')) throw new IOException("The release tag does not identify a GitFlow version.");
        var version = tag[1..]; var parsed = ParseVersion(version);
        if (parsed <= ParseVersion(currentVersion)) return null;
        var name = $"GeurtsGameForge-GitFlow-{version}-Setup-win-x64.exe";
        var assets = value.GetProperty("assets").EnumerateArray().Where(asset => asset.GetProperty("name").GetString() == name).ToArray();
        if (assets.Length != 1) throw new IOException("The release is missing its unique Windows installer.");
        var asset = assets[0]; var digest = asset.GetProperty("digest").GetString() ?? "";
        var size = asset.GetProperty("size").GetInt64(); var identifier = asset.GetProperty("id").GetInt64();
        if (!Regex.IsMatch(digest, "^sha256:[0-9a-fA-F]{64}$") || size <= 0 || size > MaximumInstallerSize || identifier <= 0 || asset.GetProperty("state").GetString() != "uploaded") throw new IOException("The installer has no valid size or SHA-256 digest. It will not be run.");
        var releaseIdentifier = value.GetProperty("id").GetInt64();
        if (releaseIdentifier <= 0) throw new IOException("The release identity is invalid.");
        return new(version, releaseIdentifier, identifier, name, size, digest[7..].ToUpperInvariant(), (value.GetProperty("body").GetString() ?? "")[..Math.Min(20000, (value.GetProperty("body").GetString() ?? "").Length)]);
    }

    /// <summary>Rechecks the reviewed release and streams its exact bytes to a new staging directory; partial files are never executable installers.</summary>
    public async Task<string> DownloadAsync(ApplicationUpdateRelease release, string currentVersion, string directory, CancellationToken cancellationToken)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken); deadline.CancelAfter(TimeSpan.FromMinutes(10)); cancellationToken = deadline.Token;
        using var metadata = await MetadataAsync(ApiRoot + "/releases/" + release.ReleaseIdentifier, cancellationToken);
        if (ReadRelease(metadata.RootElement, currentVersion) != release) throw new IOException("The release changed after checking. Check for updates again.");
        RepositoryOperations.RejectLinks(directory); Directory.CreateDirectory(directory);
        var partial = Path.Combine(directory, release.AssetName + ".partial"); var destination = Path.Combine(directory, release.AssetName);
        if (destination.Length > 259 || File.Exists(destination) || File.Exists(partial)) throw new IOException("Choose fresh, short update storage.");
        var address = new Uri(ApiRoot + "/releases/assets/" + release.AssetIdentifier);
        for (var redirects = 0; redirects < 5; redirects++)
        {
            using var request = Request(address.ToString(), "application/octet-stream");
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (response.StatusCode is HttpStatusCode.Redirect or HttpStatusCode.MovedPermanently or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect)
            {
                var location = response.Headers.Location ?? throw new IOException("The installer download returned no location.");
                address = location.IsAbsoluteUri ? location : new Uri(address, location);
                if (address.Scheme != "https" || address.UserInfo.Length > 0 || address.Port != 443 || address.Host is not ("release-assets.githubusercontent.com" or "objects.githubusercontent.com" or "github.com")) throw new IOException("The installer download redirected to an unsupported host.");
                continue;
            }
            RequireSuccess(response);
            if (response.Content.Headers.ContentLength is { } length && length != release.Size) throw new IOException("The installer download size differs from its release.");
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            await using (var input = await response.Content.ReadAsStreamAsync(cancellationToken))
            await using (var output = new FileStream(partial, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536, true))
            {
                var buffer = new byte[65536]; long count = 0; int read;
                while ((read = await input.ReadAsync(buffer, cancellationToken)) > 0)
                {
                    count += read; if (count > release.Size) throw new IOException("The installer exceeds its declared size.");
                    hash.AppendData(buffer, 0, read); await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                }
                if (count != release.Size || Convert.ToHexString(hash.GetHashAndReset()) != release.Sha256) throw new IOException("Installer verification failed. The downloaded file will not be run.");
                output.Flush(true);
            }
            File.Move(partial, destination); return destination;
        }
        throw new IOException("Too many installer download redirects.");
    }

    /// <summary>Reads bounded GitHub metadata without exposing response bodies or credential-bearing URLs in failures.</summary>
    private async Task<JsonDocument> MetadataAsync(string address, CancellationToken cancellationToken)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken); deadline.CancelAfter(TimeSpan.FromSeconds(30)); cancellationToken = deadline.Token;
        using var request = Request(address, "application/vnd.github+json");
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken); RequireSuccess(response);
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken); using var memory = new MemoryStream();
        var buffer = new byte[8192]; int read;
        while ((read = await stream.ReadAsync(buffer, cancellationToken)) > 0) { if (memory.Length + read > 2 * 1024 * 1024) throw new IOException("Update metadata is too large."); memory.Write(buffer, 0, read); }
        return JsonDocument.Parse(memory.ToArray());
    }

    /// <summary>Creates an anonymous request; application updates never query or send stored account credentials.</summary>
    private static HttpRequestMessage Request(string address, string accept)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, address);
        request.Headers.UserAgent.ParseAdd("GeurtsGameForge-GitFlow-Updater/1.0"); request.Headers.Accept.ParseAdd(accept);
        request.Headers.Add("X-GitHub-Api-Version", "2022-11-28");
        return request;
    }

    /// <summary>Reports public-feed and service failures without treating unavailable releases as up-to-date.</summary>
    private static void RequireSuccess(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode) return;
        throw new IOException(response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden
            ? "The public update service is unavailable or temporarily rate-limited. No GitHub sign-in is needed; try again later."
            : "GitHub update request failed (HTTP " + (int)response.StatusCode + "). Try again later.");
    }
}
