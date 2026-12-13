using System.Collections.Generic;
using LabyrinthOfEndless.Core;
using UnityEngine;
using UnityEngine.AI;

namespace LabyrinthOfEndless.Enemies
{
    public static class EnemyBootstrap
    {
        /// <summary>Living enemies of both factions in the loaded area, at most.</summary>
        public const int MaxEnemies = 12;

        private static int s_reservedSlots;

        /// <summary>Living enemies right now, of both factions.</summary>
        public static int LivingCount
        {
            get
            {
                int count = 0;
                IReadOnlyList<EnemyCharacter> all = EnemyCharacter.All;
                for (int i = 0; i < all.Count; i++)
                {
                    if (all[i] != null && !all[i].IsDead)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        /// <summary>Slots held for enemies not spawned yet (a pair's second member, a forming procession).</summary>
        public static int ReservedSlots => s_reservedSlots;

        /// <summary>True when <paramref name="count"/> more enemies fit under the cap, reservations included.</summary>
        public static bool CanReserveSlots(int living, int reserved, int count) =>
            count >= 0 && living + reserved + count <= MaxEnemies;

        /// <summary>
        /// Holds <paramref name="count"/> slots for a spawner that places its enemies over several
        /// frames, so nobody else takes them in between. Nothing is held when they do not all fit.
        /// </summary>
        public static bool TryReserveSlots(int count)
        {
            if (!CanReserveSlots(LivingCount, s_reservedSlots, count))
            {
                return false;
            }

            s_reservedSlots += count;
            return true;
        }

        /// <summary>One held slot is spent on the enemy that just spawned.</summary>
        public static void ConsumeReservedSlot()
        {
            if (s_reservedSlots > 0)
            {
                s_reservedSlots--;
            }
        }

        /// <summary>Gives held slots back when their spawner gives up or is torn down first.</summary>
        public static void ReleaseReservedSlots(int count)
        {
            if (count > 0)
            {
                s_reservedSlots = Mathf.Max(0, s_reservedSlots - count);
            }
        }

        private static EnemyConfig s_defaults;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Initialize()
        {
            WorldEvents.AreaChanged -= Refresh;
            WorldEvents.AreaChanged += Refresh;
            WorldEvents.Unsubscribe(OnWorldReady);
            WorldEvents.Subscribe(OnWorldReady);
            WorldEvents.Unloaded -= OnWorldUnloaded;
            WorldEvents.Unloaded += OnWorldUnloaded;
            WorldEvents.OriginShifted -= OnOriginShifted;
            WorldEvents.OriginShifted += OnOriginShifted;
        }

        // The world re-centres itself on the player's region; every enemy moves with it.
        private static void OnOriginShifted(Vector3 offset)
        {
            if (s_director != null)
            {
                s_director.Shift(offset);
            }

            foreach (EnemyCharacter enemy in EnemyCharacter.All)
            {
                if (enemy != null && enemy.Brain != null)
                {
                    enemy.Brain.Shift(offset);
                }
            }
        }

        /// <summary>The config from Resources, or one with the defaults while the asset does not exist.</summary>
        public static EnemyConfig LoadConfig()
        {
            var config = Resources.Load<EnemyConfig>(EnemyConfig.ResourcePath);
            if (config != null)
            {
                return config;
            }

            if (s_defaults == null)
            {
                s_defaults = ScriptableObject.CreateInstance<EnemyConfig>();
                s_defaults.name = "EnemyConfig (defaults)";
                s_defaults.hideFlags = HideFlags.DontSave;
            }

            return s_defaults;
        }

        /// <summary>
        /// Indices of <paramref name="count"/> spawn points out of <paramref name="available"/>, spread
        /// evenly from the first (nearest) to the last (farthest).
        /// </summary>
        public static List<int> SpreadIndices(int count, int available)
        {
            var indices = new List<int>();
            count = Mathf.Min(count, available);
            for (int i = 0; i < count; i++)
            {
                indices.Add(count == 1 ? 0 : Mathf.RoundToInt(i * (available - 1f) / (count - 1f)));
            }

            return indices;
        }

        private static void OnWorldReady(IWorld world)
        {
            if (RunMode.IsWalk || !GameScenes.IsLabyrinthActive)
            {
                return;
            }

            DespawnAll();
            s_director = new GameObject("Tension Director").AddComponent<TensionDirector>();
        }

        private static TensionDirector s_director;
        private static readonly Plane[] Frustum = new Plane[6];
        private static readonly List<(long id, EnemyCharacter enemy)> Residents = new();
        private static readonly LostPopulation Population = new();

        private static void Refresh()
        {
            IWorld world = WorldEvents.Current;
            if (RunMode.IsWalk || world == null || !GameScenes.IsLabyrinthActive)
            {
                return;
            }

            // Nearby spawn spots disappear from the list even while their occupants are fighting.
            for (int i = Residents.Count - 1; i >= 0; i--)
            {
                var (id, enemy) = Residents[i];
                if (enemy != null && NavMesh.SamplePosition(enemy.transform.position,
                    out _, 1.5f, NavMesh.AllAreas))
                {
                    continue;
                }

                Population.Release(id);
                Residents.RemoveAt(i);
                if (enemy != null)
                {
                    Object.Destroy(enemy.gameObject);
                }
            }

            if (s_director != null)
            {
                s_director.RequestReinforcements();
            }
        }

        internal static void Reinforce(Camera camera, int pressure)
        {
            IWorld world = WorldEvents.Current;
            if (world == null)
            {
                return;
            }

            int alive = 0;
            int total = 0;
            foreach (EnemyCharacter enemy in EnemyCharacter.All)
            {
                if (enemy != null && !enemy.IsDead)
                {
                    total++;
                    if (enemy.Faction == EnemyFaction.Lost)
                    {
                        alive++;
                    }
                }
            }

            EnemyConfig config = LoadConfig();
            int target = LostPopulation.Target(config.Count, Mathf.Max(0, world.RegionDepth) + pressure - 1);
            if (alive >= target || total >= MaxEnemies)
            {
                return;
            }

            GeometryUtility.CalculateFrustumPlanes(camera, Frustum);
            for (int i = 0; i < world.EnemySpots.Count && alive < target && total < MaxEnemies; i++)
            {
                WorldSpot spot = world.EnemySpots[i];
                // The list may be older than the current camera pose.
                if ((spot.Position - camera.transform.position).sqrMagnitude < 30f * 30f ||
                    InView(Frustum, spot.Position) ||
                    !NavMesh.SamplePosition(spot.Position, out _, 0.5f, NavMesh.AllAreas) ||
                    HunterBootstrap.IsNearLivingHunter(spot.Position, HunterCamps.LostKeepAway))
                {
                    continue;
                }

                if (!TryReserveSlots(1))
                {
                    return;
                }

                if (!Population.TryReserve(spot.Id))
                {
                    ReleaseReservedSlots(1);
                    continue;
                }

                int seed = world.Seed ^ spot.Id.GetHashCode();
                var facing = Quaternion.Euler(0f, (uint)seed % 360, 0f);
                EnemyCharacter enemy = EnemyCharacter.Spawn(config, spot.Position, facing, seed);
                ConsumeReservedSlot();
                enemy.Health.Initialize(config.MaxHealth * LostPopulation.Strength(world.RegionDepth));
                enemy.Health.Died += _ => Population.Kill(spot.Id);
                Residents.Add((spot.Id, enemy));
                alive++;
                total++;
            }
        }

        public static bool InView(Plane[] planes, Vector3 feet) =>
            GeometryUtility.TestPlanesAABB(planes, new Bounds(feet + Vector3.up, new Vector3(2f, 2.4f, 2f)));

        private static void OnWorldUnloaded() => DespawnAll();

        private static void DespawnAll()
        {
            if (s_director != null)
            {
                s_director.enabled = false;
                Object.Destroy(s_director.gameObject);
                s_director = null;
            }

            foreach (var resident in Residents)
            {
                if (resident.enemy != null)
                {
                    Object.Destroy(resident.enemy.gameObject);
                }
            }
            Residents.Clear();
            Population.Clear();
            s_reservedSlots = 0;
        }

        // Statics survive between Play sessions when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Residents.Clear();
            Population.Forget();
            s_reservedSlots = 0;
            s_director = null;
            s_defaults = null;
        }

        public static void CopyKilled(List<long> into) => Population.CopyKilled(into);

        // Hunting pairs take their spots from the same reservations, so the factions never share one.
        internal static bool ReserveSpot(long id) => Population.TryReserve(id);

        internal static void ReleaseSpot(long id) => Population.Release(id);

        internal static void KillSpot(long id) => Population.Kill(id);

        public static void RememberKilled(IReadOnlyList<long> ids) => Population.Remember(ids);

        public static void ForgetKilled() => Population.Forget();
    }
}
