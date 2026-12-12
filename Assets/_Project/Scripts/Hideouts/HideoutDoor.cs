using System.Collections.Generic;
using LabyrinthOfEndless.Combat;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Enemies;
using LabyrinthOfEndless.Player;
using UnityEngine;
using UnityEngine.AI;

namespace LabyrinthOfEndless.Hideouts
{
    /// <summary>
    /// A hideout door. A short E opens and closes it. Holding E bars it, or lifts the bar.
    /// While it blocks the way it cuts the NavMesh, so enemies cannot walk through.
    /// Lost humans who reach it bang on it and make noise.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HideoutDoor : MonoBehaviour
    {
        private const float UseRange = 2.4f;
        private const float SwingDegrees = 100f;
        private const float SwingSpeed = 4f;
        private const float PoundRange = 1.7f;
        private const float PoundGap = 0.85f;
        private const float PoundRadius = 14f;

        private static readonly List<HideoutDoor> s_all = new List<HideoutDoor>();

        private Transform _panel;
        private Transform _bar;
        private BoxCollider _block;
        private NavMeshObstacle _obstacle;
        private AudioSource _audio;
        private AudioClip _openClip;
        private AudioClip _closeClip;
        private AudioClip _barClip;
        private AudioClip _bangClip;
        private float _swing;
        private float _held;
        private bool _pressing;
        private float _poundTimer;

        public HideoutDoorState State { get; private set; } = HideoutDoorState.Closed;

        public long HideoutId { get; set; }

        public static IReadOnlyList<HideoutDoor> All => s_all;

        /// <summary>True while the player is looking at this door, so a hold lifts the bar instead of resting.</summary>
        public bool PlayerIsLooking { get; private set; }

        public static HideoutDoor Create(Vector3 position, Quaternion rotation, long hideoutId)
        {
            GameObject prefab = Resources.Load<GameObject>("Hideouts/HideoutDoor");
            GameObject root = prefab != null ? Object.Instantiate(prefab) : new GameObject("HideoutDoor");
            root.name = "HideoutDoor";
            var door = root.GetComponent<HideoutDoor>();
            if (door == null)
            {
                door = root.AddComponent<HideoutDoor>();
            }

            door.HideoutId = hideoutId;
            root.transform.SetPositionAndRotation(position, rotation);
            door.Bind();
            return door;
        }

        public void Apply(HideoutDoorState state)
        {
            HideoutDoorState previous = State;
            State = state;
            if (_bar != null)
            {
                _bar.gameObject.SetActive(state == HideoutDoorState.Barred);
            }

            bool blocks = HideoutLatch.BlocksPassage(state);
            if (_block != null)
            {
                _block.enabled = true;
                _block.isTrigger = !blocks;
            }

            if (_obstacle != null)
            {
                _obstacle.enabled = blocks;
            }

            if (previous != state && _audio != null)
            {
                AudioClip clip = state == HideoutDoorState.Open ? _openClip
                    : state == HideoutDoorState.Barred ? _barClip
                    : _closeClip;
                if (clip != null)
                {
                    _audio.PlayOneShot(clip);
                }
            }
        }

        private void Bind()
        {
            _panel = FindNamed("Door");
            _bar = FindNamed("Bar");
            if (_panel == null)
            {
                _panel = transform;
            }

            _block = _panel.GetComponent<BoxCollider>();
            if (_block == null)
            {
                _block = _panel.gameObject.AddComponent<BoxCollider>();
            }

            SetLayer(_panel, GameLayers.Wall);
            _obstacle = _panel.GetComponent<NavMeshObstacle>();
            if (_obstacle == null)
            {
                _obstacle = _panel.gameObject.AddComponent<NavMeshObstacle>();
            }

            _obstacle.carving = true;
            _obstacle.carveOnlyStationary = true;
            _obstacle.shape = NavMeshObstacleShape.Box;
            FitBlockToPanel();
            _audio = GetComponent<AudioSource>();
            if (_audio == null)
            {
                _audio = gameObject.AddComponent<AudioSource>();
            }

            _audio.spatialBlend = 1f;
            _audio.maxDistance = 18f;
            _audio.playOnAwake = false;
            _openClip = Resources.Load<AudioClip>("Hideouts/door_open");
            _closeClip = Resources.Load<AudioClip>("Hideouts/door_close");
            _barClip = Resources.Load<AudioClip>("Hideouts/door_bar");
            _bangClip = Resources.Load<AudioClip>("Hideouts/door_bang");
            Apply(State);
        }

        private void FitBlockToPanel()
        {
            var renderers = _panel.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
            {
                return;
            }

            Bounds bounds = renderers[0].localBounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].localBounds);
            }

            _block.center = bounds.center;
            _block.size = bounds.size;
            _obstacle.center = _block.center;
            _obstacle.size = _block.size;
        }

        private void OnEnable()
        {
            s_all.Add(this);
            WorldEvents.OriginShifted += OnOriginShifted;
        }

        private void OnDisable()
        {
            s_all.Remove(this);
            WorldEvents.OriginShifted -= OnOriginShifted;
        }

        private void OnOriginShifted(Vector3 offset)
        {
            transform.position += offset;
        }

        private void Update()
        {
            float target = State == HideoutDoorState.Open ? 1f : 0f;
            _swing = Mathf.MoveTowards(_swing, target, SwingSpeed * Time.deltaTime);
            if (_panel != null && _panel != transform)
            {
                _panel.localRotation = Quaternion.Euler(0f, -SwingDegrees * _swing, 0f);
            }

            ReadUse();
            Pound();
        }

        private void ReadUse()
        {
            PlayerCharacter player = PlayerCharacter.Instance;
            PlayerIsLooking = player != null && player.ControlEnabled && !player.Health.IsDead && LookingAt(player);
            if (!PlayerIsLooking)
            {
                _pressing = false;
                _held = 0f;
                return;
            }

            if (InteractKey.WasPressed)
            {
                _pressing = true;
                _held = 0f;
            }

            if (!_pressing)
            {
                return;
            }

            if (InteractKey.IsPressed)
            {
                _held += Time.deltaTime;
                if (_held >= HideoutLatch.HoldSeconds)
                {
                    _pressing = false;
                    Apply(HideoutLatch.Hold(State));
                }
            }
            else if (InteractKey.WasReleased)
            {
                _pressing = false;
                Apply(HideoutLatch.Tap(State));
            }
        }

        private bool LookingAt(PlayerCharacter player)
        {
            Transform eye = player.Camera.transform;
            return Physics.Raycast(eye.position, eye.forward, out RaycastHit hit, UseRange, GameLayers.WallMask | GameLayers.InteractableMask, QueryTriggerInteraction.Collide)
                && hit.transform != null
                && (hit.transform == transform || hit.transform.IsChildOf(transform));
        }

        private void Pound()
        {
            if (!HideoutLatch.BlocksPassage(State))
            {
                return;
            }

            _poundTimer -= Time.deltaTime;
            if (_poundTimer > 0f)
            {
                return;
            }

            Vector3 face = transform.position + transform.forward * 0.8f;
            IReadOnlyList<EnemyCharacter> enemies = EnemyCharacter.All;
            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyCharacter enemy = enemies[i];
                if (enemy == null || enemy.IsDead || enemy.Faction != EnemyFaction.Lost || enemy.Brain == null)
                {
                    continue;
                }

                EnemyState state = enemy.Brain.State;
                if (state != EnemyState.Chase && state != EnemyState.Attack)
                {
                    continue;
                }

                if ((enemy.transform.position - face).sqrMagnitude > PoundRange * PoundRange)
                {
                    continue;
                }

                _poundTimer = PoundGap;
                Noise.Emit(face, PoundRadius, gameObject);
                if (_audio != null && _bangClip != null)
                {
                    _audio.PlayOneShot(_bangClip, 0.8f);
                }

                return;
            }
        }

        private Transform FindNamed(string name)
        {
            foreach (Transform child in GetComponentsInChildren<Transform>(true))
            {
                if (child.name == name)
                {
                    return child;
                }
            }

            return null;
        }

        private static void SetLayer(Transform root, int layer)
        {
            root.gameObject.layer = layer;
            for (int i = 0; i < root.childCount; i++)
            {
                SetLayer(root.GetChild(i), layer);
            }
        }
    }
}
