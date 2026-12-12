using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Player;
using UnityEngine;

namespace LabyrinthOfEndless.Build.Editor
{
    /// <summary>
    /// Compiles the game's scripts the way a Windows build would (no editor assemblies, no
    /// UNITY_EDITOR) without building the player, and lists the errors. Code that uses
    /// UnityEditor outside an Editor folder or <c>#if UNITY_EDITOR</c> compiles in the editor
    /// and breaks only here. Takes a minute or two; the output goes to the system's temp folder.
    /// </summary>
    public static class PlayerScriptsCheck
    {
        public const string MenuPath = "Tools/Labyrinth/Build/Check Player Scripts";

        /// <summary>Where the menu writes its report (project root, outside Assets/).</summary>
        public const string ReportPath = "Temp/PlayerScriptsCheck.txt";

        public static string OutputFolder => Path.Combine(Path.GetTempPath(), "LabyrinthOfEndless-PlayerScripts");

        [MenuItem(MenuPath)]
        public static void CheckFromMenu()
        {
            string report = Run(BuildTarget.StandaloneWindows64);
            File.WriteAllText(ReportPath, report);
            Debug.Log("[Build] " + report);
        }

        /// <summary>For agents: starts the check after the current call returns and writes the report to <see cref="ReportPath"/>.</summary>
        public static string CheckLater()
        {
            if (File.Exists(ReportPath))
            {
                File.Delete(ReportPath);
            }

            EditorApplication.delayCall += CheckFromMenu;
            return "started; report in " + ReportPath;
        }

        /// <summary>Compiles the player scripts for <paramref name="target"/>; returns "OK ..." or "FAILED ..." with one error per line.</summary>
        public static string Run(BuildTarget target)
        {
            var errors = new List<string>();
            void Listen(string message, string stack, LogType type)
            {
                if ((type == LogType.Error || type == LogType.Exception) && !errors.Contains(message))
                {
                    errors.Add(message);
                }
            }

            ScriptCompilationResult result;
            DateTime started = DateTime.Now;
            Application.logMessageReceived += Listen;
            try
            {
                Directory.CreateDirectory(OutputFolder);
                var settings = new ScriptCompilationSettings
                {
                    target = target,
                    group = BuildPipeline.GetBuildTargetGroup(target),
                    options = ScriptCompilationOptions.None,
                };
                result = PlayerBuildInterface.CompilePlayerScripts(settings, OutputFolder);
            }
            finally
            {
                Application.logMessageReceived -= Listen;
            }

            int assemblies = result.assemblies != null ? result.assemblies.Count : 0;
            var report = new StringBuilder();
            bool failed = errors.Count > 0 || assemblies == 0;
            report.Append(failed ? "FAILED" : "OK").Append(": ").Append(target).Append(", ")
                .Append(assemblies).Append(" assemblies, ").Append(errors.Count).Append(" errors, ")
                .Append((DateTime.Now - started).TotalSeconds.ToString("F0")).Append(" s");
            foreach (string error in errors)
            {
                report.Append('\n').Append(error);
            }

            return report.ToString();
        }
    }
}
