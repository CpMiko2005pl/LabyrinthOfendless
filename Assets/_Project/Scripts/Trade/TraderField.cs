using System;
using System.Collections.Generic;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Items;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Runtime;
using LabyrinthOfEndless.Player;
using LabyrinthOfEndless.Weapons;
using UnityEngine;

namespace LabyrinthOfEndless.Trade
{
    /// <summary>
    /// One trader in the loaded world: the slot in the back wall of its dead end and, when the
    /// model is there, the hand that comes out of it. What the window shows and does goes
    /// through here.
    /// </summary>
    public sealed class TraderPost
    {
        private readonly List<TradeOffer> _offers = new List<TradeOffer>(4);

        internal TraderPost(TraderSite site, GameObject root)
        {
            Site = site;
            Root = root;
            TradeOffers.Fill(Depth, _offers);
        }

        public TraderSite Site { get; }

        internal GameObject Root { get; }

        internal Transform Hand { get; set; }

        internal Light Glow { get; set; }

        internal float GlowIntensity { get; set; }

        internal float HandOut { get; set; }

        internal bool WasNear { get; set; }

        /// <summary>How many gates toward the Beacon the trader's region lies: the prices follow it.</summary>
        public int Depth => Mathf.Max(1, Site.Region.y);

        public IReadOnlyList<TradeOffer> Offers => _offers;

        public int DealsLeft => TradeLedger.DealsLeft(Site.Id);

        /// <summary>The player's pockets, or null when there is no player.</summary>
        public Supplies Bag => PlayerCharacter.Instance != null && PlayerCharacter.Instance.TryGetComponent(out PlayerSupplies supplies) ? supplies.Bag : null;

        public PistolAmmo Ammo => PistolController.Instance != null ? PistolController.Instance.Ammo : null;

        public TradeResult Execute(TradeOffer offer)
        {
            TradeResult result = TradeOffers.Execute(Bag, Ammo, offer, DealsLeft);
            if (result == TradeResult.Done)
            {
                TradeLedger.Record(Site.Id);
                TraderField.RaiseDealCompleted(Root.transform.position);
            }

            return result;
        }
    }

    /// <summary>
    /// Puts the traders of the loaded regions into their walls (<see cref="TraderSites"/>), lets
    /// the player look at a slot and press E, and raises <see cref="OpenRequested"/> for the
    /// window. The hand slides out while the player is near and the trader still deals, and
    /// withdraws for good once it has made its deals.
    /// </summary>
    public sealed class TraderField : MonoBehaviour
    {
        private const float Reach = 2.6f;
        private const float HandNear = 4f;
        private const float HandTravel = 0.6f;
        private const float HandSpeed = 0.55f;
        private const string Prompt = "[E]  Handluj";
        private const string SlotPath = "Trade/TraderSlot";
        private const string HandPath = "Trade/trader_hand";

        // The hand rests on the sill, palm up, out of the middle of the opening.
        // Out, the elbow stays inside the opening and the open palm lies past the sill, in the
        // corridor's light; turned a little, so it is not seen end-on from the front.
        private static readonly Vector3 HandRoot = new Vector3(0.03f, 1.045f, 0.13f);
        private static readonly Quaternion HandTurn = Quaternion.Euler(-3f, -11f, 4f);

        private static TraderField s_active;
        private static Func<string> s_prompt;
        private static Func<string> s_previousPrompt;
        private static bool s_hooked;
        private static bool s_inPrompt;

        private readonly Dictionary<Vector2Int, TraderSite?> _plans = new Dictionary<Vector2Int, TraderSite?>();
        private readonly Dictionary<long, TraderPost> _posts = new Dictionary<long, TraderPost>();
        private readonly Dictionary<Collider, TraderPost> _byCollider = new Dictionary<Collider, TraderPost>();
        private readonly HashSet<long> _present = new HashSet<long>();
        private readonly HashSet<Vector2Int> _loaded = new HashSet<Vector2Int>();
        private readonly List<long> _removed = new List<long>();
        private readonly List<Vector2Int> _stale = new List<Vector2Int>();
        private PlayerCharacter _player;
        private GameObject _slotPrefab;
        private GameObject _handPrefab;
        private TraderPost _looking;
        private bool _dirty = true;

        /// <summary>The player pressed E at a trader; the UI opens the window for it.</summary>
        public static event Action<TraderPost> OpenRequested;
        public static event Action<Vector3> NearSlot;
        public static event Action<Vector3, bool> HandChanged;
        public static event Action<Vector3> DealCompleted;

        internal static void RaiseDealCompleted(Vector3 position) => DealCompleted?.Invoke(position);

