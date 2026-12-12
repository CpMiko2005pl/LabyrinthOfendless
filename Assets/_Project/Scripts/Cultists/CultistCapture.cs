using System.Collections.Generic;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Items;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Runtime;
using LabyrinthOfEndless.Player;
using LabyrinthOfEndless.Weapons;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;

namespace LabyrinthOfEndless.Cultists
{
    /// <summary>
    /// Taken alive. A Cultist who reaches the player does not hurt them: the screen goes dark,
    /// the chasers walk back to their procession, and the player wakes in a dead end off the main
    /// route of the same region (<see cref="WakePlaces"/>), health as it was, but with the
    /// flashlight battery emptied and half of all rounds gone (<see cref="CultistRules.AmmoAfterCapture"/>).
    /// Never during an Ono episode, never in walk mode, at most once per
    /// <see cref="CultistRules.CaptureCooldown"/> seconds. Not a checkpoint: nothing is saved.
    /// </summary>
    public sealed class CultistCapture : MonoBehaviour
    {
        private const float FadeOut = 0.7f;
        private const float Dark = 2.4f;
        private const float FadeIn = 1.8f;
        private const int SortingOrder = 40; // over the HUD and the announcements (30), under the pause menu (50)

        private static readonly List<Vector2Int> s_nodes = new List<Vector2Int>();
        private static CultistCapture s_host;
        private static float s_last = float.NegativeInfinity;

        private Image _black;
        private float _time;
        private int _phase; // 0 idle, 1 fading out, 2 dark, 3 fading in
        private Vector3 _takenAt;
        private Vector3 _wakeAt;
        private Quaternion _wakeFacing;

        /// <summary>True from the moment the screen starts to darken until it has cleared.</summary>
        public static bool IsBusy => s_host != null && s_host._phase != 0;

        /// <summary>When the player was last taken (Time.time), or negative infinity.</summary>
        public static float LastCapture => s_last;

        /// <summary>True when a Cultist who reached the player now would take them.</summary>
        public static bool Allowed
        {
            get
            {
                PlayerCharacter player = PlayerCharacter.Instance;
                return !IsBusy && CultistRules.CanCapture(Time.time, s_last, Dread.EpisodeActive, RunMode.IsWalk,
                    player != null && !player.Health.IsDead);
            }
        }

        /// <summary>Takes the player if the rules allow and a wake place exists. False otherwise.</summary>
        public static bool TryBegin(Vector3 captor)
        {
            PlayerCharacter player = PlayerCharacter.Instance;
            MazeWorld world = MazeWorld.Instance;
            if (!Allowed || world == null || world.Region == null)
            {
                return false;
            }

            if (!TryFindWakePlace(world.Region, player.transform.position, out Vector3 wake, out Quaternion facing))
            {
                return false;
            }

            if (s_host == null)
            {
                s_host = new GameObject("Cultist Capture").AddComponent<CultistCapture>();
            }

            s_last = Time.time;
            s_host.Begin(player.transform.position, wake, facing);
            return true;
        }

        /// <summary>The best wake place in <paramref name="region"/> for a player taken at <paramref name="takenAt"/> (scene).</summary>
        public static bool TryFindWakePlace(RegionData region, Vector3 takenAt, out Vector3 wake, out Quaternion facing)
        {
            WakePlaces.Rank(region, region.WorldToRegion(takenAt), s_nodes);
            for (int i = 0; i < s_nodes.Count; i++)
            {
                Vector2Int node = s_nodes[i];
                Vector3 centre = region.RegionToWorld(region.GetNodeCenter(node));
                if (!NavMesh.SamplePosition(centre, out NavMeshHit hit, 1.2f, NavMesh.AllAreas)
                    || WorldWater.DepthAt(hit.position) > WakePlaces.MaxWaterDepth
                    || Physics.CheckCapsule(hit.position + Vector3.up * 0.45f, hit.position + Vector3.up * 1.5f, 0.3f,
                        GameLayers.WorldMask & ~GameLayers.GroundMask, QueryTriggerInteraction.Ignore))
                {
                    continue;
                }

                wake = hit.position;
                facing = Quaternion.LookRotation(WakePlaces.WayOut(region, node));
                return true;
            }

            wake = default;
            facing = Quaternion.identity;
            return false;
        }

