using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Enemies;
using LabyrinthOfEndless.Items;
using LabyrinthOfEndless.Maze.Runtime;
using LabyrinthOfEndless.Notes;
using LabyrinthOfEndless.Player;
using LabyrinthOfEndless.Weapons;
using UnityEngine;

namespace LabyrinthOfEndless.UI
{
    /// <summary>
    /// First-time hints: one short line at the bottom of the screen the first time a situation
    /// occurs (see <see cref="HintCatalog"/>), once per player profile. Looks at the game a few
    /// times per second through public state; the choosing is <see cref="HintScheduler"/>.
    /// A hint never shows over an announcement, a chase, a pause, a read note, or in the first
    /// seconds after spawning.
    /// </summary>
    public sealed class FirstTimeHints : MonoBehaviour
    {
        private const float TickSeconds = 0.25f;
        private const float ReachMetres = 3f;
        private const float DoorReachMetres = 3.2f;
        private const float DarkAt = 0.35f;
        private const float NightAt = 0.8f;
        private const float SketchbookAfterWalking = 120f;
        private const float StepMetres = 0.3f;
        // Far enough to sneak past: beyond this the warning would only be noise.
        private const float StrangerMetres = 25f;

        private PlayerCharacter _player;
        private HintScheduler _scheduler;
        private HintView _view;
        private PlayerSupplies _supplies;
        private float _clock;
        private float _sinceSpawn;
        private float _nextTick;
        private float _walked;
        private Vector3 _lastPosition;
        private int _journalBaseline = -1;
        private int _stones = -1;
        private int _flares = -1;
        private int _chalk = -1;