        /// <summary>Traders standing in the loaded part of the world.</summary>
        public int PostCount => _posts.Count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            PlayerCharacter.Spawned -= Equip;
            PlayerCharacter.Spawned += Equip;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            OpenRequested = null;
            NearSlot = null;
            HandChanged = null;
            DealCompleted = null;
            s_active = null;
            s_prompt = null;
            s_previousPrompt = null;
            s_hooked = false;
            s_inPrompt = false;
        }

        private static void Equip(PlayerCharacter player)
        {
            if (RunMode.IsWalk || !GameScenes.IsLabyrinthActive || player == null)
            {
                return;
            }

            TradeLedger.Reset();
            HookPrompt();
            var field = new GameObject("Traders").AddComponent<TraderField>();
            field._player = player;
        }

        // The supplies hint shows one extra prompt; chain in front of whoever set it before.
        // Once per Play session: hooking again on every spawn, after the bell lines had chained in
        // front of this one, made the two prompts each other's "previous" (endless recursion) and
        // dropped the note prompt from the chain.
        private static void HookPrompt()
        {
            if (s_hooked)
            {
                return;
            }

            s_hooked = true;
            s_prompt ??= CurrentPrompt;
            s_previousPrompt = PlayerSupplies.ExtraPrompt;
            PlayerSupplies.ExtraPrompt = s_prompt;
        }

        private static string CurrentPrompt()
        {
            if (s_active != null && s_active._looking != null)
            {
                return Prompt;
            }

            // Cuts any cycle another chaining field may close.
            if (s_inPrompt)
            {
                return string.Empty;
            }

            s_inPrompt = true;
            try
            {
                return s_previousPrompt?.Invoke() ?? string.Empty;
            }
            finally
            {
                s_inPrompt = false;
            }
        }

        private void Awake()
        {
            _slotPrefab = Resources.Load<GameObject>(SlotPath);
            _handPrefab = Resources.Load<GameObject>(HandPath);
            if (_slotPrefab == null)
            {
                Debug.LogWarning("[Trade] Resources/" + SlotPath + " is missing; run Tools/Labyrinth/Trade/Build Trader Slot. No traders this run.");
            }
        }

        private void OnEnable()
        {
            s_active = this;
            WorldEvents.AreaChanged += Refresh;
            WorldEvents.OriginShifted += Shift;
            Refresh();
        }

        private void OnDisable()
        {
            if (s_active == this)
            {
                s_active = null;
            }

            WorldEvents.AreaChanged -= Refresh;
            WorldEvents.OriginShifted -= Shift;
            _looking = null;
        }

        private void OnDestroy()
        {
            foreach (TraderPost post in _posts.Values)
            {
                if (post.Glow != null)
                {
                    FireLightBudget.Release(false);
                }

                if (post.Root != null)
                {
                    Destroy(post.Root);
                }
            }

            _posts.Clear();
            _byCollider.Clear();
        }

        private void Refresh()
        {
            _dirty = true;
        }

        private void Shift(Vector3 offset)
        {
            foreach (TraderPost post in _posts.Values)
            {
                post.Root.transform.position += offset;
            }

            Refresh();
        }

        private void LateUpdate()
        {
            MazeWorld world = MazeWorld.Instance;
            if (world == null || world.Streamer == null || WorldEvents.Current == null || _slotPrefab == null)
            {
                return;
            }

            if (_dirty)
            {
                Sync(world);
            }

            MoveHands();

            _looking = null;
            if (_player == null || _posts.Count == 0 || !_player.ControlEnabled || _player.Health.IsDead || Time.timeScale <= 0f)
            {
                return;
            }

            Transform eye = _player.Camera.transform;
            if (!Physics.Raycast(eye.position, eye.forward, out RaycastHit hit, Reach,
                    GameLayers.InteractableMask | GameLayers.WorldMask, QueryTriggerInteraction.Collide)
                || !_byCollider.TryGetValue(hit.collider, out TraderPost post) || post.DealsLeft <= 0)
            {
                return;
            }

            _looking = post;
            if (InteractKey.WasPressed)
            {
                OpenRequested?.Invoke(post);
            }
        }

