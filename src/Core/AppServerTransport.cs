// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;

namespace GeurtsGameForge.GitFlow;

/// <summary>Represents an RPC failure without retaining raw provider payloads or authentication material.</summary>
public sealed class AppServerException(string message) : IOException(message);

/// <summary>Owns bounded bidirectional JSON-line RPC over an application-owned, job-contained stdio process.</summary>
public sealed class AppServerTransport : IAsyncDisposable
{
    internal Action<string>? TestPublicFailure;
    private readonly OwnedChildProcess _process;
    private readonly ConcurrentDictionary<string, TaskCompletionSource<JsonElement>> _requests = new();
    private readonly SemaphoreSlim _writer = new(1, 1);
    private readonly SemaphoreSlim _stopGate = new(1, 1);
    private readonly CancellationTokenSource _lifetime = new();
    private readonly Channel<JsonElement> _events = Channel.CreateBounded<JsonElement>(new BoundedChannelOptions(64) { SingleReader = true, SingleWriter = true });
    private readonly Task _reader;
    private readonly Task _errorDrain;
    private long _nextIdentifier;
    private bool _stopped;
    private bool _closing;
    public string ConnectionIdentifier { get; } = Guid.NewGuid().ToString("N");
    public OwnedProcessEvidence ProcessEvidence => _process.Evidence;
    public ChannelReader<JsonElement> Events => _events.Reader;
    public string Failure { get; private set; } = "";

    /// <summary>Starts only the configured executable; stdout is reserved for protocol and stderr is withheld.</summary>
    public AppServerTransport(ProcessStartInfo start)
    {
        _process = new OwnedChildProcess(start);
        try { _process.Start(); }
        catch { _process.Dispose(); throw; }
        _reader = Task.Run(ReadAsync); _errorDrain = Task.Run(DrainErrorAsync);
    }

    /// <summary>Correlates one request, with no retry of an effectful or ambiguously delivered message.</summary>
    public async Task<JsonElement> RequestAsync(string method, object? parameters, CancellationToken cancellationToken = default, int timeoutSeconds = 20)
    {
        if (_closing) throw new AppServerException("App Server connection is closing; request refused.");
        var identifier = Interlocked.Increment(ref _nextIdentifier);
        if (_requests.Count >= 64) throw new AppServerException("RPC request capacity exceeded.");
        var completion = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        var key = identifier.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (!_requests.TryAdd(key, completion)) throw new AppServerException("Duplicate RPC correlation identity.");
        try
        {
            await WriteAsync(new { id = identifier, method, @params = parameters }, cancellationToken);
            return await completion.Task.WaitAsync(TimeSpan.FromSeconds(timeoutSeconds), cancellationToken);
        }
        finally { _requests.TryRemove(key, out _); }
    }

    /// <summary>Sends a supported client notification without manufacturing a response acknowledgement.</summary>
    public Task NotifyAsync(string method, object? parameters = null, CancellationToken cancellationToken = default) => WriteAsync(new { method, @params = parameters }, cancellationToken);

    /// <summary>Replies once using the exact server-supplied identifier; durable decision ownership belongs to the caller.</summary>
    public Task ReplyAsync(JsonElement identifier, object response, CancellationToken cancellationToken = default) => WriteAsync(new { id = identifier, result = response }, cancellationToken);

    /// <summary>Rejects an unsupported server request instead of guessing an approval grant.</summary>
    public Task RejectAsync(JsonElement identifier, CancellationToken cancellationToken = default) => WriteAsync(new { id = identifier, error = new { code = -32601, message = "Unsupported request under the GitFlow execution policy" } }, cancellationToken);

    /// <summary>Serialises frames through one writer without blocking the independent protocol reader during human waits.</summary>
    private async Task WriteAsync(object message, CancellationToken cancellationToken)
    {
        if (_stopped || _lifetime.IsCancellationRequested) throw new AppServerException("App Server connection is closed; delivery outcome may be unknown.");
        var encoded = JsonSerializer.Serialize(message);
        if (encoded.Length > 1024 * 1024) throw new AppServerException("Outbound protocol message exceeds its bounded limit.");
        await _writer.WaitAsync(cancellationToken);
        try { await _process.StandardInput.WriteLineAsync(encoded.AsMemory(), cancellationToken); await _process.StandardInput.FlushAsync(cancellationToken); }
        finally { _writer.Release(); }
    }

