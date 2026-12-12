using System.Collections.Generic;
using System.Linq;
using LabyrinthOfEndless.Build.Editor;
using NUnit.Framework;
using UnityEditor;

namespace LabyrinthOfEndless.Tests.Editor.Build
{
    /// <summary>What would break only in a Windows build, checked without building (package AM).</summary>
    public sealed class BuildReadinessTests
    {
        private static List<string> s_sources;

        private static List<string> Sources => s_sources ??= BuildAudit.PlayerSources();

        [Test]
        public void TheGameHasScriptsToCheck()
        {
            Assert.That(Sources.Count, Is.GreaterThan(100));
            // An Editor folder inside a game assembly is still game code (Trade/Editor builds only under #if UNITY_EDITOR).
            Assert.That(Sources.Any(f => f.StartsWith("Assets/_Project/Editor/")), Is.False, "the editor assembly is not game code");
            Assert.That(Sources, Has.Member("Assets/_Project/Scripts/Core/WorldEvents.cs"));
        }

        [Test]
        public void GameCode_UsesNoEditorApiOutsideUnityEditorBlocks()
        {
            List<BuildAudit.Use> found = BuildAudit.EditorApiOutsideEditor(Sources);
            Assert.That(found, Is.Empty, "editor API a build cannot compile:\n" + string.Join("\n", found));
        }

        [Test]
        public void TheEditorApiScan_SeesThroughUnityEditorBlocks()
        {
            string path = FileUtil.GetUniqueTempPathInProject() + ".cs";
            System.IO.File.WriteAllLines(path, new[]
            {
                "#if UNITY_EDITOR",
                "using UnityEditor;",
                "#endif",
                "#if !UNITY_EDITOR",
                "#else",
                "class A { void F() { UnityEditor.EditorApplication.Beep(); } }",
                "#endif",
                "// UnityEditor.Selection in a comment",
                "class B { void G() { UnityEditor.EditorApplication.Beep(); } }",
            });
            try
            {
                List<BuildAudit.Use> found = BuildAudit.EditorApiOutsideEditor(new[] { path });
                Assert.That(found.Select(u => u.Line), Is.EqualTo(new[] { 9 }));
            }
            finally
            {
                System.IO.File.Delete(path);
            }
        }

        /// <summary>The real thing: compiles the player scripts for Windows (about half a minute).</summary>
        [Test, Explicit("compiles the player scripts, ~30 s; run by hand or before a build")]
        public void PlayerScripts_CompileForWindows()
        {
            string report = PlayerScriptsCheck.Run(BuildTarget.StandaloneWindows64);
            Assert.That(report, Does.StartWith("OK"), report);
        }
    }
}
