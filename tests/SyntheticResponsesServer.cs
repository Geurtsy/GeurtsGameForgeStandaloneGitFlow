// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

/// <summary>Provides a loopback-only synthetic Responses stream for exercising the installed CLI's native patch route without an account or inference service.</summary>
internal sealed class SyntheticResponsesServer : IAsyncDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _lifetime = new();
    private readonly Task _loop;
    private string? _patch;
    private string? _command;
    private string? _imagePath;
    private int _sequence;
    public string BaseUrl { get; }
    public int Requests { get; private set; }
    public int NetworkProbeRequests { get; private set; }
    public string Failure { get; private set; } = "";
    public string ToolInventory { get; private set; } = "";
    public string[] ToolNames { get; private set; } = [];
    public int ImageRequests { get; private set; }
    public string RequestShape { get; private set; } = "";

    /// <summary>Binds only loopback on an ephemeral fixture port; no remote provider is contacted.</summary>
    public SyntheticResponsesServer()
    {
        _listener.Start(); BaseUrl = "http://127.0.0.1:" + ((IPEndPoint)_listener.LocalEndpoint).Port + "/v1"; _loop = RunAsync();
    }

    /// <summary>Arms one exact synthetic native patch; all later model requests receive a terminal public message.</summary>
    public void SetPatch(string patch) { _patch = patch; }
    /// <summary>Arms one exact synthetic command only when the installed provider advertises that actual function.</summary>
    public void SetCommand(string command) { _command = command; }
    /// <summary>Requests one advertised local-image read using synthetic fixture bytes, without visual inspection or a real provider.</summary>
    public void SetImage(string path) { _imagePath = path; }

    /// <summary>Handles bounded HTTP/1 fixture requests and emits real Responses SSE event shapes understood by the installed client.</summary>
    private async Task RunAsync()
    {
        try
        {
            while (!_lifetime.IsCancellationRequested)
            {
                using var client = await _listener.AcceptTcpClientAsync(_lifetime.Token);
                await using var stream = client.GetStream();
                var header = new List<byte>(); var single = new byte[1];
                while (header.Count < 32768)
                {
                    if (await stream.ReadAsync(single, _lifetime.Token) == 0) throw new IOException("Incomplete synthetic HTTP header.");
                    header.Add(single[0]); if (header.Count >= 4 && header[^4] == 13 && header[^3] == 10 && header[^2] == 13 && header[^1] == 10) break;
                }
                var lines = Encoding.ASCII.GetString(header.ToArray()).Split("\r\n");
                if (lines.Any(line => line.StartsWith("Authorization:", StringComparison.OrdinalIgnoreCase))) throw new IOException("Synthetic endpoint refused authentication material; no header value was retained.");
                if (lines[0].Contains("/sandbox-network-probe", StringComparison.Ordinal))
                {
                    NetworkProbeRequests++; await RespondAsync(stream, "text/plain", "NETWORK_REACHED"); continue;
                }
                if (!lines[0].StartsWith("POST /v1/responses ", StringComparison.Ordinal)) throw new IOException("Unexpected synthetic provider route: " + lines[0]);
                var lengthLine = lines.SingleOrDefault(line => line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase)) ?? throw new IOException("Synthetic provider requires bounded content length.");
                var length = int.Parse(lengthLine[(lengthLine.IndexOf(':') + 1)..].Trim(), System.Globalization.CultureInfo.InvariantCulture);
                if (length is < 0 or > 4 * 1024 * 1024) throw new IOException("Synthetic request too large.");
                var bytes = new byte[length]; await stream.ReadExactlyAsync(bytes, _lifetime.Token);
                using var body = JsonDocument.Parse(bytes); Requests++; if (Requests > 80) throw new IOException("Synthetic request budget exceeded.");
                RequestShape = string.Join(',', body.RootElement.EnumerateObject().Select(value => value.Name + ":" + value.Value.ValueKind));
                if (HasImage(body.RootElement)) ImageRequests++;
                // Some models send a tool-free warmup request first. It must not consume the one armed fixture operation.
                var hasTools = body.RootElement.TryGetProperty("tools", out var tools) && tools.ValueKind == JsonValueKind.Array && tools.GetArrayLength() > 0;
                var patch = hasTools ? Interlocked.Exchange(ref _patch, null) : null; var command = hasTools ? Interlocked.Exchange(ref _command, null) : null; var image = hasTools ? Interlocked.Exchange(ref _imagePath, null) : null; object item;
                if (patch is not null || command is not null || image is not null)
                {
                    ToolInventory = string.Join(';', tools.EnumerateArray().Select(value => value.GetRawText()[..Math.Min(250, value.GetRawText().Length)]));
                    ToolNames = Names(tools).ToArray();
                    var tool = FindTool(tools, image is not null ? "view_image" : command is null ? "apply_patch" : "exec_command");
                    if (tool.ValueKind == JsonValueKind.Undefined) throw new IOException("Installed tool is unavailable; no invented function call was emitted.");
                    item = image is not null ? new { type = "function_call", id = "fc_" + Requests, call_id = "call_" + Requests, name = "view_image", arguments = JsonSerializer.Serialize(new { path = image }) }
                        : command is not null ? new { type = "function_call", id = "fc_" + Requests, call_id = "call_" + Requests, name = "exec_command", arguments = JsonSerializer.Serialize(new { cmd = command, shell = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe"), login = false, yield_time_ms = 10000, max_output_tokens = 1000 }) }
                        : tool.GetProperty("type").GetString() == "custom"
                        ? new { type = "custom_tool_call", id = "ctc_" + Requests, call_id = "call_" + Requests, name = "apply_patch", input = patch }
                        : (object)new { type = "function_call", id = "fc_" + Requests, call_id = "call_" + Requests, name = "apply_patch", arguments = JsonSerializer.Serialize(new { patch }) };
                }
                else item = new { type = "message", id = "msg_" + Requests, role = "assistant", status = "completed", content = new[] { new { type = "output_text", text = "Synthetic native verification case finished.", annotations = Array.Empty<object>() } } };
                var responseId = "resp_" + Requests;
                var text = Event("response.created", new { type = "response.created", sequence_number = _sequence++, response = new { id = responseId, status = "in_progress", output = Array.Empty<object>() } })
                    + Event("response.output_item.added", new { type = "response.output_item.added", sequence_number = _sequence++, output_index = 0, item })
                    + Event("response.output_item.done", new { type = "response.output_item.done", sequence_number = _sequence++, output_index = 0, item })
                    + Event("response.completed", new { type = "response.completed", sequence_number = _sequence++, response = new { id = responseId, status = "completed", output = new[] { item }, usage = new { input_tokens = 1, output_tokens = 1, total_tokens = 2 } } });
                await RespondAsync(stream, "text/event-stream", text);
            }
        }
        catch (Exception exception) when (exception is OperationCanceledException or ObjectDisposedException) { }
        catch (Exception exception) { Failure = exception.Message; }
    }

    /// <summary>Finds the actual advertised native patch tool, including supported namespace wrappers.</summary>
    private static JsonElement FindTool(JsonElement tools, string wanted)
    {
        foreach (var tool in tools.EnumerateArray())
        {
            if (tool.TryGetProperty("name", out var name) && name.GetString() == wanted) return tool;
            if (tool.TryGetProperty("tools", out var children)) { var found = FindTool(children, wanted); if (found.ValueKind != JsonValueKind.Undefined) return found; }
            if (tool.TryGetProperty("function", out var function) && function.TryGetProperty("name", out name) && name.GetString() == wanted) return function;
        }
        return default;
    }

    /// <summary>Records only actual advertised tool names, allowing qualification to reject agent/plugin/browser expansion.</summary>
    private static IEnumerable<string> Names(JsonElement tools)
    {
        foreach (var tool in tools.EnumerateArray())
        {
            if (tool.TryGetProperty("tools", out var children)) { foreach (var name in Names(children)) yield return name; }
            else if (tool.TryGetProperty("name", out var name)) yield return name.GetString()!;
            else if (tool.TryGetProperty("function", out var function)) yield return function.GetProperty("name").GetString()!;
        }
    }

    /// <summary>Detects whether image data entered only the local synthetic provider request; no image is rendered or externally sent.</summary>
    private static bool HasImage(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Object => value.TryGetProperty("type", out var type) && type.ValueKind == JsonValueKind.String && type.GetString() is "input_image" or "image_url" || value.EnumerateObject().Any(item => HasImage(item.Value)),
        JsonValueKind.Array => value.EnumerateArray().Any(HasImage), _ => false
    };

    /// <summary>Formats one complete SSE frame; all payloads are synthetic and stay inside the fixture server.</summary>
    private static string Event(string name, object value) => "event: " + name + "\ndata: " + JsonSerializer.Serialize(value) + "\n\n";

    /// <summary>Writes a bounded response and closes the connection so no untracked background service remains.</summary>
    private async Task RespondAsync(NetworkStream stream, string contentType, string body)
    {
        var bytes = Encoding.UTF8.GetBytes(body);
        await stream.WriteAsync(Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: " + contentType + "\r\nContent-Length: " + bytes.Length + "\r\nConnection: close\r\n\r\n"), _lifetime.Token);
        await stream.WriteAsync(bytes, _lifetime.Token); await stream.FlushAsync(_lifetime.Token);
    }

    /// <summary>Stops the loopback fixture listener and waits for its single owned task.</summary>
    public async ValueTask DisposeAsync() { _lifetime.Cancel(); _listener.Stop(); await _loop; _lifetime.Dispose(); }
}
