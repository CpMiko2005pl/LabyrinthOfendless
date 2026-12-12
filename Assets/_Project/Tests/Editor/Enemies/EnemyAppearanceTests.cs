using System.Linq;
using LabyrinthOfEndless.Enemies;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Enemies
{
    public sealed class EnemyAppearanceTests
    {
        [TestCase(false)]
        [TestCase(true)]
        public void ReturningToSpotReusesFactionMaterialsAndBody(bool hunter)
        {
            var config = Object.Instantiate(EnemyBootstrap.LoadConfig());
            if (hunter) config.ConfigureAsHunterPrototype();
            var root = new GameObject("Appearance test");
            try
            {
                string prefix = hunter ? "M_Hunter" : "M_Lost";
                for (int variant = 0; variant < 4; variant++)
                {
                    int seed = Enumerable.Range(1, 100).First(s => new System.Random(s).Next(4) == variant);
                    var first = EnemyAppearance.Build(root.transform, config, new System.Random(seed), out var body);
                    var again = EnemyAppearance.Build(root.transform, config, new System.Random(seed), out var other);
                    Assert.That(other, Is.SameAs(body));
                    var materials = Materials(first);
                    CollectionAssert.AreEqual(materials, Materials(again));
                    foreach (string name in new[] { prefix + variant, prefix + body.Model.name.Substring("Peasant_".Length) })
                    {
                        var material = materials.First(m => m.name == name);
                        Assert.That(material, Is.SameAs(Resources.Load<Material>("People/" + name)));
                        Assert.That(material.GetFloat("_Metallic"), Is.Zero);
                        Assert.That(material.GetTexture("_MetallicGlossMap"), Is.Null);
                        Assert.That(material.GetFloat("_Smoothness"), Is.LessThanOrEqualTo(.15f));
                        Assert.That(material.GetTexture("_BaseMap").width, Is.EqualTo(1024));
                    }

                    Transform head = first.GetBoneTransform(HumanBodyBones.Head);
                    Assert.That(head.Find("Cowl") != null, Is.EqualTo(hunter));
                    if (!hunter && variant > 0)
                    {
                        string style = new[] { "", "Bindings", "Sack", "Wrap" }[variant];
                        Assert.That(head.Find(style), Is.Not.Null);
                    }
                    if (hunter)
                    {
                        int neighbour = Enumerable.Range(seed + 1, 100).First(s => new System.Random(s).Next(4) == variant);
                        var otherHunter = EnemyAppearance.Build(root.transform, config, new System.Random(neighbour), out _);
                        Assert.That(WoolTint(again), Is.EqualTo(WoolTint(first)));
                        Assert.That(WoolTint(otherHunter), Is.Not.EqualTo(WoolTint(first)));
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(config);
            }
        }

        private static Color WoolTint(Animator model)
        {
            var block = new MaterialPropertyBlock();
            model.GetBoneTransform(HumanBodyBones.Head).Find("Cowl").GetComponentInChildren<MeshRenderer>().GetPropertyBlock(block);
            return block.GetColor("_BaseColor");
        }

        private static Material[] Materials(Animator model)
        {
            return model.GetComponentsInChildren<Renderer>().SelectMany(r => r.sharedMaterials).ToArray();
        }
    }
}
