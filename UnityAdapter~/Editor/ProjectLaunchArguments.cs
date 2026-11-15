// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Diagnostics;
using System.IO;
using System.Text;
#nullable enable

namespace GeurtsGameForge.GitFlow.Companion
{
    /// <summary>Shares a C# 9/.NET Standard-compatible launch contract without importing Unity into the desktop.</summary>
    public static class ProjectLaunchArguments
    {
        /// <summary>Creates only a validated project-selection launch; no queue, shell, agent or integration command can be supplied.</summary>
        public static ProcessStartInfo Create(string executable, string project)
        {
            string application = Path.GetFullPath(executable);
            string directory = Path.GetFullPath(project);
            if (!File.Exists(application) || !string.Equals(Path.GetFileName(application), "GeurtsGameForge.GitFlow.exe", StringComparison.OrdinalIgnoreCase)) throw new IOException("Choose the installed GeurtsGameForge.GitFlow.exe.");
            if (!Directory.Exists(directory) || application.Length > 259 || directory.Length > 200) throw new IOException("Project/application path unavailable or too long; nothing was launched.");
            for (DirectoryInfo? parent = new DirectoryInfo(directory); parent != null; parent = parent.Parent)
                if ((parent.Attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("Project selection cannot traverse a link/junction.");
            FileVersionInfo version = FileVersionInfo.GetVersionInfo(application);
            if (!(version.ProductName ?? "").Contains("GeurtsGameForge") || version.FileMajorPart == 0 && version.FileMinorPart < 5) throw new IOException("The selected application lacks the verified Milestone 5 project-selection contract.");
            return new ProcessStartInfo(application) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(application), Arguments = "--select-project " + Quote(directory) };
        }

        /// <summary>Quotes a single Windows argument, preserving whitespace, quotes and trailing backslashes without shell interpretation.</summary>
        public static string Quote(string argument)
        {
            if (argument.IndexOf('\0') >= 0 || argument.IndexOf('\r') >= 0 || argument.IndexOf('\n') >= 0) throw new IOException("Invalid project argument.");
            StringBuilder text = new StringBuilder("\""); int slashes = 0;
            foreach (char value in argument)
            {
                if (value == '\\') { slashes++; continue; }
                if (value == '"') { text.Append('\\', slashes * 2 + 1).Append('"'); slashes = 0; continue; }
                text.Append('\\', slashes).Append(value); slashes = 0;
            }
            return text.Append('\\', slashes * 2).Append('"').ToString();
        }
    }
}
