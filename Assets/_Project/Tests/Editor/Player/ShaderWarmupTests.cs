using LabyrinthOfEndless.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Player
{
    /// <summary>
    /// The variant collection warmed at load must hold the variants that are first
    /// used in Glebia (its panorama sky, the emissive vein stone) and the wall and
    /// ground variants in the renderer's shadowed, occluded form, so the first deep
    /// frame of a build does not create them mid-frame.
    /// </summary>
    public sealed class ShaderWarmupTests
    {
        private Material _wall;
        private Material _sky;

        [SetUp]
        public void SetUp()
        {
            _wall = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/World/M_LabyrinthWall.mat");
            _sky = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/World/M_Glebia_Sky.mat");
        }

        [Test]
        public void BuildCollection_HoldsTheWallAndTheGlebiaSkyShaders()
        {
            Assert.That(_wall, Is.Not.Null, "wall material");
            Assert.That(_sky, Is.Not.Null, "Glebia sky material");

            ShaderVariantCollection collection = ShaderWarmup.BuildCollection(new[] { _wall, _sky });

            Assert.That(collection.shaderCount, Is.EqualTo(2));
            var skyVariant = new ShaderVariantCollection.ShaderVariant(
                _sky.shader, UnityEngine.Rendering.PassType.Normal);
            Assert.That(collection.Contains(skyVariant), Is.True, "the panorama sky variant is the one first created at the Glebia gate");
        }

        [Test]
        public void BuildCollection_AddsTheRendererKeywordFormOfTheWall_ButOnlyItsOwnFormOfTheSky()
        {
            ShaderVariantCollection collection = ShaderWarmup.BuildCollection(new[] { _wall, _sky });

            var wallShadowed = new ShaderVariantCollection.ShaderVariant(
                _wall.shader, UnityEngine.Rendering.PassType.ScriptableRenderPipeline,
                "_MAIN_LIGHT_SHADOWS_CASCADE", "_SHADOWS_SOFT_HIGH", "_SCREEN_SPACE_OCCLUSION");
            Assert.That(collection.Contains(wallShadowed), Is.True,
                "the wall must be warmed in the form the PC renderer draws it, not only in the material's bare form");
        }

        [Test]
        public void BuildCollection_SkipsMissingMaterials_AndCollapsesDuplicates()
        {
            ShaderVariantCollection collection = ShaderWarmup.BuildCollection(new Material[] { null, _wall, _wall });

            Assert.That(collection.shaderCount, Is.EqualTo(1));
            Assert.That(collection.variantCount, Is.EqualTo(3),
                "bare, shadowed and shadowed-with-additional-lights forms of the one wall shader");
        }

        [Test]
        public void PreloadedCollectionAsset_ExistsAndCoversTheDeepLandShaders()
        {
            var collection = AssetDatabase.LoadAssetAtPath<ShaderVariantCollection>(
                "Assets/_Project/Resources/" + ShaderWarmup.CollectionResourcePath + ".shadervariants");

            Assert.That(collection, Is.Not.Null, "run Tools/Labyrinth/Build Shader Warmup Collection");
            Assert.That(collection.shaderCount, Is.EqualTo(6),
                "wall, ground, Glebia sky, black water, vein stone and black stone shaders");
            var skyVariant = new ShaderVariantCollection.ShaderVariant(
                _sky.shader, UnityEngine.Rendering.PassType.Normal);
            Assert.That(collection.Contains(skyVariant), Is.True, "Skybox/Panoramic must be warmed before Glebia");
            var wallShadowed = new ShaderVariantCollection.ShaderVariant(
                _wall.shader, UnityEngine.Rendering.PassType.ScriptableRenderPipeline,
                "_MAIN_LIGHT_SHADOWS_CASCADE", "_SHADOWS_SOFT_HIGH", "_SCREEN_SPACE_OCCLUSION");
            Assert.That(collection.Contains(wallShadowed), Is.True, "Labyrinth/Stone Wall must be warmed in its drawn form");
        }

        [Test]
        public void PreloadedCollectionAsset_LoadedThroughResources_ReportsExpectedCounts()
        {
            // The exact runtime path of ShaderWarmup.WarmUpPreloaded. In EditMode
            // this passes even without the fix; the registration test below is the
            // one that catches the player failure.
            var collection = Resources.Load<ShaderVariantCollection>(ShaderWarmup.CollectionResourcePath);

            Assert.That(collection, Is.Not.Null, "the collection must be loadable from Resources");
            Assert.That(collection.shaderCount, Is.EqualTo(6));
            Assert.That(collection.variantCount, Is.EqualTo(16));
        }

        [Test]
        public void PreloadedCollectionAsset_IsRegisteredInGraphicsSettingsPreloadedShaders()
        {
            // Regression test for rebuild 4: the collection existed under Resources
            // with 16 variants, yet the built game logged "Warmed 0 variants of 0
            // shaders", because Unity only keeps and auto-warms the variants of
            // collections registered in Graphics Settings > Preloaded Shaders.
            var collection = AssetDatabase.LoadAssetAtPath<ShaderVariantCollection>(
                "Assets/_Project/Resources/" + ShaderWarmup.CollectionResourcePath + ".shadervariants");
            Assert.That(collection, Is.Not.Null, "run Tools/Labyrinth/Build Shader Warmup Collection");

            var settings = UnityEngine.Rendering.GraphicsSettings.GetGraphicsSettings();
            Assert.That(settings, Is.Not.Null, "graphics settings asset");
            var serialized = new SerializedObject(settings);
            SerializedProperty preloaded = serialized.FindProperty("m_PreloadedShaders");
            Assert.That(preloaded, Is.Not.Null, "m_PreloadedShaders in GraphicsSettings");

            bool registered = false;
            for (int i = 0; i < preloaded.arraySize; i++)
                if (preloaded.GetArrayElementAtIndex(i).objectReferenceValue == collection)
                    registered = true;
            Assert.That(registered, Is.True,
                "without this registration a player build strips the collection's variants and WarmUpPreloaded warms nothing");
        }
    }
}
