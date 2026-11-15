// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace GeurtsGameForge.GitFlow;

/// <summary>Resolves existing Windows directory identities, including short-name aliases, for shared write coordination.</summary>
internal static class RepositoryPaths
{
    /// <summary>Resolves an existing parent through its filesystem handle and preserves any nonexistent destination suffix.</summary>
    internal static string Resolve(string path)
    {
        var full = Path.GetFullPath(path);
        if (!OperatingSystem.IsWindows()) return full;
        var existing = full;
        var suffix = new Stack<string>();
        while (!Directory.Exists(existing))
        {
            suffix.Push(Path.GetFileName(existing));
            existing = Path.GetDirectoryName(existing) ?? throw new DirectoryNotFoundException("No accessible parent directory for " + path);
        }
        using var handle = CreateFile(existing, 0, 7, IntPtr.Zero, 3, 0x02000000, IntPtr.Zero);
        if (handle.IsInvalid) throw new IOException("Cannot resolve directory identity.", new Win32Exception(Marshal.GetLastWin32Error()));
        var text = new StringBuilder(1024);
        var length = GetFinalPathNameByHandle(handle, text, text.Capacity, 0);
        if (length == 0 || length >= text.Capacity) throw new IOException("Cannot resolve a bounded canonical directory identity.");
        var resolved = text.ToString();
        if (resolved.StartsWith(@"\\?\UNC\", StringComparison.Ordinal)) resolved = @"\\" + resolved[8..];
        else if (resolved.StartsWith(@"\\?\", StringComparison.Ordinal)) resolved = resolved[4..];
        foreach (var segment in suffix) resolved = Path.Combine(resolved, segment);
        return Path.TrimEndingDirectorySeparator(resolved);
    }

    /// <summary>Opens a directory identity without requesting read/write content access.</summary>
    [DllImport("kernel32.dll", EntryPoint = "CreateFileW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint creation, uint flags, IntPtr template);

    /// <summary>Retrieves the filesystem's normalized path for an existing directory handle.</summary>
    [DllImport("kernel32.dll", EntryPoint = "GetFinalPathNameByHandleW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint GetFinalPathNameByHandle(SafeFileHandle handle, StringBuilder path, int size, uint flags);
}
