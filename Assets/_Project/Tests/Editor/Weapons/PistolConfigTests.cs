using LabyrinthOfEndless.Weapons;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Weapons
{
    /// <summary>The pistol keeps the numbers of DESIGN.md 4.2, and its built asset is complete.</summary>
    public sealed class PistolConfigTests
    {
        private const float HumanHealth = 100f;
        private const float HeadMultiplier = 3f;

        [Test]
        public void Defaults_GiveAFullMagazineOfEightAndOneSpare()
        {
            var config = ScriptableObject.CreateInstance<PistolConfig>();
            try
            {
                Assert.That(config.MagazineSize, Is.EqualTo(8));
                Assert.That(config.StartingReserve, Is.EqualTo(8));
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void AHuman_FallsAfterTwoOrThreeBodyHits_OrOneToTheHead()
        {
            var config = ScriptableObject.CreateInstance<PistolConfig>();
            try
            {
                Assert.That(config.MinDamage * 3f, Is.GreaterThanOrEqualTo(HumanHealth), "three hits always kill");
                Assert.That(config.MinDamage * 2f, Is.LessThan(HumanHealth), "two weak hits do not");
                Assert.That(config.MaxDamage * 2f, Is.GreaterThanOrEqualTo(HumanHealth), "two strong hits do");
                Assert.That(config.MinDamage * HeadMultiplier, Is.GreaterThanOrEqualTo(HumanHealth), "a head hit always kills");
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void BuiltAsset_HasTheModelAndItsSounds()
        {
            var config = AssetDatabase.LoadAssetAtPath<PistolConfig>("Assets/_Project/Resources/Weapons/PistolConfig.asset");
            Assume.That(config, Is.Not.Null, "Run Tools/Labyrinth/Weapons/Build Pistol Assets first.");

            Assert.That(config.ViewModelPrefab, Is.Not.Null);
            Assert.That(config.ShotClips, Is.Not.Empty);
            Assert.That(config.DryFireClips, Is.Not.Empty);
            Assert.That(config.MagazineOutClip, Is.Not.Null);
            Assert.That(config.MagazineInClip, Is.Not.Null);

            Transform prefab = config.ViewModelPrefab.transform;
            Assert.That(prefab.Find("Muzzle"), Is.Not.Null);
            Assert.That(prefab.Find("Sight"), Is.Not.Null);
        }
    }
}
