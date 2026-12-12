using System.Collections.Generic;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Enemies;
using LabyrinthOfEndless.Hideouts;
using LabyrinthOfEndless.Maze.Decoration;
using LabyrinthOfEndless.Player;
using UnityEngine;

namespace LabyrinthOfEndless.Sanity
{
    /// <summary>
    /// Gathers what the player is exposed to from the world's public hooks: the dark and the light
    /// (flashlight, flares, burning fires), Ono's dread, bodies in sight and hideout rooms. Reads
    /// only; allocates nothing per frame once warm.
    /// </summary>
    public sealed class SanitySenses
    {
        /// <summary>A fire warms the mind out to this distance, metres.</summary>
        public const float FireWarmthRadius = 6f;

        /// <summary>A fire lights the player out to this distance, metres (its light reaches about 11 m).</summary>
        public const float FireLightRadius = 9f;

        /// <summary>A body weighs on the mind when seen closer than this, metres.</summary>
        public const float CorpseRange = 14f;

        private const string BeamName = "Flashlight";
        private const float BeamSearchSeconds = 1f;
        private const float CorpseCheckSeconds = 0.25f;
        private const float CorpseChest = 0.4f;
        private const int SightMask = GameLayers.SightBlockingMask;

        private readonly HashSet<int> _seenBodies = new HashSet<int>();
        private Light _beam;
        private Camera _beamCamera;
        private float _beamSearch;
        private float _corpseCheck;
        private float _corpse;
        private int _newBodies;

        /// <summary>Bodies seen for the first time since the last call; the director turns them into a shock.</summary>
        public int TakeNewBodies()
        {
            int count = _newBodies;
            _newBodies = 0;
            return count;
        }

        /// <summary>True while the flashlight shines.</summary>
        public bool FlashlightOn { get; private set; }

        /// <summary>What the player is exposed to this frame.</summary>
        public SanityInputs Sense(PlayerCharacter player, IWorld world, float deltaTime)
        {
            Vector3 feet = player.transform.position;
            Camera camera = player.Camera;

            Light beam = FindBeam(camera, deltaTime);
            FlashlightOn = beam != null && beam.isActiveAndEnabled && beam.intensity > 0.05f;

            float nearestFire = NearestFire(feet);
            float fire = 1f - nearestFire / FireWarmthRadius;
            float fireLight = 1f - nearestFire / FireLightRadius;
            float light = Mathf.Max(FlashlightOn ? 1f : 0f, WorldFlares.LightAt(feet));
            light = Mathf.Max(light, Mathf.Clamp01(fireLight * 1.5f));

            _corpseCheck -= deltaTime;
            if (_corpseCheck <= 0f && camera != null)
            {
                _corpseCheck = CorpseCheckSeconds;
                _corpse = SenseBodies(camera);
            }

            bool inHideout = InHideout(world, feet, out bool barred);
            return new SanityInputs(Atmosphere.Darkness, light, Dread.Value, _corpse, Mathf.Clamp01(fire), inHideout, barred);
        }

        /// <summary>Forgets the bodies seen, for a new run.</summary>
        public void Clear()
        {
            _seenBodies.Clear();
            _corpse = 0f;
            _newBodies = 0;
        }

        private Light FindBeam(Camera camera, float deltaTime)
        {
            if (camera == null)
            {
                return null;
            }

            if (_beam != null && _beamCamera == camera)
            {
                return _beam;
            }

            _beamSearch -= deltaTime;
            if (_beamSearch > 0f && _beamCamera == camera)
            {
                return null;
            }

            _beamSearch = BeamSearchSeconds;
            _beamCamera = camera;
            Transform found = camera.transform.Find(BeamName);
            _beam = found != null ? found.GetComponent<Light>() : null;
            return _beam;
        }

        private static float NearestFire(Vector3 feet)
        {
            IReadOnlyList<Vector3> fires = WorldProps.LitFires;
            float best = float.PositiveInfinity;
            for (int i = 0; i < fires.Count; i++)
            {
                Vector3 to = fires[i] - feet;
                to.y = 0f;
                best = Mathf.Min(best, to.sqrMagnitude);
            }

            return Mathf.Sqrt(best);
        }

        private float SenseBodies(Camera camera)
        {
            IReadOnlyList<EnemyCharacter> enemies = EnemyCharacter.All;
            Vector3 eye = camera.transform.position;
            float worst = 0f;
            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyCharacter enemy = enemies[i];
                if (enemy == null || !enemy.IsDead)
                {
                    continue;
                }

                Vector3 chest = enemy.transform.position + Vector3.up * CorpseChest;
                float distance = Vector3.Distance(eye, chest);
                if (distance > CorpseRange || !InSight(camera, eye, chest))
                {
                    continue;
                }

                worst = Mathf.Max(worst, 1f - distance / CorpseRange);
                if (_seenBodies.Add(enemy.GetInstanceID()))
                {
                    _newBodies++;
                }
            }

            return worst;
        }

        private static bool InSight(Camera camera, Vector3 eye, Vector3 point)
        {
            Vector3 viewport = camera.WorldToViewportPoint(point);
            if (viewport.z <= 0f || viewport.x < 0f || viewport.x > 1f || viewport.y < 0f || viewport.y > 1f)
            {
                return false;
            }

            return !Physics.Linecast(eye, point, SightMask, QueryTriggerInteraction.Ignore);
        }

        private static bool InHideout(IWorld world, Vector3 feet, out bool barred)
        {
            barred = false;
            if (world == null)
            {
                return false;
            }

            IReadOnlyList<WorldHideout> hideouts = world.Hideouts;
            for (int i = 0; i < hideouts.Count; i++)
            {
                WorldHideout hideout = hideouts[i];
                if (!HideoutRestRules.IsInside(hideout.DoorPosition, hideout.DoorOutward, feet))
                {
                    continue;
                }

                IReadOnlyList<HideoutDoor> doors = HideoutDoor.All;
                for (int d = 0; d < doors.Count; d++)
                {
                    HideoutDoor door = doors[d];
                    if (door != null && door.HideoutId == hideout.Spot.Id)
                    {
                        barred = door.State == HideoutDoorState.Barred;
                        break;
                    }
                }

                return true;
            }

            return false;
        }
    }
}
