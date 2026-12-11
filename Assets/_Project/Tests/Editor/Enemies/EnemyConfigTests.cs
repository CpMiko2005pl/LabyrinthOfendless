using System.Linq;
using LabyrinthOfEndless.Enemies;
using LabyrinthOfEndless.Player;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Enemies
{
    /// <summary>The enemy can be outrun only by sprinting, and its built assets are complete.</summary>
    public sealed class EnemyConfigTests
    {
        private const string ConfigPath = "Assets/_Project/Resources/Enemies/EnemyConfig.asset";

        [Test]
        public void ChaseSpeed_BeatsAWalkingPlayer_ButNotASprintingOne()
        {
            var enemy = ScriptableObject.CreateInstance<EnemyConfig>();
            var player = ScriptableObject.CreateInstance<PlayerMovementSettings>();
            try
            {
                Assert.That(enemy.ChaseSpeed, Is.GreaterThan(player.WalkSpeed));
                Assert.That(enemy.ChaseSpeed, Is.LessThan(player.SprintSpeed));
            }
            finally
            {
                Object.DestroyImmediate(enemy);
                Object.DestroyImmediate(player);
            }
        }

        [Test]
        public void BuiltAsset_HasHumanoidBodies_DressedInItsMaterials()
        {
            EnemyConfig config = LoadBuilt();

            Assert.That(config.Bodies, Is.Not.Empty);
            foreach (EnemyBodyVariant body in config.Bodies)
            {
                Assert.That(body.Model, Is.Not.Null);
                Avatar avatar = body.Model.GetComponent<Animator>().avatar;
                Assert.That(avatar != null && avatar.isValid && avatar.isHuman, Is.True, body.Model.name + " has a Humanoid avatar");
                Assert.That(body.Clothes, Is.Not.Empty);
                Assert.That(body.Skins, Is.Not.Empty);

                Material[] used = body.Model.GetComponentsInChildren<SkinnedMeshRenderer>(true).SelectMany(r => r.sharedMaterials).ToArray();
                Assert.That(used.Any(m => body.Clothes.Contains(m)), Is.True, body.Model.name + " wears one of the clothes materials");
                Assert.That(used.Any(m => body.Skins.Contains(m)), Is.True, body.Model.name + " has one of the skin materials");
                Assert.That(used.All(m => m != null && m.shader.name == "Universal Render Pipeline/Lit"), Is.True, "every slot uses URP Lit");
            }

            Assert.That(config.HairMaterials, Is.Not.Empty);
            Assert.That(config.DeathClips, Is.Not.Empty);
            Assert.That(config.PunchHitClips, Is.Not.Empty);
        }

        [Test]
        public void BuiltAsset_HasEveryAnimatorState_AndBlowsThatLandBeforeTheyEnd()
        {
            EnemyConfig config = LoadBuilt();
            var controller = config.AnimatorController as AnimatorController;
            Assert.That(controller, Is.Not.Null);
            Assert.That(controller.parameters.Select(p => p.name), Does.Contain(EnemyAnimatorStates.SpeedParameter));

            string[] states = controller.layers[0].stateMachine.states.Select(s => s.state.name).ToArray();
            Assert.That(states, Does.Contain(EnemyAnimatorStates.Locomotion));
            Assert.That(states, Does.Contain(EnemyAnimatorStates.HitBody));
            Assert.That(states, Does.Contain(EnemyAnimatorStates.HitHead));
            Assert.That(states, Does.Contain(EnemyAnimatorStates.Death));
            Assert.That(controller.layers[0].stateMachine.states.All(s => s.state.motion != null), Is.True, "every state has a motion");

            Assert.That(config.Attacks, Is.Not.Empty);
            foreach (EnemyAttackMove attack in config.Attacks)
            {
                Assert.That(states, Does.Contain(attack.State));
                Assert.That(attack.StrikeTime, Is.GreaterThan(0.1f).And.LessThan(attack.Duration), attack.State + " gives a moment to react");
                Assert.That(attack.MaxDamage, Is.LessThan(25f), attack.State + " takes a fraction of the player's 100 points");
            }
        }

        private static EnemyConfig LoadBuilt()
        {
            var config = AssetDatabase.LoadAssetAtPath<EnemyConfig>(ConfigPath);
            Assume.That(config, Is.Not.Null, "Run Tools/Labyrinth/Enemies/Build Enemy Assets first.");
            return config;
        }
    }
}
