using System.Collections.Generic;
using LabyrinthOfEndless.Core;
using UnityEngine;

namespace LabyrinthOfEndless.Enemies
{
    /// <summary>
    /// The dead stay where they fell (DESIGN 14.1 "Bodies leave a mark"). A killed enemy lies in its
    /// region for the rest of the run and goes with it when the region is let go (the
    /// bootstraps destroy it then); at most <see cref="MaxBodies"/> lie at once. Over a fresh body
    /// ravens circle after about a minute, seen over the walls: the one raven system of the game
    /// (Scripts/Wildlife) is asked through <see cref="Ravens.GatherOver"/>. A body draws the Lost from
    /// <see cref="LostDrawRadius"/> m, and hunters who come upon one of their own search round it.
    /// The pose is frozen once the fall is over, so a body costs no animation.
    /// </summary>
    public sealed class EnemyCorpses : MonoBehaviour
    {
        public const int MaxBodies = 24;

        /// <summary>Ravens come this long after the death, seconds.</summary>
        public const float CrowsAfter = 60f;

        /// <summary>A body stops being fresh and the ravens go after this long, seconds.</summary>
        public const float FreshFor = 600f;

        /// <summary>The Lost this close come to look at a body, metres.</summary>
        public const float LostDrawRadius = 60f;

        /// <summary>A hunter sees a dead ally this far off, with a clear view, metres.</summary>
        public const float HunterSightOfBody = 14f;

        /// <summary>A hunter this close finds a dead ally even without a view of it, metres.</summary>
        public const float HunterTouch = 3f;

        // The fall animation is over by then; the pose is kept and the animator switched off.
        private const float FreezeAfter = 6f;
        private const float CheckInterval = 1f;

        private sealed class Body
        {
            public EnemyCharacter Enemy;
            public int Id;
            public float DiedAt;
            public EnemyFaction Faction;
            public bool RavensCalled;
            public bool Frozen;
            public readonly HashSet<int> Drawn = new HashSet<int>();
        }

        private static readonly List<Body> s_bodies = new List<Body>();
        private static readonly List<float> s_diedAt = new List<float>();
        private static readonly List<bool> s_seen = new List<bool>();
        private static readonly Plane[] s_frustum = new Plane[6];
        private static EnemyCorpses s_host;

        private float _timer;

        /// <summary>Bodies lying in the world right now.</summary>
        public static int Count => s_bodies.Count;

        /// <summary>Bodies the ravens have been called to right now.</summary>
        public static int Flocks
        {
            get
            {
                int count = 0;
                for (int i = 0; i < s_bodies.Count; i++)
                {
                    if (s_bodies[i].RavensCalled) count++;
                }

                return count;
            }
        }

        /// <summary>Key of a body's gathering in <see cref="Ravens"/>, apart from every other caller's.</summary>
        public static long GatherKey(int bodyId) => 0x7AA0_0000_0000L | (uint)bodyId;

        /// <summary>
        /// Which body goes when there are too many: the oldest the player cannot see, or the
        /// oldest of all when every one is in view. -1 for an empty list.
        /// </summary>
        public static int PickToRemove(IReadOnlyList<float> diedAt, IReadOnlyList<bool> inView)
        {
            int oldestHidden = -1;
            int oldest = -1;
            for (int i = 0; i < diedAt.Count; i++)
            {
                if (oldest < 0 || diedAt[i] < diedAt[oldest]) oldest = i;
                if (!inView[i] && (oldestHidden < 0 || diedAt[i] < diedAt[oldestHidden])) oldestHidden = i;
            }

            return oldestHidden >= 0 ? oldestHidden : oldest;
        }

        /// <summary>Whether a body <paramref name="age"/> seconds old should have ravens over it.</summary>
        public static bool WantsCrows(float age) => age >= CrowsDelay && age < FreshFor;

        /// <summary>How long after a death the ravens come, seconds; <see cref="CrowsAfter"/> unless a trial shortens it.</summary>
        public static float CrowsDelay { get; set; } = CrowsAfter;

        /// <summary>Whether a hunter at <paramref name="hunter"/> notices a dead ally at <paramref name="body"/>.</summary>
        public static bool HunterNotices(Vector3 hunter, Vector3 body, bool clearView)
        {
            float distance = Vector3.Distance(hunter, body);
            return distance <= HunterTouch || (clearView && distance <= HunterSightOfBody);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Register()
        {
            EnemyCharacter.Spawned -= OnSpawned;
            EnemyCharacter.Spawned += OnSpawned;
        }

        // Statics survive between Play sessions when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_bodies.Clear();
            s_host = null;
            CrowsDelay = CrowsAfter;
        }

        private static void OnSpawned(EnemyCharacter enemy)
        {
            enemy.Health.Died += _ => OnDied(enemy);
        }

