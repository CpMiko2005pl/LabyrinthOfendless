using System.Collections;
using System.Collections.Generic;
using System.Linq;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Enemies;
using LabyrinthOfEndless.Player;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LabyrinthOfEndless.Tests.PlayMode
{
    /// <summary>
    /// The whole first stage runs together: the world builds, the player wakes at the start, an
    /// enemy who sees them runs up and swings, and nothing logs an error on the way.
    /// </summary>
    public sealed class LabyrinthSmokeTest
    {
        private const float WorldTimeout = 60f;
        private const float SettleSeconds = 1f;
        private const float ChaseTimeout = 20f;
        private const float MinPlacement = 6f;
        private const float MaxPlacement = 11f;
        private const float EnemyEyeHeight = 1.6f;

        private readonly List<string> _errors = new List<string>();
        private int _warnings;

        [SetUp]
        public void SetUp()
        {
            _errors.Clear();
            _warnings = 0;
            Application.logMessageReceived += OnLog;
        }

        [TearDown]
        public void TearDown()
        {
            Application.logMessageReceived -= OnLog;
        }

        [UnityTest]
        public IEnumerator TheWorldBuilds_ThePlayerWakesAtTheStart_AndAnEnemyComesToFight()
        {
            SceneManager.LoadScene(GameScenes.Labyrinth);
            float started = Time.realtimeSinceStartup;
            yield return new WaitUntil(() => (WorldEvents.Current != null && PlayerCharacter.Instance != null)
                || Time.realtimeSinceStartup - started > WorldTimeout);

            IWorld world = WorldEvents.Current;
            Assert.That(world, Is.Not.Null, $"the world was not ready within {WorldTimeout} s");
            Assert.That(PlayerCharacter.Instance, Is.Not.Null, "no player was created");
            Debug.Log($"[Smoke] World ready after {Time.realtimeSinceStartup - started:F1} s.");

            yield return new WaitForSeconds(SettleSeconds);
            PlayerCharacter player = PlayerCharacter.Instance;
            Vector3 offset = player.transform.position - world.PlayerSpawnPosition;
            Assert.That(new Vector2(offset.x, offset.z).magnitude, Is.LessThan(0.5f), "the player stands where the world said");
            Assert.That(offset.y, Is.InRange(-0.3f, 0.3f), "the player neither fell through nor floats");
            Assert.That(player.Motor.IsGrounded, Is.True, "the player stands on the ground");
            Assert.That(player.Health.IsDead, Is.False);

            int expectedLost = Mathf.Min(EnemyBootstrap.LoadConfig().Count, world.EnemySpawnPoints.Count);
            EnemyCharacter[] lost = EnemyCharacter.All.Where(e => e.Faction == EnemyFaction.Lost).ToArray();
            Assert.That(lost.Length, Is.EqualTo(expectedLost), "every Lost spawn slot got its enemy");
            Assert.That(EnemyCharacter.All.All(e => e.Agent.isOnNavMesh), Is.True, "every enemy stands on the NavMesh");

            EnemyCharacter enemy = lost.OrderBy(e => Vector3.Distance(e.transform.position, player.transform.position)).First();
            Assert.That(TryFindSpotInSight(player, out Vector3 spot), Is.True, "there is open ground within sight of the start");
            enemy.Agent.Warp(spot);
            Vector3 toPlayer = player.transform.position - spot;
            toPlayer.y = 0f;
            enemy.transform.rotation = Quaternion.LookRotation(toPlayer);

            float health = player.Health.Current;
            float reach = enemy.Config.AttackRange + 0.3f;
            started = Time.time;
            yield return new WaitUntil(() => player.Health.Current < health
                || Distance(enemy, player) <= reach
                || Time.time - started > ChaseTimeout);

            Assert.That(Distance(enemy, player) <= reach || player.Health.Current < health, Is.True,
                $"the enemy came no closer than {Distance(enemy, player):F1} m in {ChaseTimeout} s (state {enemy.Brain.State})");
            EnemyState state = enemy.Brain.State;
            Assert.That(state == EnemyState.Chase || state == EnemyState.Attack, Is.True, $"the enemy is after the player (state {state})");
            Debug.Log($"[Smoke] The enemy reached the player after {Time.time - started:F1} s.");

            yield return new WaitUntil(() => player.Health.Current < health || Time.time - started > ChaseTimeout);
            Assert.That(player.Health.Current, Is.LessThan(health), "the enemy's blow landed");

            Assert.That(_errors, Is.Empty, "the console stayed free of errors");
            Debug.Log($"[Smoke] Passed with {_warnings} warnings in the console.");
        }

        private void OnLog(string message, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            {
                _errors.Add(message);
            }
            else if (type == LogType.Warning)
            {
                _warnings++;
            }
        }

        private static float Distance(EnemyCharacter enemy, PlayerCharacter player)
        {
            Vector3 offset = enemy.transform.position - player.transform.position;
            offset.y = 0f;
            return offset.magnitude;
        }

        // A point on the NavMesh a few metres away from which the player is in plain sight and reachable on foot.
        private static bool TryFindSpotInSight(PlayerCharacter player, out Vector3 spot)
        {
            Vector3 eye = player.Camera.transform.position;
            var path = new NavMeshPath();
            for (float distance = MinPlacement; distance <= MaxPlacement; distance += 1f)
            {
                for (int step = 0; step < 16; step++)
                {
                    float angle = step * Mathf.PI / 8f;
                    Vector3 candidate = player.transform.position + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * distance;
                    if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 1.5f, NavMesh.AllAreas)
                        || Physics.Linecast(hit.position + Vector3.up * EnemyEyeHeight, eye, GameLayers.SightBlockingMask, QueryTriggerInteraction.Ignore)
                        || !NavMesh.CalculatePath(hit.position, player.transform.position, NavMesh.AllAreas, path)
                        || path.status != NavMeshPathStatus.PathComplete)
                    {
                        continue;
                    }

                    spot = hit.position;
                    return true;
                }
            }

            spot = default;
            return false;
        }
    }
}
