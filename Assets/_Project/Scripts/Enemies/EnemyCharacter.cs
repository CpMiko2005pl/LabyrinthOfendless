using System;
using System.Collections.Generic;
using LabyrinthOfEndless.Combat;
using LabyrinthOfEndless.Core;
using UnityEngine;
using UnityEngine.AI;

namespace LabyrinthOfEndless.Enemies
{
    /// <summary>
    /// One enemy: a NavMesh agent standing at its feet, a dressed human model with hitboxes on its
    /// bones, health, a brain and a voice. <see cref="EnemyBootstrap"/> builds them from code when
    /// the world is ready; no part of it lives in a scene.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EnemyCharacter : MonoBehaviour
    {
        public const string ObjectName = "Enemy";

        private const int MinAvoidancePriority = 40;
        private const int AvoidancePrioritySpread = 20;
        private const float WaypointStoppingDistance = 0.3f;

        private static readonly List<EnemyCharacter> s_all = new List<EnemyCharacter>();

        private Collider[] _hitboxes = Array.Empty<Collider>();

        /// <summary>Raised once a new enemy is fully built.</summary>
        public static event Action<EnemyCharacter> Spawned;

        /// <summary>Every enemy that exists right now, dead ones included.</summary>
        public static IReadOnlyList<EnemyCharacter> All => s_all;

        public EnemyConfig Config { get; private set; }

        /// <summary>Which faction this enemy belongs to.</summary>
        public EnemyFaction Faction => Config != null ? Config.Faction : EnemyFaction.Lost;

        /// <summary>The model variant it wears, or null for the placeholder capsule.</summary>
        public EnemyBodyVariant Body { get; private set; }

        public NavMeshAgent Agent { get; private set; }

        public Health Health { get; private set; }

        public EnemyBrain Brain { get; private set; }

        public EnemyAudio Audio { get; private set; }

        /// <summary>The model's animator, or null for the placeholder capsule.</summary>
        public Animator Animator { get; private set; }

        public IReadOnlyList<Collider> Hitboxes => _hitboxes;

        public bool IsDead => Health.IsDead;

        /// <summary>
        /// Builds an enemy standing at <paramref name="feetPosition"/> on the NavMesh, facing the yaw
        /// of <paramref name="rotation"/>. <paramref name="seed"/> picks its looks and drives its choices.
        /// </summary>
        public static EnemyCharacter Spawn(EnemyConfig config, Vector3 feetPosition, Quaternion rotation, int seed)
        {
            var random = new System.Random(seed);
            var root = new GameObject(ObjectName) { layer = GameLayers.Enemy };
            root.transform.SetPositionAndRotation(feetPosition, Quaternion.Euler(0f, rotation.eulerAngles.y, 0f));

            Animator animator = EnemyAppearance.Build(root.transform, config, random, out EnemyBodyVariant body);

            // One kinematic body makes the bone hitboxes a single moving compound collider.
            var rigidbody = root.AddComponent<Rigidbody>();
            rigidbody.isKinematic = true;
            rigidbody.useGravity = false;

            var health = root.AddComponent<Health>();
            health.Initialize(config.MaxHealth);
            List<Collider> hitboxes = EnemyHitboxes.Build(root.transform, animator, health, config);

            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = config.Radius;
            agent.height = config.Height;
            agent.speed = config.WalkSpeed;
            agent.acceleration = config.Acceleration;
            agent.angularSpeed = config.TurnSpeed;
            agent.stoppingDistance = WaypointStoppingDistance;
            agent.autoBraking = true;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.MedQualityObstacleAvoidance;
            agent.avoidancePriority = MinAvoidancePriority + random.Next(AvoidancePrioritySpread);
            agent.Warp(feetPosition);

            var enemy = root.AddComponent<EnemyCharacter>();
            enemy.Config = config;
            enemy.Body = body;
            enemy.Agent = agent;
            enemy.Health = health;
            enemy.Animator = animator;
            enemy._hitboxes = hitboxes.ToArray();

            enemy.Brain = root.AddComponent<EnemyBrain>();
            enemy.Brain.Initialize(enemy, random.Next());
            enemy.Audio = root.AddComponent<EnemyAudio>();
            enemy.Audio.Initialize(enemy);

            Spawned?.Invoke(enemy);
            return enemy;
        }

        private void Awake()
        {
            s_all.Add(this);
        }

        private void OnDestroy()
        {
            s_all.Remove(this);
        }

        // Statics survive between Play sessions when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_all.Clear();
            Spawned = null;
        }
    }
}
