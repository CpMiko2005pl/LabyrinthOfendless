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

        [Test]
        public void ShadersFoundByName_AreInTheBuild()
        {
            var inBuild = new System.Collections.Generic.HashSet<string>(
                BuildAudit.ShadersInBuild().Where(s => s != null).Select(s => s.name));
            List<BuildAudit.Use> missing = BuildAudit.ShaderNames(Sources)
                .Where(u => !inBuild.Contains(u.Value)).ToList();
            Assert.That(missing, Is.Empty,
                "Shader.Find names no asset brings into a build:\n" + string.Join("\n", missing));
        }

        [Test]
        public void ResourcePaths_ExistInResourcesFolders()
        {
            // Paths worked out at run time (a variable, not a literal or constant) cannot be
            // checked here; they are listed in docs/gotowosc-builda.md instead.
            var unresolved = new List<BuildAudit.Use>();
            List<BuildAudit.Use> paths = BuildAudit.ResourcePaths(Sources, unresolved);
            Assert.That(paths.Count, Is.GreaterThan(40), "the scan found too little to be trusted");
            List<BuildAudit.Use> missing = paths.Where(u => !BuildAudit.ResourceExists(u.Value)).ToList();
            Assert.That(missing, Is.Empty,
                "Resources.Load paths with no asset in a Resources folder:\n" + string.Join("\n", missing));
        }

        [Test]
        public void OnlyLabyrinthScene_IsEnabledInBuild()
        {
            List<string> enabled = EditorBuildSettings.scenes
                .Where(s => s.enabled).Select(s => s.path).ToList();
            Assert.That(enabled, Is.EqualTo(new[] { FirstBuildSettings.LabyrinthScenePath }),
                "exactly one scene must be enabled in the build:\n" + string.Join("\n", enabled));
        }

        [Test]
        public void SampleScene_IsNotEnabledInBuild()
        {
            EditorBuildSettingsScene sample = EditorBuildSettings.scenes
                .FirstOrDefault(s => s.path == FirstBuildSettings.SampleScenePath);
            Assert.That(sample == null || !sample.enabled, Is.True,
                "SampleScene.unity stays on disk but must not be enabled in the build");
        }

        [Test]
        public void CompanyName_IsSetForFirstBuild()
        {
            Assert.That(PlayerSettings.companyName, Is.Not.EqualTo("DefaultCompany"),
                "company name must be set before the first player saves exist");
            Assert.That(PlayerSettings.companyName, Is.EqualTo(FirstBuildSettings.CompanyName));
        }

        [Test]
        public void ColorSpace_IsLinear()
        {
            Assert.That(PlayerSettings.colorSpace, Is.EqualTo(UnityEngine.ColorSpace.Linear),
                "the project renders in Linear (docs/gotowosc-builda.md); Gamma would rebuild every material look");
        }

        [Test]
        public void GpuSkinningAndMeshDeformation_MatchHead()
        {
            Assert.That(PlayerSettings.gpuSkinning, Is.True);
            Assert.That(PlayerSettings.meshDeformation, Is.EqualTo(MeshDeformation.GPUBatched));
        }

        [Test]
        public void BundleVersionAndInputHandler_MatchHead()
        {
            Assert.That(PlayerSettings.bundleVersion, Is.EqualTo(PlayerSettingsRestore.BundleVersion));
            var settings = new SerializedObject(
                AssetDatabase.LoadMainAssetAtPath("ProjectSettings/ProjectSettings.asset"));
            SerializedProperty handler = settings.FindProperty("activeInputHandler");
            Assert.That(handler, Is.Not.Null);
            Assert.That(handler.intValue, Is.EqualTo(1),
                "only the new Input System is enabled (activeInputHandler: 1), UnityEngine.Input does not work");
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
