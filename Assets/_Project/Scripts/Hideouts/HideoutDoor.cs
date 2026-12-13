using System.Collections.Generic;
using LabyrinthOfEndless.Combat;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Enemies;
using LabyrinthOfEndless.Player;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace LabyrinthOfEndless.Hideouts
{
    /// <summary>
    /// A hideout door. A short E opens and closes it. Holding E bars it, or lifts the bar.
    /// Closed, it stops the player but enemies push it open; barred, it cuts the NavMesh, so
    /// enemies cannot walk through, and Lost humans who reach it bang on it and make noise.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HideoutDoor : MonoBehaviour
    {
        private const float UseRange = 2.4f;
        private const float SwingSpeed = 4f;
        private const float PushRange = 1.4f;
        private const float EnemyCheckGap = 0.25f;

        // The world's NavMesh does not pass a 1.3 m opening for 0.5 m agents, so a link carries
        // enemies through the doorway while the door is not barred.
        private const float LinkReach = 1.25f;
        private const float LinkWidth = 0.4f;
        private const float PoundRange = 1.7f;
        private const float PoundGap = 0.85f;
        private const float PoundRadius = 14f;

        private static readonly List<HideoutDoor> s_all = new List<HideoutDoor>();

        private Transform _panel;
        private Transform _hinge;
        private Transform _bar;
        private BoxCollider _block;
        private NavMeshObstacle _obstacle;
        private NavMeshLink _link;
        private float _width = 1.3f;
        private float _height = 2.4f;
        private AudioSource _audio;
        private AudioClip _openClip;
        private AudioClip _closeClip;
        private AudioClip _barClip;
        private AudioClip _bangClip;
        private float _swing;
        private float _held;
        private bool _pressing;
        private float _poundTimer;
        private float _enemyTimer;

        public HideoutDoorState State { get; private set; } = HideoutDoorState.Closed;

        public long HideoutId { get; set; }

        public static IReadOnlyList<HideoutDoor> All => s_all;

        /// <summary>True while the player is looking at this door, so a hold lifts the bar instead of resting.</summary>
        public bool PlayerIsLooking { get; private set; }

        /// <summary>
        /// Hangs a door in an opening. <paramref name="position"/> is the floor in the middle of the
        /// opening, halfway through the wall; <paramref name="rotation"/> faces out of the room.
        /// </summary>
        public static HideoutDoor Create(Vector3 position, Quaternion rotation, long hideoutId, float width, float height)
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
            door.Bind(width, height);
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
                _obstacle.enabled = HideoutLatch.CutsNavMesh(state);
            }

            if (_link != null)
            {
                _link.enabled = !HideoutLatch.CutsNavMesh(state);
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

        private void Bind(float width, float height)
        {
            _width = width;
            _height = height;
            _panel = FindNamed("Door");
            _bar = FindNamed("Bar");
            if (_panel == null)
            {
                _panel = transform;
            }
            else
            {
                HangOnHinge(width, height);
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
            _link = gameObject.AddComponent<NavMeshLink>();
            _link.startPoint = new Vector3(0f, 0f, LinkReach);
            _link.endPoint = new Vector3(0f, 0f, -LinkReach);
            _link.width = LinkWidth;
            _link.bidirectional = true;
            _link.autoUpdate = true;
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

        // The model's pivot is its hinge; a separate hinge node on the right jamb carries the leaf
        // and the bar, stretched to the opening, so the leaf turns about the jamb edge.
        private void HangOnHinge(float width, float height)
        {
            var filter = _panel.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null)
            {
                return;
            }

            Bounds leaf = filter.sharedMesh.bounds;
            if (leaf.center.x > 0f)
            {
                Debug.LogWarning("[Hideouts] The door leaf extends toward +X; it is expected toward -X from the hinge.");
            }

            _hinge = new GameObject("Hinge").transform;
            _hinge.SetParent(transform, false);
            _hinge.localPosition = HideoutDoorFit.HingeLocal(width);
            _hinge.localRotation = Quaternion.identity;
            HideoutDoorFit.FitLeaf(width, height, leaf, out Vector3 position, out Vector3 scale);
            Place(_panel, position, scale);
            if (_bar != null)
            {
                Place(_bar, position, scale);
            }
        }

        private void Place(Transform part, Vector3 position, Vector3 scale)
        {
            part.SetParent(_hinge, false);
            part.localPosition = position;
            part.localRotation = Quaternion.identity;
            part.localScale = scale;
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
            if (_hinge != null)
            {
                _hinge.localRotation = HideoutDoorFit.Swing(_swing);
            }

            ReadUse();
            _enemyTimer -= Time.deltaTime;
            if (_enemyTimer <= 0f)
            {
                _enemyTimer = EnemyCheckGap;
                PushOpen();
            }

            Pound();
        }

        // Enemies walk through a closed (unbarred) door; it swings open in front of them.
        private void PushOpen()
        {
            if (State != HideoutDoorState.Closed)
            {
                return;
            }

            Vector3 leaf = transform.position + transform.forward * HideoutDoorFit.LeafDepth;
            IReadOnlyList<EnemyCharacter> enemies = EnemyCharacter.All;
            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyCharacter enemy = enemies[i];
                if (enemy != null && !enemy.IsDead && (enemy.transform.position - leaf).sqrMagnitude < PushRange * PushRange)
                {
                    Apply(HideoutDoorState.Open);
                    HideoutPlaces.Report(this, -1);
                    return;
                }
            }
        }

        private void ReadUse()
        {
            PlayerCharacter player = PlayerCharacter.Instance;
            // Paused, reading a note or the journal (E closes them), or dead: E is not for the door.
            PlayerIsLooking = HideoutInput.Allowed(player) && LookingAt(player);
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
                    HideoutPlaces.Report(this, player != null ? player.PlayerId : 0);
                }
            }
            else if (InteractKey.WasReleased)
            {
                _pressing = false;
                Apply(HideoutLatch.Tap(State));
                HideoutPlaces.Report(this, player != null ? player.PlayerId : 0);
            }
        }

        // The leaf itself, or (open, it lies along the jamb) the doorway in front of the player.
        private bool LookingAt(PlayerCharacter player)
        {
            Transform eye = player.Camera.transform;
            bool hitSomething = Physics.Raycast(eye.position, eye.forward, out RaycastHit hit, UseRange,
                GameLayers.WallMask | GameLayers.InteractableMask, QueryTriggerInteraction.Collide);
            if (hitSomething && hit.transform != null && (hit.transform == transform || hit.transform.IsChildOf(transform)))
            {
                return true;
            }

            Vector3 origin = transform.InverseTransformPoint(eye.position);
            Vector3 direction = transform.InverseTransformDirection(eye.forward);
            return HideoutDoorFit.AimsAtOpening(origin, direction, _width, _height, UseRange, out float distance)
                && (!hitSomething || hit.distance >= distance);
        }

        private void Pound()
        {
            if (!HideoutLatch.CutsNavMesh(State))
            {
                return;
            }

            _poundTimer -= Time.deltaTime;
            if (_poundTimer > 0f)
            {
                return;
            }

            Vector3 face = transform.position + transform.forward * (HideoutDoorFit.LeafDepth + 0.6f);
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
