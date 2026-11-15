// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GeurtsGameForge.GitFlow;

/// <summary>Reports a local process lifetime without acquiring its service lock or treating a PID as publication authority.</summary>
public sealed record QueueProcessStatus(string State, int? Identifier, string Executable, DateTimeOffset? StartedAt, string Detail)
{
    public string Display => $"{State} · PID {Identifier?.ToString() ?? "unknown"} · {Executable}\n{Detail}";
}

/// <summary>Identifies a validation invocation and its terminal evidence separately from the processor's current phase.</summary>
public sealed record QueueValidationStatus(string Name, string Kind, string Run, string Candidate, DateTimeOffset? StartedAt,
    string State, bool Current, string EvidenceDirectory, string Detail)
{
    /// <summary>Keeps uncertain or old checks distinct from current activity in everyday language.</summary>
    public string FriendlyDisplay => $"{Name.Replace('_', ' ')} · {State switch { "Passed (reported)" => "Passed (reported)", "Failed (owner reported)" => "Failed (reported)", "Failed or incomplete (reported)" => "Failed or incomplete", "Validating (owner/invocation matched)" => "Appears to be checking now", _ => "Result or activity could not be confirmed" }}\n{(Current ? "Current check, based on available status" : "Latest saved result; not confirmed running")}";
    public string Display => $"{(Current ? "Current reported check" : "Latest recorded check")}: {Name} · {Kind} · {State}\nRun {Run} · candidate {Candidate}\nStarted {StartedAt?.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss zzz") ?? "unknown"}\n{Detail}\nEvidence: {EvidenceDirectory}";
}

/// <summary>Preserves owner-reported work and process evidence without overwriting cached request outcomes.</summary>
public sealed record QueueRuntimeStatus(string Publisher, string ReportedState, string Request, string Phase, string Candidate,
    DateTimeOffset? UpdatedAt, DateTimeOffset? PhaseStartedAt, string Detail, QueueProcessStatus Process,
    QueueProcessStatus[] Children, QueueValidationStatus[] Checks, string[] Findings, string Remote)
{
    public bool Running => Process.State == "Running (lifetime checked)";
    public bool Working => Running && ReportedState is "preparing" or "validating" or "repairing" or "publishing";

    /// <summary>Formats the current processor separately from cached task state and remote lease observations.</summary>
    public string Display(ExistingQueueRequest[] requests)
    {
        var title = requests.FirstOrDefault(value => value.Identifier == Request)?.Title ?? "Title unavailable in this queue observation";
        var active = Request.Length > 0 ? $"\nRequest: {title}\n{Request}" : "\nNo request reported.";
        return $"Processor reported state: {ReportedState} · phase: {(Phase.Length == 0 ? "not reported" : Phase)}{active}\nCandidate: {(Candidate.Length == 0 ? "not reported by processor" : Candidate)}\nStatus updated: {UpdatedAt?.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss zzz") ?? "unknown"} · phase started: {PhaseStartedAt?.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss zzz") ?? "not reported"}\n{Process.Display}\n{Detail}\n" +
            (Checks.Any(value => value.Current) ? "Current check inferred from matching owner state/candidate/time and unfinished invocation; not a process-command or successful-validation proof." : ReportedState == "validating" ? "Exact active check is not proven by available evidence. Unfinished/stale files are not assumed running." : "Processor is not reporting validation now. Check results below are recorded evidence.") + "\n" + string.Join('\n', Findings);
    }
}