        private static void OnDied(EnemyCharacter enemy)
        {
            if (enemy == null)
            {
                return;
            }

            if (s_host == null)
            {
                s_host = new GameObject("Corpses").AddComponent<EnemyCorpses>();
            }

            s_bodies.Add(new Body { Enemy = enemy, Id = enemy.GetInstanceID(), DiedAt = Time.time, Faction = enemy.Faction });
            // Its own kind start from it at once, not only at the next check.
            s_bodies[s_bodies.Count - 1].Drawn.Add(enemy.GetInstanceID());
            Trim();
        }

        private static void Trim()
        {
            if (s_bodies.Count <= MaxBodies)
            {
                return;
            }

            Camera camera = Camera.main;
            if (camera != null)
            {
                GeometryUtility.CalculateFrustumPlanes(camera, s_frustum);
            }

            while (s_bodies.Count > MaxBodies)
            {
                s_diedAt.Clear();
                s_seen.Clear();
                for (int i = 0; i < s_bodies.Count; i++)
                {
                    EnemyCharacter enemy = s_bodies[i].Enemy;
                    s_diedAt.Add(s_bodies[i].DiedAt);
                    s_seen.Add(camera != null && enemy != null && EnemyBootstrap.InView(s_frustum, enemy.transform.position));
                }

                int index = PickToRemove(s_diedAt, s_seen);
                Remove(index, true);
            }
        }

        private static void Remove(int index, bool destroyBody)
        {
            Body body = s_bodies[index];
            s_bodies.RemoveAt(index);
            if (body.RavensCalled)
            {
                Ravens.Disperse(GatherKey(body.Id));
            }

            if (destroyBody && body.Enemy != null)
            {
                Destroy(body.Enemy.gameObject);
            }
        }

        private void Update()
        {
            _timer -= Time.deltaTime;
            if (_timer > 0f)
            {
                return;
            }

            _timer = CheckInterval;
            float now = Time.time;
            for (int i = s_bodies.Count - 1; i >= 0; i--)
            {
                Body body = s_bodies[i];
                if (body.Enemy == null)
                {
                    // Its region was let go and the body with it.
                    Remove(i, false);
                    continue;
                }

                float age = now - body.DiedAt;
                if (!body.Frozen && age >= FreezeAfter)
                {
                    body.Frozen = true;
                    if (body.Enemy.Animator != null)
                    {
                        body.Enemy.Animator.enabled = false;
                    }
                }

                bool wantsCrows = WantsCrows(age);
                if (wantsCrows != body.RavensCalled)
                {
                    body.RavensCalled = wantsCrows;
                    if (wantsCrows)
                    {
                        // The gathering place follows origin shifts by itself, as the body does.
                        Ravens.GatherOver(GatherKey(body.Id), body.Enemy.transform.position);
                    }
                    else
                    {
                        Ravens.Disperse(GatherKey(body.Id));
                    }
                }

                StirTheLiving(body, age < FreshFor);
            }
        }

        // The Lost come to look at a body once each; a hunter who finds one of its own searches round it.
        private static void StirTheLiving(Body body, bool fresh)
        {
            Vector3 position = body.Enemy.transform.position;
            IReadOnlyList<EnemyCharacter> all = EnemyCharacter.All;
            for (int i = 0; i < all.Count; i++)
            {
                EnemyCharacter living = all[i];
                if (living == null || living.IsDead || living.Brain == null || living.Brain.Machine == null
                    || living.Brain.Machine.IsAlerted || body.Drawn.Contains(living.GetInstanceID()))
                {
                    continue;
                }

                Vector3 at = living.transform.position;
                if (living.Faction == EnemyFaction.Lost)
                {
                    // Only a fresh body draws them; an old battlefield is no lasting magnet.
                    if (fresh && (at - position).sqrMagnitude <= LostDrawRadius * LostDrawRadius)
                    {
                        body.Drawn.Add(living.GetInstanceID());
                        living.Brain.AlertTo(position);
                    }
                }
                else if (living.Faction == EnemyFaction.Hunter && body.Faction == EnemyFaction.Hunter && (at - position).sqrMagnitude <= HunterSightOfBody * HunterSightOfBody)
                {
                    Vector3 eye = at + Vector3.up * living.Config.EyeHeight;
                    bool clearView = !Physics.Linecast(eye, position + Vector3.up * 0.4f, GameLayers.WallMask, QueryTriggerInteraction.Ignore);
                    if (HunterNotices(at, position, clearView))
                    {
                        body.Drawn.Add(living.GetInstanceID());
                        living.Brain.SearchAround(position);
                    }
                }
            }
        }

        private void OnDestroy()
        {
            if (s_host == this)
            {
                s_host = null;
                for (int i = 0; i < s_bodies.Count; i++)
                {
                    if (s_bodies[i].RavensCalled) Ravens.Disperse(GatherKey(s_bodies[i].Id));
                }

                s_bodies.Clear();
            }
        }
    }
}
