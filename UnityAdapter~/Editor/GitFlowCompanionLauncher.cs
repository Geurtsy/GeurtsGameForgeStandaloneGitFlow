// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace GeurtsGameForge.GitFlow.Companion
{
    /// <summary>Offers a passive opt-in Editor launch action; it owns no runner, game state or companion lifetime.</summary>
    public static class GitFlowCompanionLauncher
    {
        private const string ExecutablePreference = "GeurtsGameForge.GitFlow.Companion.Executable";

        /// <summary>Opens only the user-selected verified companion with this project's literal selection argument.</summary>
        [MenuItem("Tools/Geurts Game Forge/GitFlow/Open GitFlow for this project")]
        public static void OpenForThisProject()
        {
            try
            {
                string executable = EditorPrefs.GetString(ExecutablePreference, "");
                if (!File.Exists(executable))
                {
                    executable = EditorUtility.OpenFilePanel("Select installed GitFlow companion (no installation or queue activation)", "", "exe");
                    if (string.IsNullOrEmpty(executable)) return;
                }
                ProcessStartInfo start = ProjectLaunchArguments.Create(executable, Directory.GetParent(Application.dataPath).FullName);
                EditorPrefs.SetString(ExecutablePreference, start.FileName);
                using (Process process = Process.Start(start)) { if (process == null) throw new IOException("The companion did not start."); }
            }
            catch (Exception exception) { EditorUtility.DisplayDialog("GitFlow unavailable", exception.Message + "\nThe project and legacy runners were preserved. Select a verified installed companion and retry explicitly.", "Close"); }
        }

        /// <summary>Changes only this user's external application-path preference, without installing into a game or starting work.</summary>
        [MenuItem("Tools/Geurts Game Forge/GitFlow/Select companion executable")]
        public static void SelectExecutable()
        {
            string selected = EditorUtility.OpenFilePanel("Select installed GitFlow companion", "", "exe");
            if (string.IsNullOrEmpty(selected)) return;
            try { ProjectLaunchArguments.Create(selected, Directory.GetParent(Application.dataPath).FullName); EditorPrefs.SetString(ExecutablePreference, selected); }
            catch (Exception exception) { EditorUtility.DisplayDialog("GitFlow unavailable", exception.Message, "Close"); }
        }
    }
}