/// <summary>Reads publisher configuration, processor phase/lifetime and bounded validation metadata without executing any owner code.</summary>
public static class QueueRuntimeReader
{
    /// <summary>Reads only configured status/evidence paths; errors remain visible and do not suppress the queue inventory.</summary>
    public static QueueRuntimeStatus Read(string common)
    {
        var findings = new List<string>(); var publisher = "Publisher configuration not found locally."; var workspace = ""; var remote = "";
        var definitions = new Dictionary<string, string>(StringComparer.Ordinal);
        try
        {
            using var config = Document(Path.Combine(common, "gameforge_queue", "configuration.json"));
            if (config is not null)
            {
                var value = config.RootElement;
                if (Number(value, "schema") != 1) throw new IOException("Unsupported publisher configuration schema.");
                workspace = Text(value, "workspace_root"); remote = Text(value, "remote");
                publisher = $"Publisher configured (recorded)\nWorkspace: {Safe(workspace)}\nRunner: {Safe(Text(value, "runner"))}\nRemote: {Safe(remote)}\nConfiguration is readable; tools, current ownership and runner eligibility are not certified by this observation.";
                if (value.TryGetProperty("policy", out var policy) && policy.ValueKind == JsonValueKind.Object && policy.TryGetProperty("checks", out var checks) && checks.ValueKind == JsonValueKind.Array)
                    foreach (var check in checks.EnumerateArray().Take(100))
                    {
                        var name = Text(check, "name");
                        if (Regex.IsMatch(name, "^[a-z]+(?:_[a-z]+)*$")) definitions.TryAdd(name, Safe(Text(check, "kind")));
                    }
            }
        }
        catch (Exception exception) when (ReadableFailure(exception)) { publisher = "Publisher configuration unavailable: " + Safe(exception.Message); findings.Add("Publisher configuration could not be read; no setup or replacement was attempted."); }
        var state = "Not observed"; var request = ""; var phase = ""; var candidate = ""; var detail = ""; int? pid = null; DateTimeOffset? updated = null, phaseStarted = null;
        try
        {
            using var processor = Document(Path.Combine(common, "gameforge_queue", "state.json"));
            if (processor is null) { state = "No local status record"; detail = "No publisher/processor start record exists locally. This does not prove the remote queue empty or authorize a start."; }
            else
            {
                var value = processor.RootElement;
                state = Safe(Text(value, "state")); if (state.Length == 0) state = "Unknown";
                request = Text(value, "request"); phase = Safe(Text(value, "phase")); candidate = Text(value, "candidate");
                updated = Date(value, "updated_utc"); phaseStarted = Date(value, "phase_started_utc"); pid = Number(value, "pid") ?? Number(value, "process_id"); detail = Safe(Text(value, "detail"));
                if (value.TryGetProperty("diagnostic", out var diagnostic) && diagnostic.ValueKind == JsonValueKind.Object)
                    detail += "\n" + Safe(Text(diagnostic, "cause")) + " · " + Safe(Text(diagnostic, "check_name"));
            }
        }
        catch (Exception exception) when (ReadableFailure(exception)) { state = "Unavailable"; detail = Safe(exception.Message); findings.Add("Processor metadata unreadable; prior/cached task state is not live process state."); }
        var process = InspectProcess(pid, updated);
        var children = process.State == "Running (lifetime checked)" && pid is int identifier ? Descendants(identifier, findings) : [];
        var validation = new List<QueueValidationStatus>();
        try
        {
            if (Path.IsPathFullyQualified(workspace) && Regex.IsMatch(request, "^request_[0-9a-f]{40}$"))
            {
                var root = Path.Combine(workspace, "Evidence", request); RepositoryOperations.RejectLinks(root);
                if (Directory.Exists(root))
                {
                    var directories = Directory.EnumerateDirectories(root).Take(513).ToArray();
                    if (directories.Length > 512) findings.Add("Validation evidence inventory exceeds 512 directories; inspect owner evidence for full history.");
                    foreach (var directory in directories.Take(512))
                    {
                        var name = Path.GetFileName(directory);
                        var definition = definitions.FirstOrDefault(pair => name.StartsWith(pair.Key + "_", StringComparison.Ordinal) && Regex.IsMatch(name[(pair.Key.Length + 1)..], "^[a-f0-9]{32}$"));
                        if (definition.Key is null) continue;
                        try
                        {
                            using var invocation = Document(Path.Combine(directory, "invocation.json")); if (invocation is null) continue;
                            var value = invocation.RootElement; var run = Text(value, "run"); var tested = Text(value, "candidate"); var started = Date(value, "started_utc");
                            if (name != definition.Key + "_" + run || !Regex.IsMatch(tested, "^[0-9a-f]{40}(?:[0-9a-f]{24})?$")) { findings.Add("Validation invocation identity mismatch: " + Safe(name)); continue; }
                            using var failed = Document(Path.Combine(directory, "failure.json")); using var result = Document(Path.Combine(directory, "result.json"));
                            var status = "Unfinished evidence; activity unverified"; var explanation = "No matching terminal report. A missing result alone is not evidence of a running process.";
                            if (failed is not null)
                            {
                                var failure = failed.RootElement;
                                if (Text(failure, "run") == run && Text(failure, "candidate") == tested)
                                {
                                    status = "Failed (owner reported)";
                                    if (failure.TryGetProperty("diagnostic", out var diagnostic) && diagnostic.ValueKind == JsonValueKind.Object)
                                        explanation = Safe(Text(diagnostic, "cause")) + " · " + Safe(Text(diagnostic, "cause_code")) + " · exit " + (Number(diagnostic, "exit_code")?.ToString() ?? "unknown");
                                }
                                else { status = "Mismatched failure evidence"; explanation = "Failure belongs to another invocation/candidate; not accepted as this run's result."; }
                            }
                            else if (result is not null)
                            {
                                var report = result.RootElement;
                                if (Text(report, "run") != run || Text(report, "candidate") != tested) status = "Mismatched result evidence";
                                else status = Text(report, "status") == "passed" && Number(report, "warnings") == 0 && Number(report, "errors") == 0 && Number(report, "skipped") == 0 ? "Passed (reported)" : "Failed or incomplete (reported)";
                                explanation = $"Report: {Safe(Text(report, "status"))} · warnings {Number(report, "warnings")?.ToString() ?? "unknown"} · errors {Number(report, "errors")?.ToString() ?? "unknown"} · skipped {Number(report, "skipped")?.ToString() ?? "unknown"}; input coverage and artifact integrity not independently certified.";
                            }
                            var current = state == "validating" && process.State == "Running (lifetime checked)" && candidate == tested && updated is not null && started >= updated && failed is null && result is null;
                            if (current) status = "Validating (owner/invocation matched)";
                            validation.Add(new(definition.Key, definition.Value, run, tested, started, status, current, directory, explanation));
                        }
                        catch (Exception exception) when (ReadableFailure(exception)) { findings.Add("Validation metadata unavailable at " + Safe(name) + ": " + Safe(exception.Message)); }
                    }
                }
            }
        }
        catch (Exception exception) when (ReadableFailure(exception)) { findings.Add("Validation evidence unavailable: " + Safe(exception.Message)); }
        if (validation.Count(value => value.Current) > 1)
        {
            findings.Add("Multiple unfinished invocations match current status; exact active check is ambiguous.");
            validation = validation.Select(value => value.Current ? value with { Current = false, State = "Ambiguous unfinished invocation" } : value).ToList();
        }
        if (findings.Any(value => value.Contains("exceeds 512 directories", StringComparison.Ordinal)))
            validation = validation.Select(value => value.Current ? value with { Current = false, State = "Unfinished invocation; evidence inventory incomplete" } : value).ToList();
        var latest = validation.GroupBy(value => value.Name).Select(group => group.OrderByDescending(value => value.StartedAt).First()).OrderBy(value => value.StartedAt).ToArray();
        return new(publisher, state, Regex.IsMatch(request, "^request_[0-9a-f]{40}$") ? request : "", phase, Safe(candidate), updated, phaseStarted, detail, process, children, latest, findings.ToArray(), remote);
    }