        private void Sync(MazeWorld world)
        {
            _dirty = false;
            _present.Clear();
            _loaded.Clear();
            foreach (RegionBundle bundle in world.Streamer.Bundles)
            {
                _loaded.Add(bundle.Coordinates);
                if (!_plans.TryGetValue(bundle.Coordinates, out TraderSite? plan))
                {
                    plan = TraderSites.TryPick(bundle, out TraderSite site) ? site : (TraderSite?)null;
                    _plans.Add(bundle.Coordinates, plan);
                }

                if (plan == null || !world.Streamer.IsLoaded(new FragmentKey(plan.Value.Region, plan.Value.Fragment)))
                {
                    continue;
                }

                TraderSite trader = plan.Value;
                _present.Add(trader.Id);
                if (!_posts.ContainsKey(trader.Id))
                {
                    Place(bundle.Region, trader);
                }
            }

            _stale.Clear();
            foreach (Vector2Int region in _plans.Keys)
            {
                if (!_loaded.Contains(region))
                {
                    _stale.Add(region);
                }
            }

            foreach (Vector2Int region in _stale)
            {
                _plans.Remove(region);
            }

            _removed.Clear();
            foreach (long id in _posts.Keys)
            {
                if (!_present.Contains(id))
                {
                    _removed.Add(id);
                }
            }

            foreach (long id in _removed)
            {
                Remove(id);
            }
        }

        private void Place(RegionData region, TraderSite site)
        {
            Vector3 face = region.RegionToWorld(site.WallFace(region));
            Vector3 outward = -MazeDirections.ToVector3(site.Wall);
            GameObject root = Instantiate(_slotPrefab, face, Quaternion.LookRotation(outward, Vector3.up), transform);
            root.name = "Trader " + site.Region + " " + site.Node;
            var post = new TraderPost(site, root);
            foreach (Collider collider in root.GetComponentsInChildren<Collider>(true))
            {
                if (collider.isTrigger)
                {
                    _byCollider[collider] = post;
                }
            }

            post.Glow = root.GetComponentInChildren<Light>(true);
            if (post.Glow != null)
            {
                post.GlowIntensity = post.Glow.intensity;
                FireLightBudget.Reserve(false);
            }

            if (_handPrefab != null)
            {
                GameObject hand = Instantiate(_handPrefab, root.transform);
                hand.name = "Hand";
                post.Hand = hand.transform;
                post.HandOut = 0f;
                PoseHand(post);
            }

            _posts.Add(site.Id, post);
        }

        private void Remove(long id)
        {
            if (!_posts.TryGetValue(id, out TraderPost post))
            {
                return;
            }

            foreach (Collider collider in post.Root.GetComponentsInChildren<Collider>(true))
            {
                _byCollider.Remove(collider);
            }

            if (_looking == post)
            {
                _looking = null;
            }

            if (post.Glow != null)
            {
                FireLightBudget.Release(false);
            }

            Destroy(post.Root);
            _posts.Remove(id);
        }

        // The hand comes out when someone stands close and goes back into the dark when they
        // leave or when the trader has nothing more to give.
        private void MoveHands()
        {
            if (_player == null)
            {
                return;
            }

            Vector3 player = _player.transform.position;
            float step = HandSpeed * Time.deltaTime;
            float time = Time.time;
            foreach (TraderPost post in _posts.Values)
            {
                // The fire behind the wall breathes; once the trader is done, it goes out.
                if (post.Glow != null)
                {
                    float flicker = 0.78f + 0.22f * Mathf.PerlinNoise(time * 1.7f, post.Site.Id % 997 * 0.37f);
                    post.Glow.intensity = post.DealsLeft > 0 ? post.GlowIntensity * flicker : 0f;
                }

                if (post.Hand == null)
                {
                    continue;
                }

                Vector3 slot = post.Root.transform.position;
                bool near = post.DealsLeft > 0 && (player - slot).sqrMagnitude < HandNear * HandNear;
                if (near != post.WasNear)
                {
                    post.WasNear = near;
                    if (near)
                    {
                        NearSlot?.Invoke(slot);
                    }

                    HandChanged?.Invoke(slot, near);
                }

                float target = near && post.DealsLeft > 0 ? 1f : 0f;
                float now = Mathf.MoveTowards(post.HandOut, target, step / HandTravel);
                if (!Mathf.Approximately(now, post.HandOut))
                {
                    post.HandOut = now;
                    PoseHand(post);
                }

            }
        }

        // Withdrawn, the whole forearm is behind the back of the opening; out, the elbow rests
        // in the opening and the open palm lies over the sill.
        private static void PoseHand(TraderPost post)
        {
            float t = Mathf.SmoothStep(0f, 1f, post.HandOut);
            post.Hand.localPosition = HandRoot + HandTurn * new Vector3(0f, 0f, Mathf.Lerp(-HandTravel, 0f, t));
            post.Hand.localRotation = HandTurn;
            post.Hand.gameObject.SetActive(post.HandOut > 0.01f);
        }
    }
}