        /// <summary>The scheduler of the running game (for the settings page).</summary>
        public static HintScheduler ActiveScheduler { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Initialize()
        {
            PlayerCharacter.Spawned -= OnPlayerSpawned;
            PlayerCharacter.Spawned += OnPlayerSpawned;
            if (PlayerCharacter.Instance != null)
            {
                OnPlayerSpawned(PlayerCharacter.Instance);
            }
        }

        private static void OnPlayerSpawned(PlayerCharacter player)
        {
            // A build march walks by itself: it must not use up the player's once-only hints.
            if (player != null && MarchRequest.Current == null && player.GetComponent<FirstTimeHints>() == null)
            {
                player.gameObject.AddComponent<FirstTimeHints>()._player = player;
            }
        }

        private void Start()
        {
            _scheduler = new HintScheduler(PlayerPrefsStore.Instance, HintCatalog.All);
            ActiveScheduler = _scheduler;
            _view = new HintView(transform);
            _lastPosition = _player.transform.position;
            // The first three hints wait for the player to be in the world; the rest wait for their situation.
            _scheduler.Trigger(HintCatalog.Move);
            _scheduler.Trigger(HintCatalog.Goal);
            _scheduler.Trigger(HintCatalog.SprintCrouch);
        }

        private void OnDestroy()
        {
            if (ActiveScheduler == _scheduler)
            {
                ActiveScheduler = null;
            }
        }

        private void Update()
        {
            if (_scheduler == null || _player == null)
            {
                return;
            }

            float dt = Time.deltaTime;
            _clock += dt;
            _view.Tick(dt);
            if (_clock < _nextTick)
            {
                return;
            }

            _nextTick = _clock + TickSeconds;
            if (Time.timeScale > 0f)
            {
                _sinceSpawn += TickSeconds;
            }

            bool chase = InChase();
            bool blocked = chase || Time.timeScale == 0f || !_player.ControlEnabled || _player.Health.IsDead
                || JournalReader.IsOpen || !FirstPersonLook.IsCursorCaptured || AnnouncementOnScreen();
            if (!blocked)
            {
                Sense();
            }

            if (blocked && _view.IsVisible && (chase || AnnouncementOnScreen()))
            {
                _view.Hide();
                _scheduler.Interrupt(_clock);
            }

            HintDef? next = _scheduler.Update(_clock, _sinceSpawn, blocked);
            if (next.HasValue)
            {
                _view.Show(next.Value.Text, HintScheduler.ShowSeconds);
            }
        }

        private static bool AnnouncementOnScreen()
        {
            Announcer announcer = Announcer.Instance;
            return announcer != null && (announcer.IsShowing || announcer.QueuedCount > 0);
        }

        private static bool InChase()
        {
            if (Dread.EpisodeActive)
            {
                return true;
            }

            var all = EnemyCharacter.All;
            for (int i = 0; i < all.Count; i++)
            {
                EnemyCharacter enemy = all[i];
                if (enemy != null && !enemy.IsDead && enemy.Brain != null && enemy.Brain.State == EnemyState.Chase)
                {
                    return true;
                }
            }

            return false;
        }

        private void Sense()
        {
            Transform eye = _player.Camera.transform;
            Vector3 position = _player.transform.position;

            // Walking time for the sketchbook: a tick with a real step, not a jump of the world origin.
            float step = (position - _lastPosition).magnitude;
            _lastPosition = position;
            if (step >= StepMetres * TickSeconds && step < 5f)
            {
                _walked += TickSeconds;
                if (_walked >= SketchbookAfterWalking)
                {
                    _scheduler.Trigger(HintCatalog.Sketchbook);
                }
            }

            if (PistolController.Instance != null)
            {
                _scheduler.Trigger(HintCatalog.Weapon);
            }

            float darkness = Atmosphere.Darkness;
            if (darkness > DarkAt)
            {
                _scheduler.Trigger(HintCatalog.Dark);
            }

            if (darkness > NightAt)
            {
                _scheduler.Trigger(HintCatalog.Night);
            }

            if (Physics.Raycast(eye.position, eye.forward, out RaycastHit hit, ReachMetres,
                GameLayers.InteractableMask | GameLayers.WorldMask, QueryTriggerInteraction.Collide)
                && hit.collider.TryGetComponent(out Pickup _))
            {
                _scheduler.Trigger(HintCatalog.Pickup);
            }

            string prompt = PlayerSupplies.ExtraPrompt?.Invoke();
            if (!string.IsNullOrEmpty(prompt) && prompt.Contains("kartk"))
            {
                _scheduler.Trigger(HintCatalog.Note);
            }

            int found = NoteJournal.Count;
            if (_journalBaseline < 0)
            {
                _journalBaseline = found;
            }
            else if (found > _journalBaseline)
            {
                _scheduler.Trigger(HintCatalog.Journal);
            }

            SenseStranger(position);
            SenseHideout(eye);
            SenseSupplies();
        }

        private void SenseStranger(Vector3 position)
        {
            var all = EnemyCharacter.All;
            for (int i = 0; i < all.Count; i++)
            {
                EnemyCharacter enemy = all[i];
                if (enemy != null && !enemy.IsDead
                    && (enemy.transform.position - position).sqrMagnitude <= StrangerMetres * StrangerMetres)
                {
                    _scheduler.Trigger(HintCatalog.Stranger);
                    return;
                }
            }
        }

        private void SenseHideout(Transform eye)
        {
            var hideouts = WorldEvents.Current?.Hideouts;
            if (hideouts == null)
            {
                return;
            }

            for (int i = 0; i < hideouts.Count; i++)
            {
                Vector3 toDoor = hideouts[i].DoorPosition + Vector3.up - eye.position;
                if (toDoor.sqrMagnitude <= DoorReachMetres * DoorReachMetres && Vector3.Angle(eye.forward, toDoor) < 50f)
                {
                    _scheduler.Trigger(HintCatalog.Hideout);
                    return;
                }
            }
        }

        private void SenseSupplies()
        {
            if (_supplies == null)
            {
                _supplies = _player.GetComponent<PlayerSupplies>();
            }

            Supplies bag = _supplies != null ? _supplies.Bag : null;
            if (bag == null)
            {
                return;
            }

            if (_player.Health.Current < _player.Health.Max - 0.5f && bag.Bandages > 0)
            {
                _scheduler.Trigger(HintCatalog.Wound);
            }

            // A count that goes up is a pick-up; the first reading only sets the baseline (a restored save).
            if (_stones >= 0 && bag.Stones > _stones) _scheduler.Trigger(HintCatalog.Stone);
            if (_flares >= 0 && bag.Flares > _flares) _scheduler.Trigger(HintCatalog.Flare);
            if (_chalk >= 0 && bag.Chalk > _chalk) _scheduler.Trigger(HintCatalog.Chalk);
            _stones = bag.Stones;
            _flares = bag.Flares;
            _chalk = bag.Chalk;
        }
    }
}