    /// <summary>Checks recorded PID lifetime without taking a lock, changing process state or using clock age as lease expiry.</summary>
    private static QueueProcessStatus InspectProcess(int? identifier, DateTimeOffset? recorded)
    {
        if (identifier is not > 0) return new("Unknown", identifier, "not reported", null, "No valid local process identifier.");
        try
        {
            using var process = Process.GetProcessById(identifier.Value);
            if (process.HasExited) return new("Not running", identifier, "exited", null, "Recorded process has exited. No restart or takeover was attempted.");
            var started = new DateTimeOffset(process.StartTime.ToUniversalTime());
            if (recorded is null) return new("Running; identity unverified", identifier, process.ProcessName, started, "Metadata has no timestamp to check PID reuse.");
            if (started > recorded) return new("PID reused / stale record", identifier, process.ProcessName, started, "This process started after the status record; it cannot stand in for the recorded owner.");
            return new("Running (lifetime checked)", identifier, process.ProcessName, started, "Observed local OS process lifetime matches status timestamp. This does not prove service/lease ownership or validation progress.");
        }
        catch (ArgumentException) { return new("Not running", identifier, "unavailable", null, "Recorded PID is absent. Original status/history remains intact."); }
        catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or NotSupportedException) { return new("Unknown", identifier, "unavailable", null, "Process inspection unavailable: " + Safe(exception.Message)); }
    }

    /// <summary>Reads a bounded local process tree using Windows metadata only; command lines and provider input are never collected.</summary>
    private static QueueProcessStatus[] Descendants(int parent, List<string> findings)
    {
        if (!OperatingSystem.IsWindows()) return [];
        var snapshot = CreateToolhelp32Snapshot(2, 0); if (snapshot == new IntPtr(-1)) { findings.Add("Child process inspection unavailable."); return []; }
        try
        {
            var entry = new ProcessEntry { Size = (uint)Marshal.SizeOf<ProcessEntry>(), Executable = "" }; var processes = new List<(uint Identifier, uint Parent)>();
            if (Process32First(snapshot, ref entry)) do { processes.Add((entry.Identifier, entry.Parent)); } while (processes.Count < 16384 && Process32Next(snapshot, ref entry));
            var seen = new HashSet<uint> { (uint)parent }; var result = new List<QueueProcessStatus>();
            for (var depth = 0; depth < 8; depth++)
            {
                var children = processes.Where(value => seen.Contains(value.Parent) && !seen.Contains(value.Identifier)).Take(64 - result.Count).ToArray(); if (children.Length == 0) break;
                foreach (var child in children) { seen.Add(child.Identifier); result.Add(InspectProcess((int)child.Identifier, null)); }
                if (result.Count == 64) break;
            }
            return result.ToArray();
        }
        finally { CloseHandle(snapshot); }
    }

    /// <summary>Reads a bounded ordinary object file; no backend code, report command or credential field is executed.</summary>
    private static JsonDocument? Document(string path)
    {
        RepositoryOperations.RejectLinks(path); if (!File.Exists(path)) return null;
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var memory = new MemoryStream(); var buffer = new byte[8192]; int read;
        while ((read = stream.Read(buffer)) > 0) { if (memory.Length + read > 1024 * 1024) throw new IOException("Status metadata exceeds one MiB."); memory.Write(buffer, 0, read); }
        var bytes = memory.ToArray(); var offset = bytes.AsSpan().StartsWith(new byte[] { 239, 187, 191 }) ? 3 : 0;
        var document = JsonDocument.Parse(bytes.AsMemory(offset), new JsonDocumentOptions { MaxDepth = 32 });
        if (document.RootElement.ValueKind != JsonValueKind.Object || document.RootElement.EnumerateObject().GroupBy(value => value.Name).Any(group => group.Count() > 1)) { document.Dispose(); throw new IOException("Malformed or duplicate status fields."); }
        return document;
    }

    /// <summary>Recognizes expected read failures without converting missing metadata into a successful empty queue.</summary>
    private static bool ReadableFailure(Exception exception) => exception is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException or ArgumentException;
    /// <summary>Reads text only from an explicitly named metadata field.</summary>
    private static string Text(JsonElement value, string name) => value.ValueKind == JsonValueKind.Object && value.TryGetProperty(name, out var property) && property.ValueKind == JsonValueKind.String ? property.GetString() ?? "" : "";
    /// <summary>Reads an integer without coercing malformed numeric strings.</summary>
    private static int? Number(JsonElement value, string name) => value.ValueKind == JsonValueKind.Object && value.TryGetProperty(name, out var property) && property.ValueKind == JsonValueKind.Number && property.TryGetInt32(out var number) ? number : null;
    /// <summary>Reads explicit timezone-bearing metadata as a dated observation.</summary>
    private static DateTimeOffset? Date(JsonElement value, string name) => DateTimeOffset.TryParse(Text(value, name), out var date) ? date : null;
    /// <summary>Bounds and redacts decoded display strings without returning raw commands or diagnostics.</summary>
    private static string Safe(string text) => DiagnosticLog.Redact(Regex.Replace(new string(text.Take(4000).Where(value => value is '\n' or '\t' || !char.IsControl(value)).ToArray()), @"(?i)(?:https?|ssh)://\S+", "[remote URL omitted]"));

    /// <summary>Matches the native Toolhelp process record; parent links contain no task/provider command text.</summary>
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ProcessEntry
    {
        public uint Size, Usage, Identifier;
        public UIntPtr Heap;
        public uint Module, Threads, Parent;
        public int Priority;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Executable;
    }
    /// <summary>Acquires a read-only Windows process metadata snapshot.</summary>
    [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint identifier);
    /// <summary>Reads the first process entry without opening its command line or token.</summary>
    [DllImport("kernel32.dll", EntryPoint = "Process32FirstW", CharSet = CharSet.Unicode, SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool Process32First(IntPtr snapshot, ref ProcessEntry entry);
    /// <summary>Reads the next bounded process metadata entry.</summary>
    [DllImport("kernel32.dll", EntryPoint = "Process32NextW", CharSet = CharSet.Unicode, SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool Process32Next(IntPtr snapshot, ref ProcessEntry entry);
    /// <summary>Releases this reader's native snapshot handle only.</summary>
    [DllImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool CloseHandle(IntPtr handle);
}