        private void Awake()
        {
            var canvasObject = new GameObject("Capture Fade");
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;
            var imageObject = new GameObject("Black");
            imageObject.transform.SetParent(canvasObject.transform, false);
            _black = imageObject.AddComponent<Image>();
            _black.color = new Color(0f, 0f, 0f, 0f);
            _black.raycastTarget = false;
            RectTransform rect = _black.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            WorldEvents.OriginShifted += OnOriginShifted;
        }

        private void OnDestroy()
        {
            WorldEvents.OriginShifted -= OnOriginShifted;
            if (s_host == this)
            {
                s_host = null;
            }
        }

        private void OnOriginShifted(Vector3 offset)
        {
            _takenAt += offset;
            _wakeAt += offset;
        }

        private void Begin(Vector3 takenAt, Vector3 wake, Quaternion facing)
        {
            _takenAt = takenAt;
            _wakeAt = wake;
            _wakeFacing = facing;
            _phase = 1;
            _time = 0f;
            PlayerCharacter player = PlayerCharacter.Instance;
            if (player != null)
            {
                player.ControlEnabled = false;
            }
        }

        private void Update()
        {
            if (_phase == 0)
            {
                return;
            }

            PlayerCharacter player = PlayerCharacter.Instance;
            if (player == null || player.Health.IsDead)
            {
                // Killed by something else in the dark: the death screen takes over.
                _phase = 0;
                _black.color = new Color(0f, 0f, 0f, 0f);
                return;
            }

            _time += Time.deltaTime;
            switch (_phase)
            {
                case 1:
                    SetAlpha(_time / FadeOut);
                    if (_time >= FadeOut)
                    {
                        Take(player);
                        _phase = 2;
                        _time = 0f;
                    }

                    break;
                case 2:
                    SetAlpha(1f);
                    if (_time >= Dark)
                    {
                        _phase = 3;
                        _time = 0f;
                        player.ControlEnabled = true;
                        Announcements.Post("Ocknąłeś się", "Wyznawcy zabrali światło i połowę naboi.");
                        CultistEvents.RaisePlayerWoke(_wakeAt);
                    }

                    break;
                case 3:
                    SetAlpha(1f - _time / FadeIn);
                    if (_time >= FadeIn)
                    {
                        SetAlpha(0f);
                        _phase = 0;
                    }

                    break;
            }
        }

        // In the dark: the chasers go back, the player is carried off and pays.
        private void Take(PlayerCharacter player)
        {
            IReadOnlyList<CultistProcession> processions = CultistProcession.All;
            for (int i = 0; i < processions.Count; i++)
            {
                processions[i].CallBack();
            }

            player.PlaceAt(_wakeAt, _wakeFacing);

            if (player.TryGetComponent(out PlayerSupplies supplies) && supplies.Bag != null)
            {
                supplies.Bag.Lamp.Restore(0, false);
            }

            PistolAmmo ammo = PistolController.Instance != null ? PistolController.Instance.Ammo : null;
            if (ammo != null)
            {
                CultistRules.AmmoAfterCapture(ammo.Loaded, ammo.Reserve, out int loaded, out int reserve);
                ammo.Restore(loaded, reserve);
            }

            CultistEvents.RaisePlayerTaken(_takenAt, _wakeAt);
        }

        /// <summary>
        /// The Cultists let the player be for <paramref name="seconds"/>, as if just taken: for look
        /// checks and scripted scenes.
        /// </summary>
        public static void Hold(float seconds)
        {
            s_last = Time.time - CultistRules.CaptureCooldown + Mathf.Max(0f, seconds);
        }

        /// <summary>A new run (a new world) starts with no cooldown and a clear screen.</summary>
        internal static void ResetForRun()
        {
            s_last = float.NegativeInfinity;
            if (s_host != null)
            {
                s_host._phase = 0;
                s_host.SetAlpha(0f);
            }
        }

        private void SetAlpha(float alpha)
        {
            _black.color = new Color(0f, 0f, 0f, Mathf.Clamp01(alpha));
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_host = null;
            s_last = float.NegativeInfinity;
            s_nodes.Clear();
        }
    }
}
