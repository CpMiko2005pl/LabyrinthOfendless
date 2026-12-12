using LabyrinthOfEndless.Combat;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Items;
using LabyrinthOfEndless.Player;
using LabyrinthOfEndless.UI;
using LabyrinthOfEndless.Weapons;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LabyrinthOfEndless.Legacy
{
    public sealed class Predecessor : MonoBehaviour
    {
        private const string Key = "Legacy.PreviousRun.v1";
        private PlayerCharacter _player;
        private MemoryOfRun _record;
        private GameObject _body;
        private Text _hint;
        private UnityEngine.AI.NavMeshPath _path;
        private float _nextSearch;
        private bool _placed;
        private float _readingUntil;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            PlayerCharacter.Spawned -= Attach;
            PlayerCharacter.Spawned += Attach;
        }

        private static void Attach(PlayerCharacter player)
        {
            if (GameScenes.IsLabyrinthActive)
                player.gameObject.AddComponent<Predecessor>()._player = player;
        }

        private void Start()
        {
            _record = MemoryOfRun.Read(PlayerPrefs.GetString(Key, ""));
            if (_record != null) _path = new UnityEngine.AI.NavMeshPath();
            _player.Health.Died += Remember;
            WorldEvents.OriginShifted += Shift;
        }

        private void Remember(DamageInfo damage)
        {
            var world = WorldEvents.Current;
            if (world == null) return;
            float depth = Mathf.Max(Hud.Instance != null ? Hud.Instance.BestDepth : 0f, world.GetDepth(transform.position));
            var ammo = PistolController.Instance?.Ammo;
            int bandages = GetComponent<PlayerSupplies>()?.Bag.Bandages ?? 0;
            var record = new MemoryOfRun(depth, ammo == null ? 0 : ammo.Loaded + ammo.Reserve,
                bandages, System.Guid.NewGuid().GetHashCode());
            Save(record);
        }

        private static void Save(MemoryOfRun record)
        {
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(record));
            PlayerPrefs.Save();
        }

        private void Shift(Vector3 offset)
        {
            if (_body != null) _body.transform.position += offset;
        }

        private void LateUpdate()
        {
            if (_record == null || WorldEvents.Current == null) return;
            if (_player.Health.IsDead || !_player.ControlEnabled || Time.timeScale == 0f)
            {
                if (_hint != null) _hint.enabled = false;
                return;
            }

            Vector3 position = transform.position;
            if (_body == null)
            {
                // The body is laid out once per run; after the player leaves it behind it is not laid again.
                if (_placed) return;
                if (Time.time < _nextSearch) return;
                _nextSearch = Time.time + 0.5f;
                float delta = _record.Depth - WorldEvents.Current.GetDepth(position);
                if (Mathf.Abs(delta) > 16f || !PredecessorBody.TryFloor(position, delta, _path, out Vector3 floor))
                    return;

                _body = PredecessorBody.Place(floor, WorldEvents.Current.Seed);
                _placed = true;
                if (_hint == null) CreateHint();
            }

            Vector3 target = _body.transform.position + Vector3.up * 0.22f;
            float distance = (target - position).sqrMagnitude;
            if (distance > 120f * 120f)
            {
                _hint.enabled = false;
                Destroy(_body);
                return;
            }

            var eye = _player.Camera.transform;
            bool nearby = distance < 2.8f * 2.8f && Vector3.Dot(eye.forward, (target - eye.position).normalized) > 0.45f &&
                !Physics.Linecast(eye.position, target, GameLayers.SightBlockingMask, QueryTriggerInteraction.Ignore);
            if (nearby && Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
                ReadPage();

            bool reading = Time.time < _readingUntil;
            _hint.enabled = reading || nearby;
            if (nearby && !reading) _hint.text = "[E]   Przeszukaj ciało i przeczytaj kartkę";
        }

        private void ReadPage()
        {
            var ammo = PistolController.Instance?.Ammo;
            int rounds = ammo == null ? 0 : Mathf.Clamp(16 - ammo.Reserve, 0, _record.Rounds);
            if (rounds > 0) ammo.AddReserve(rounds);
            bool bandage = _record.Bandages > 0 &&
                GetComponent<PlayerSupplies>()?.Bag.Take(SupplyKind.Bandage, ammo) == true;
            _record.Take(rounds, bandage);
            Save(_record);
            string loot = rounds > 0 ? $"   +{rounds} nab." : "";
            if (bandage) loot += "   +1 bandaż";
            if (_record.Rounds + _record.Bandages > 0) loot += "   Brak miejsca na resztę";
            _hint.text = $"„{_record.Note}”\n{loot}";
            _readingUntil = Time.time + 8f;
        }

        private void CreateHint()
        {
            var canvas = new GameObject("Previous run", typeof(Canvas)).GetComponent<Canvas>();
            canvas.transform.SetParent(transform, false);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 22;
            var scaler = canvas.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            _hint = new GameObject("Transcript", typeof(Text), typeof(Shadow)).GetComponent<Text>();
            _hint.transform.SetParent(canvas.transform, false);
            _hint.rectTransform.sizeDelta = new Vector2(1030, 210);
            _hint.rectTransform.anchoredPosition = new Vector2(0, -315);
            _hint.alignment = TextAnchor.MiddleCenter;
            _hint.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _hint.fontSize = 34;
            _hint.raycastTarget = false;
            _hint.color = new Color(0.98f, 0.94f, 0.82f);
            _hint.GetComponent<Shadow>().effectColor = Color.black;
        }

        private void OnDestroy()
        {
            WorldEvents.OriginShifted -= Shift;
            if (_player != null && _player.Health != null) _player.Health.Died -= Remember;
            if (_body != null) Destroy(_body);
        }
    }
}
