using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Enemies;
using LabyrinthOfEndless.Player;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace LabyrinthOfEndless.Captives
{
    /// <summary>
    /// One hunters' cage in the loaded world: bars and deck (Prop layer, carving the NavMesh), a
    /// door on its hinge, a padlock in the hasp with a trigger the player looks at, and the
    /// prisoner inside. When the lock gives, the door swings out, the padlock drops and the
    /// prisoner is let go (<see cref="Captive"/>).
    /// </summary>
    public sealed class CaptiveCage : MonoBehaviour
    {
        private const float DoorSwingSeconds = 1.1f;
        private const float ReleaseDelay = 0.55f;
        private const float CallDistance = 6.5f;
        private const float Gravity = 9.81f;
        private const float WallThickness = 0.06f;

        // Where the prisoner waits, in the cage's local space: huddled at the back, or at the
        // front bars with its hands on the middle band.
        private static readonly Vector3 CrouchedAt = new Vector3(0.18f, CaptiveCageShape.Deck, -0.28f);
        private static readonly Vector3 AtBarsAt = new Vector3(0.22f, CaptiveCageShape.Deck, 0.36f);

        // Where an old broken padlock lies when the region comes back.
        private static readonly Vector3 DroppedLock = new Vector3(-0.32f, 0.02f, 1.22f);

        private Transform _door;
        private Transform _padlock;
        private Captive _prisoner;
        private float _doorOpen;
        private bool _swinging;
        private bool _lockFalling;
        private Vector3 _lockVelocity;
        private Vector3 _lockSpin;
        private float _releaseIn = -1f;
        private bool _called;
        private float _shake;

        public CaptiveSite Site { get; private set; }

        public LockPick Lock { get; } = new LockPick();

        /// <summary>The trigger round the padlock and hasp the player aims at (Interactable layer).</summary>
        public Collider LockTrigger { get; private set; }

        /// <summary>Where the shackle hangs in the hasp, in the scene.</summary>
        public Vector3 LockPoint => transform.TransformPoint(CaptiveCageShape.Lock);

        /// <summary>The prisoner while it is still inside; null once let go or for an empty cage.</summary>
        public Captive Prisoner => _prisoner != null && _prisoner.State == CaptivePhase.Caged ? _prisoner : null;

        /// <summary>Called with the prisoner the moment it steps out, so the field can keep it after the cage goes.</summary>
        internal System.Action<Captive> Released { get; set; }

        /// <summary>
        /// Builds the cage at <paramref name="position"/> (on the floor) turned by
        /// <paramref name="rotation"/>; <paramref name="opened"/> for a cage broken earlier in the run.
        /// </summary>
        public static CaptiveCage Build(CaptiveSite site, Vector3 position, Quaternion rotation, CaptiveResources resources,
            EnemyConfig prisonerLooks, Transform parent, bool opened)
        {
            var root = new GameObject("Cage " + site.Region + " " + site.FireNode);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(position, rotation);
            var cage = root.AddComponent<CaptiveCage>();
            cage.Site = site;

            AddMesh(root, "Bars", resources.Cage, resources.CageMaterials);
            cage._door = new GameObject("Door").transform;
            cage._door.SetParent(root.transform, false);
            cage._door.localPosition = CaptiveCageShape.Hinge;
            AddMesh(cage._door.gameObject, null, resources.Door, new[] { resources.Iron });
            cage._padlock = new GameObject("Padlock").transform;
            cage._padlock.SetParent(root.transform, false);
            cage._padlock.localPosition = CaptiveCageShape.Lock;
            AddMesh(cage._padlock.gameObject, null, resources.Padlock, new[] { resources.Iron });

            cage.AddColliders();
            var obstacle = root.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.center = new Vector3(0f, CaptiveCageShape.HalfSize.y, 0f);
            obstacle.size = CaptiveCageShape.HalfSize * 2f;
            obstacle.carving = true;
            obstacle.carveOnlyStationary = true;

            if (opened)
            {
                cage.Lock.SetOpen();
                cage._doorOpen = 1f;
                cage.PoseDoor();
                cage._padlock.localPosition = DroppedLock;
                cage._padlock.localRotation = Quaternion.Euler(90f, 30f, 0f);
                cage.LockTrigger.enabled = false;
            }
            else if (prisonerLooks != null)
            {
                cage._prisoner = cage.SeatPrisoner(resources, prisonerLooks);
            }

            return cage;
        }

        /// <summary>The lock gave: the door swings out, the padlock drops, the prisoner comes out.</summary>
        public void BeginOpen()
        {
            _swinging = true;
            _lockFalling = true;
            var random = new System.Random(Site.Seed ^ 0x5A5A);
            // The padlock is wrenched off outward and a little sideways.
            _lockVelocity = transform.TransformDirection(new Vector3((float)random.NextDouble() - 0.5f, 1.1f, 1.4f));
            _lockSpin = new Vector3(420f, 160f, 260f) * (0.7f + 0.6f * (float)random.NextDouble());
            LockTrigger.enabled = false;
            _releaseIn = ReleaseDelay;
            CaptiveEvents.RaiseCageOpened(transform.TransformPoint(CaptiveCageShape.Hinge));
        }

        /// <summary>The world origin moved; a prisoner still inside is a child of the cage and moves along.</summary>
        public void Shift(Vector3 offset)
        {
            transform.position += offset;
        }

        private void Update()
        {
            float delta = Time.deltaTime;
            ShakeLock(delta);
            if (_swinging)
            {
                _doorOpen = Mathf.Min(1f, _doorOpen + delta / DoorSwingSeconds);
                PoseDoor();
                _swinging = _doorOpen < 1f;
            }

            if (_lockFalling)
            {
                DropLock(delta);
            }

            if (_releaseIn >= 0f)
            {
                _releaseIn -= delta;
                if (_releaseIn < 0f && _prisoner != null)
                {
                    Captive prisoner = _prisoner;
                    _prisoner = null;
                    prisoner.Release(transform.TransformPoint(CaptiveCageShape.DoorwayOutside));
                    Released?.Invoke(prisoner);
                }
            }

            CallOut();
        }

        // The prisoner at the bars calls once to the player who comes close.
        private void CallOut()
        {
            if (_called || _prisoner == null || _prisoner.State != CaptivePhase.Caged || Site.Pose != CaptivePose.AtBars)
            {
                return;
            }

            PlayerCharacter player = PlayerCharacter.Instance;
            if (player == null || (player.transform.position - transform.position).sqrMagnitude > CallDistance * CallDistance)
            {
                return;
            }

            _called = true;
            _prisoner.Call();
        }

        // The padlock jerks while the player wrenches at it.
        private void ShakeLock(float delta)
        {
            if (_lockFalling || _padlock == null || Lock.IsOpen)
            {
                return;
            }

            if (Lock.IsWorking)
            {
                _shake += delta;
                float t = Time.time * 23f;
                _padlock.localRotation = Quaternion.Euler(Mathf.Sin(t) * 9f, 0f, Mathf.Sin(t * 1.37f + 1f) * 12f * (0.5f + 0.5f * Lock.Progress));
            }
            else if (_shake > 0f)
            {
                _shake = 0f;
                _padlock.localRotation = Quaternion.identity;
            }
        }

        private void DropLock(float delta)
        {
            _lockVelocity.y -= Gravity * delta;
            Vector3 next = _padlock.position + _lockVelocity * delta;
            float floor = transform.position.y + 0.03f;
            _padlock.Rotate(_lockSpin * delta, Space.Self);
            if (next.y <= floor && _lockVelocity.y < 0f)
            {
                next.y = floor;
                _lockFalling = false;
                CaptiveEvents.RaisePadlockDropped(next);
            }

            _padlock.position = next;
        }

        private void PoseDoor()
        {
            // Swung hard: fast at first, slowing to a stop against nothing.
            float t = 1f - (1f - _doorOpen) * (1f - _doorOpen);
            _door.localRotation = Quaternion.Euler(0f, CaptiveCageShape.DoorOpenAngle * t, 0f);
        }

        private Captive SeatPrisoner(CaptiveResources resources, EnemyConfig looks)
        {
            var body = new GameObject("Prisoner");
            body.transform.SetParent(transform, false);
            bool crouched = Site.Pose == CaptivePose.Crouched;
            body.transform.localPosition = crouched ? CrouchedAt : AtBarsAt;
            body.transform.localRotation = Quaternion.Euler(0f, crouched ? 18f + Site.Seed % 30 : -6f, 0f);
            Animator animator = EnemyAppearance.Build(body.transform, looks, new System.Random(Site.Seed), out _);
            SetLayer(body.transform, 0);
            if (animator != null && resources.PrisonerController != null)
            {
                animator.runtimeAnimatorController = resources.PrisonerController;
            }

            var prisoner = body.AddComponent<Captive>();
            prisoner.Initialize(Site, animator, looks);
            return prisoner;
        }

        private void AddColliders()
        {
            var bars = new GameObject("Colliders");
            bars.layer = GameLayers.Prop;
            bars.transform.SetParent(transform, false);
            Vector3 h = CaptiveCageShape.HalfSize;
            float doorLeft = CaptiveCageShape.Hinge.x - 0.86f;
            float doorRight = CaptiveCageShape.Hinge.x;
            Box(bars, new Vector3(0f, h.y, -h.z), new Vector3(h.x * 2f, h.y * 2f, WallThickness));
            Box(bars, new Vector3(-h.x, h.y, 0f), new Vector3(WallThickness, h.y * 2f, h.z * 2f));
            Box(bars, new Vector3(h.x, h.y, 0f), new Vector3(WallThickness, h.y * 2f, h.z * 2f));
            Box(bars, new Vector3(0f, h.y * 2f, 0f), new Vector3(h.x * 2f, WallThickness, h.z * 2f));
            Box(bars, new Vector3((-h.x + doorLeft) * 0.5f, h.y, h.z), new Vector3(doorLeft + h.x, h.y * 2f, WallThickness));
            Box(bars, new Vector3((h.x + doorRight) * 0.5f, h.y, h.z), new Vector3(h.x - doorRight, h.y * 2f, WallThickness));

            _door.gameObject.layer = GameLayers.Prop;
            var door = _door.gameObject.AddComponent<BoxCollider>();
            door.center = new Vector3(-0.43f, 1.07f, 0f);
            door.size = new Vector3(0.86f, 1.75f, WallThickness);

            var trigger = new GameObject("Lock Trigger") { layer = GameLayers.Interactable };
            trigger.transform.SetParent(transform, false);
            trigger.transform.localPosition = CaptiveCageShape.Lock + new Vector3(0.02f, -0.04f, 0.04f);
            var box = trigger.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(0.34f, 0.32f, 0.16f);
            LockTrigger = box;
        }

        private static void Box(GameObject host, Vector3 centre, Vector3 size)
        {
            var box = host.AddComponent<BoxCollider>();
            box.center = centre;
            box.size = size;
        }

        private static void AddMesh(GameObject host, string child, Mesh mesh, Material[] materials)
        {
            GameObject target = host;
            if (child != null)
            {
                target = new GameObject(child);
                target.transform.SetParent(host.transform, false);
            }

            target.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = target.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = ShadowCastingMode.On;
        }

        private static void SetLayer(Transform transform, int layer)
        {
            transform.gameObject.layer = layer;
            foreach (Transform child in transform)
            {
                SetLayer(child, layer);
            }
        }
    }
}
