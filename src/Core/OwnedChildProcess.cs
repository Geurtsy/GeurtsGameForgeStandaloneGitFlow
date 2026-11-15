// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace GeurtsGameForge.GitFlow;

/// <summary>Launches hidden suspended Windows processes into kill-on-close jobs before any child code can execute.</summary>
public sealed class OwnedChildProcess : IDisposable
{
    private IntPtr _job;
    private Process? _process;
    private readonly ProcessStartInfo _start;
    public StreamWriter StandardInput { get; private set; } = null!;
    public StreamReader StandardOutput { get; private set; } = null!;
    public StreamReader StandardError { get; private set; } = null!;
    public int ExitCode => _process!.ExitCode;
    public bool HasExited => _process!.HasExited;
    public OwnedProcessEvidence Evidence { get; private set; } = null!;
    public static readonly AsyncLocal<Action<OwnedProcessEvidence>?> BeforeResume = new();

    /// <summary>Captures the established argument-array and process-scoped environment contract.</summary>
    public OwnedChildProcess(ProcessStartInfo start) => _start = start;

    /// <summary>Creates pipes and a suspended child, contains it, persists launch evidence, then resumes it.</summary>
    public void Start()
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("Owned process containment is qualified only on Windows.");
        var jobName = "Local\\GeurtsGitFlow_" + Guid.NewGuid().ToString("N");
        _job = CreateJobObject(IntPtr.Zero, jobName); Check(_job != IntPtr.Zero);
        var limits = new ExtendedLimits { Basic = new BasicLimits { Flags = 0x2000 } }; // KILL_ON_JOB_CLOSE, no breakaway.
        var size = Marshal.SizeOf<ExtendedLimits>(); var buffer = Marshal.AllocHGlobal(size);
        try { Marshal.StructureToPtr(limits, buffer, false); Check(SetInformationJobObject(_job, 9, buffer, (uint)size)); }
        finally { Marshal.FreeHGlobal(buffer); }
        var security = new SecurityAttributes { Length = Marshal.SizeOf<SecurityAttributes>(), Inherit = true };
        IntPtr inputRead = IntPtr.Zero, inputWrite = IntPtr.Zero, outputRead = IntPtr.Zero, outputWrite = IntPtr.Zero, errorRead = IntPtr.Zero, errorWrite = IntPtr.Zero;
        IntPtr attributes = IntPtr.Zero, inheritedHandles = IntPtr.Zero; var attributesInitialized = false;
        ProcessInformation information = default;
        try
        {
            Check(CreatePipe(out inputRead, out inputWrite, ref security, 0)); Check(SetHandleInformation(inputWrite, 1, 0));
            Check(CreatePipe(out outputRead, out outputWrite, ref security, 0)); Check(SetHandleInformation(outputRead, 1, 0));
            Check(CreatePipe(out errorRead, out errorWrite, ref security, 0)); Check(SetHandleInformation(errorRead, 1, 0));
            var attributesSize = IntPtr.Zero;
            InitializeProcThreadAttributeList(IntPtr.Zero, 1, 0, ref attributesSize);
            Check(attributesSize != IntPtr.Zero);
            attributes = Marshal.AllocHGlobal(attributesSize);
            Check(InitializeProcThreadAttributeList(attributes, 1, 0, ref attributesSize)); attributesInitialized = true;
            inheritedHandles = Marshal.AllocHGlobal(IntPtr.Size * 3);
            Marshal.WriteIntPtr(inheritedHandles, 0, inputRead); Marshal.WriteIntPtr(inheritedHandles, IntPtr.Size, outputWrite); Marshal.WriteIntPtr(inheritedHandles, IntPtr.Size * 2, errorWrite);
            // Concurrent readers must not inherit another command's pipes and keep its EOF or input alive.
            Check(UpdateProcThreadAttribute(attributes, 0, (IntPtr)0x20002, inheritedHandles, (IntPtr)(IntPtr.Size * 3), IntPtr.Zero, IntPtr.Zero));
            var startup = new StartupInformationExtended { Startup = new StartupInformation { Size = Marshal.SizeOf<StartupInformationExtended>(), Flags = 0x100, Input = inputRead, Output = outputWrite, Error = errorWrite }, Attributes = attributes };
            var executable = ResolveExecutable(_start.FileName);
            var arguments = new StringBuilder(Quote(executable));
            foreach (var argument in _start.ArgumentList) arguments.Append(' ').Append(Quote(argument));
            var environment = string.Join('\0', _start.Environment.OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase).Where(pair => pair.Value is not null).Select(pair => pair.Key + "=" + pair.Value)) + "\0\0";
            Check(CreateProcess(executable, arguments, IntPtr.Zero, IntPtr.Zero, true, 0x08080404, environment, _start.WorkingDirectory, ref startup, out information)); // NO_WINDOW | UNICODE_ENVIRONMENT | SUSPENDED | EXTENDED_STARTUPINFO
            Check(AssignProcessToJobObject(_job, information.Process));
            _process = Process.GetProcessById((int)information.Identifier);
            Evidence = new(jobName, _process.Id, _process.StartTime.ToUniversalTime().Ticks, executable, _process.SessionId);
            StandardInput = new StreamWriter(new FileStream(new SafeFileHandle(inputWrite, true), FileAccess.Write), new UTF8Encoding(false)) { AutoFlush = true }; inputWrite = IntPtr.Zero;
            StandardOutput = new StreamReader(new FileStream(new SafeFileHandle(outputRead, true), FileAccess.Read), Encoding.UTF8); outputRead = IntPtr.Zero;
            StandardError = new StreamReader(new FileStream(new SafeFileHandle(errorRead, true), FileAccess.Read), Encoding.UTF8); errorRead = IntPtr.Zero;
            BeforeResume.Value?.Invoke(Evidence); // A failed durable write leaves the process suspended, then terminates its job.
            Check(ResumeThread(information.Thread) != uint.MaxValue);
        }
        catch { if (_job != IntPtr.Zero) TerminateJobObject(_job, 1); if (information.Process != IntPtr.Zero) TerminateProcess(information.Process, 1); throw; }
        finally
        {
            foreach (var handle in new[] { inputRead, inputWrite, outputRead, outputWrite, errorRead, errorWrite, information.Process, information.Thread }) if (handle != IntPtr.Zero) CloseHandle(handle);
            if (attributesInitialized) DeleteProcThreadAttributeList(attributes);
            if (attributes != IntPtr.Zero) Marshal.FreeHGlobal(attributes);
            if (inheritedHandles != IntPtr.Zero) Marshal.FreeHGlobal(inheritedHandles);
        }
    }

    /// <summary>Resolves only executable PATH lookup; no shell command interpretation is used.</summary>
    private static string ResolveExecutable(string name)
    {
        if (Path.IsPathRooted(name)) return Path.GetFullPath(name);
        foreach (var directory in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
        {
            var path = Path.Combine(directory.Trim('"'), name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name : name + ".exe");
            if (File.Exists(path)) return Path.GetFullPath(path);
        }
        throw new FileNotFoundException("Executable is unavailable on PATH.", name);
    }

    /// <summary>Encodes Windows argv quoting, including trailing backslashes and literal quotes.</summary>
    internal static string Quote(string value)
    {
        var result = new StringBuilder("\""); var backslashes = 0;
        foreach (var character in value)
        {
            if (character == '\\') { backslashes++; continue; }
            result.Append('\\', character == '"' ? backslashes * 2 + 1 : backslashes).Append(character); backslashes = 0;
        }
        return result.Append('\\', backslashes * 2).Append('"').ToString();
    }

    /// <summary>Waits for the direct child's exit; callers must also prove job emptiness.</summary>
    public Task WaitForExitAsync(CancellationToken cancellationToken) => _process!.WaitForExitAsync(cancellationToken);

    /// <summary>Terminates only the owned job, including inherited descendants, never a process-name match.</summary>
    public void Kill(bool entireProcessTree = true) => Check(TerminateJobObject(_job, 1));

    /// <summary>Verifies owned descendants have stopped before releasing application mutation capacity.</summary>
    public async Task ConfirmStoppedAsync(bool terminate = false)
    {
        if (terminate) Check(TerminateJobObject(_job, 1));
        var clock = Stopwatch.StartNew();
        while (ActiveProcesses(_job) != 0)
        {
            if (clock.Elapsed > TimeSpan.FromSeconds(5)) throw new IOException("Owned descendants remain unresolved; retain recovery barrier.");
            await Task.Delay(25);
        }
    }

    /// <summary>Checks a persisted named job without relying on heartbeat age or reused process identifiers.</summary>
    public static bool IsStopped(OwnedProcessEvidence evidence)
    {
        using var current = Process.GetCurrentProcess();
        if (evidence.SessionIdentifier != current.SessionId) throw new IOException("Owned process belongs to an unknown/different Windows session; retain the recovery barrier instead of inferring exit from a missing local job.");
        var job = OpenJobObject(4, false, evidence.JobName);
        if (job == IntPtr.Zero)
        {
            if (Marshal.GetLastWin32Error() == 2) return true;
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Cannot establish owned job status.");
        }
        try { return ActiveProcesses(job) == 0; } finally { CloseHandle(job); }
    }

    /// <summary>Proves a host PID belongs to the exact named owned job before trusting native/virtual process observations.</summary>
    internal static bool ContainsProcess(OwnedProcessEvidence evidence, int identifier)
    {
        var job = OpenJobObject(4, false, evidence.JobName); Check(job != IntPtr.Zero);
        var process = OpenProcess(0x1000, false, identifier);
        try { Check(process != IntPtr.Zero); Check(IsProcessInJob(process, job, out var contained)); return contained; }
        finally { if (process != IntPtr.Zero) CloseHandle(process); CloseHandle(job); }
    }

    /// <summary>Queries the kernel's active job count rather than inferring descendant exit from the parent.</summary>
    private static uint ActiveProcesses(IntPtr job)
    { Check(QueryInformationJobObject(job, 1, out var accounting, (uint)Marshal.SizeOf<Accounting>(), IntPtr.Zero)); return accounting.ActiveProcesses; }

    /// <summary>Turns native failures into explicit operation errors without silently falling back to uncontained launch.</summary>
    private static void Check(bool success) { if (!success) throw new Win32Exception(Marshal.GetLastWin32Error()); }

    /// <summary>Closes pipes and the job; kernel kill-on-close also protects against a crashing owner.</summary>
    public void Dispose()
    { StandardInput?.Dispose(); StandardOutput?.Dispose(); StandardError?.Dispose(); _process?.Dispose(); if (_job != IntPtr.Zero) { CloseHandle(_job); _job = IntPtr.Zero; } }

    [StructLayout(LayoutKind.Sequential)] private struct SecurityAttributes { public int Length; public IntPtr Descriptor; [MarshalAs(UnmanagedType.Bool)] public bool Inherit; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] private struct StartupInformation { public int Size; public string? Reserved, Desktop, Title; public int X, Y, Width, Height, CharactersX, CharactersY, Fill, Flags; public short Show, ReservedSize; public IntPtr ReservedPointer, Input, Output, Error; }
    [StructLayout(LayoutKind.Sequential)] private struct StartupInformationExtended { public StartupInformation Startup; public IntPtr Attributes; }
    [StructLayout(LayoutKind.Sequential)] private struct ProcessInformation { public IntPtr Process, Thread; public uint Identifier, ThreadIdentifier; }
    [StructLayout(LayoutKind.Sequential)] private struct BasicLimits { public long ProcessTime, JobTime; public uint Flags; public UIntPtr Minimum, Maximum; public uint ActiveLimit; public UIntPtr Affinity; public uint Priority, Scheduling; }
    [StructLayout(LayoutKind.Sequential)] private struct InputOutputCounters { public ulong ReadOperations, WriteOperations, OtherOperations, ReadBytes, WriteBytes, OtherBytes; }
    [StructLayout(LayoutKind.Sequential)] private struct ExtendedLimits { public BasicLimits Basic; public InputOutputCounters InputOutput; public UIntPtr ProcessMemory, JobMemory, PeakProcess, PeakJob; }
    [StructLayout(LayoutKind.Sequential)] private struct Accounting { public long User, Kernel, PeriodUser, PeriodKernel; public uint Faults, TotalProcesses, ActiveProcesses, Terminated; }
    /// <summary>Calls Windows CreateProcess for owned process containment and handle management.</summary>
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode, EntryPoint = "CreateProcessW")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool CreateProcess(string application, StringBuilder command, IntPtr processAttributes, IntPtr threadAttributes, bool inherit, uint flags, string environment, string directory, ref StartupInformationExtended startup, out ProcessInformation information);
    /// <summary>Allocates the Windows attribute list used to restrict inherited handles.</summary>
    [DllImport("kernel32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool InitializeProcThreadAttributeList(IntPtr list, int count, int flags, ref IntPtr size);
    /// <summary>Specifies the exact three standard-stream handles the owned process may inherit.</summary>
    [DllImport("kernel32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool UpdateProcThreadAttribute(IntPtr list, uint flags, IntPtr attribute, IntPtr value, IntPtr size, IntPtr previous, IntPtr returned);
    /// <summary>Releases native attribute-list resources after process creation.</summary>
    [DllImport("kernel32.dll")] private static extern void DeleteProcThreadAttributeList(IntPtr list);
    /// <summary>Calls Windows CreatePipe for owned process containment and handle management.</summary>
    [DllImport("kernel32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool CreatePipe(out IntPtr read, out IntPtr write, ref SecurityAttributes attributes, int size);
    /// <summary>Calls Windows SetHandleInformation for owned process containment and handle management.</summary>
    [DllImport("kernel32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool SetHandleInformation(IntPtr handle, uint mask, uint flags);
    /// <summary>Calls Windows CreateJobObject for owned process containment and handle management.</summary>
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] private static extern IntPtr CreateJobObject(IntPtr attributes, string name);
    /// <summary>Calls Windows OpenJobObject for owned process containment and handle management.</summary>
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] private static extern IntPtr OpenJobObject(uint access, bool inherit, string name);
    /// <summary>Calls Windows SetInformationJobObject for owned process containment and handle management.</summary>
    [DllImport("kernel32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool SetInformationJobObject(IntPtr job, int informationClass, IntPtr information, uint length);
    /// <summary>Calls Windows AssignProcessToJobObject for owned process containment and handle management.</summary>
    [DllImport("kernel32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
    /// <summary>Calls Windows QueryInformationJobObject for owned process containment and handle management.</summary>
    [DllImport("kernel32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool QueryInformationJobObject(IntPtr job, int informationClass, out Accounting information, uint length, IntPtr returned);
    /// <summary>Calls Windows TerminateJobObject for owned process containment and handle management.</summary>
    [DllImport("kernel32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool TerminateJobObject(IntPtr job, uint code);
    /// <summary>Calls Windows TerminateProcess for owned process containment and handle management.</summary>
    [DllImport("kernel32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool TerminateProcess(IntPtr process, uint code);
    /// <summary>Calls Windows ResumeThread for owned process containment and handle management.</summary>
    [DllImport("kernel32.dll", SetLastError = true)] private static extern uint ResumeThread(IntPtr thread);
    /// <summary>Calls Windows CloseHandle for owned process containment and handle management.</summary>
    [DllImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool CloseHandle(IntPtr handle);
    /// <summary>Opens only limited-query process access for verifier ownership checks.</summary>
    [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr OpenProcess(uint access, bool inherit, int identifier);
    /// <summary>Checks exact kernel job membership without inferring ownership from names or virtualized PID numbers.</summary>
    [DllImport("kernel32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool IsProcessInJob(IntPtr process, IntPtr job, [MarshalAs(UnmanagedType.Bool)] out bool result);
}