    /// <summary>Decodes fragmented UTF-8 through StreamReader and bounds each complete JSON-line message before parsing.</summary>
    private async Task ReadAsync()
    {
        var pending = new StringBuilder(); var characters = new char[4096];
        try
        {
            while (!_lifetime.IsCancellationRequested)
            {
                var count = await _process.StandardOutput.ReadAsync(characters.AsMemory(), _lifetime.Token);
                if (count == 0) throw new AppServerException(pending.Length == 0 ? "App Server stream closed; reconcile outstanding requests." : "Truncated protocol frame; outcome unknown.");
                for (var index = 0; index < count; index++)
                {
                    if (characters[index] != '\n')
                    { pending.Append(characters[index]); if (pending.Length > 256 * 1024) throw new AppServerException("Oversized App Server frame; dispatch blocked."); continue; }
                    var line = pending.ToString().TrimEnd('\r'); pending.Clear(); if (line.Length == 0) continue;
                    using var document = JsonDocument.Parse(line); var message = document.RootElement.Clone();
                    if (message.ValueKind != JsonValueKind.Object) throw new AppServerException("Malformed RPC envelope.");
                    if (message.TryGetProperty("method", out var method))
                    {
                        var name = method.GetString() ?? throw new AppServerException("Missing notification method.");
                        // Private reasoning is never retained, displayed or exported by this client.
                        if (!message.TryGetProperty("id", out _) && (name.Contains("reasoning", StringComparison.OrdinalIgnoreCase) || name.StartsWith("codex/event/", StringComparison.Ordinal))) continue;
                        if (!_events.Writer.TryWrite(message)) throw new AppServerException("Critical protocol event capacity exceeded; recovery required.");
                    }
                    else if (message.TryGetProperty("id", out var identifier))
                    {
                        if (!_requests.TryRemove(identifier.GetRawText(), out var completion)) continue; // A late response cannot resolve a new request.
                        if (message.TryGetProperty("error", out var error)) { TestPublicFailure?.Invoke(DiagnosticLog.Redact(error.TryGetProperty("message", out var publicError) && publicError.ValueKind == JsonValueKind.String ? publicError.GetString()! : "No public error message")); completion.TrySetException(new AppServerException("App Server rejected request (code " + (error.TryGetProperty("code", out var code) && code.TryGetInt32(out var errorCode) ? errorCode.ToString(System.Globalization.CultureInfo.InvariantCulture) : "unknown") + "); raw payload withheld.")); }
                        else if (message.TryGetProperty("result", out var result)) completion.TrySetResult(result.Clone());
                        else completion.TrySetException(new AppServerException("RPC response lacks result/error."));
                    }
                    else throw new AppServerException("Unrecognised RPC envelope.");
                }
            }
        }
        catch (Exception exception)
        {
            Failure = exception is JsonException ? "Malformed App Server JSON; raw message withheld." : DiagnosticLog.Redact(exception.Message);
            foreach (var completion in _requests.Values) completion.TrySetException(new AppServerException(Failure));
            _events.Writer.TryComplete(new AppServerException(Failure));
        }
        finally { _events.Writer.TryComplete(); }
    }

    /// <summary>Drains stderr without preserving potentially secret-bearing fragmented diagnostic bytes.</summary>
    private async Task DrainErrorAsync()
    {
        var buffer = new char[4096];
        try { while (await _process.StandardError.ReadAsync(buffer.AsMemory(), _lifetime.Token) != 0) { } }
        catch (Exception exception) when (exception is OperationCanceledException or IOException or ObjectDisposedException) { }
    }

    /// <summary>Closes the server and proves the complete owned job stopped, escalating only within its own job.</summary>
    public async Task StopAsync()
    {
        await _stopGate.WaitAsync();
        try
        {
            if (_stopped) return;
            _closing = true;
            try { _process.StandardInput.Close(); } catch (IOException) { }
            using var grace = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            try { await _process.WaitForExitAsync(grace.Token); await _process.ConfirmStoppedAsync(); }
            catch (Exception exception) when (exception is OperationCanceledException or IOException)
            { await _process.ConfirmStoppedAsync(terminate: true); }
            // Mark stopped only after kernel proof; a failed stop must never turn the next call into a nominal success.
            _stopped = true;
            _lifetime.Cancel(); await Task.WhenAll(_reader, _errorDrain);
        }
        finally { _stopGate.Release(); }
    }

    /// <summary>Retains unresolved failures while terminating only this client's owned process tree.</summary>
    public async ValueTask DisposeAsync() { try { await StopAsync(); } finally { _process.Dispose(); } }
}
