using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Player;
using LabyrinthOfEndless.Weapons;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LabyrinthOfEndless.Items
{
    public sealed class PlayerSupplies : MonoBehaviour
    {
        private readonly Supplies _bag = new Supplies();
        public Supplies Bag => _bag;
        /// <summary>Prompt for something else the player looks at (a note); empty when nothing.</summary>
        public static System.Func<string> ExtraPrompt;
        /// <summary>Hold progress 0-1 for <see cref="ExtraPrompt"/> (a bell line being taken down); 0 when none.</summary>
        public static System.Func<float> ExtraProgress;
        /// <summary>Raised once the loot field exists, so a restored save can hand it the taken spots.</summary>
        public static System.Action<LootField> FieldCreated;
        private PlayerCharacter _player;
        private LootField _field;
        private Light _beam;
        private SupplyHint _hint;
        private float _intensity;
        private float _until;
        private string _message;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            PlayerCharacter.Spawned -= Equip;
            PlayerCharacter.Spawned += Equip;
        }

        private static void Equip(PlayerCharacter player)
        {
            if (GameScenes.IsLabyrinthActive)
                player.gameObject.AddComponent<PlayerSupplies>()._player = player;
        }

        private void Start()
        {
            _beam = Flashlight.Mount(_player.Camera.transform);
            _field = new GameObject("Loot").AddComponent<LootField>();
            FieldCreated?.Invoke(_field);
            _hint = new SupplyHint(transform);
        }

        private void OnDestroy()
        {
            if (_field) Destroy(_field.gameObject);
        }

        private void LateUpdate()
        {
            var keys = Keyboard.current;
            if (!_player.ControlEnabled || _player.Health.IsDead || Time.timeScale == 0 || keys == null)
            {
                _bag.DressWound(_player.Health, false, 0);
                _hint.Show("");
                return;
            }

            var lamp = _bag.Lamp;
            if (keys.fKey.wasPressedThisFrame)
            {
                lamp.Toggle();
                Notify(lamp.Remaining <= 0 ? "Brak baterii" : $"Latarka   {System.TimeSpan.FromSeconds(lamp.Remaining):mm\\:ss}");
            }
            float power = lamp.Tick(Time.deltaTime);
            if (_beam.enabled && !lamp.IsOn && lamp.Remaining <= 0) Notify("Brak baterii");
            if (lamp.IsOn)
            {
                var origin = _beam.transform;
                float distance = Physics.Raycast(origin.position, origin.forward, out var surface, _beam.range,
                    GameLayers.WorldMask, QueryTriggerInteraction.Ignore) ? surface.distance : _beam.range;
                float target = Flashlight.IntensityAt(distance);
                // Dim immediately, then brighten smoothly as the player looks away.
                _intensity = !_beam.enabled || target < _intensity ? target :
                    Mathf.Lerp(_intensity, target, 1f - Mathf.Exp(-8f * Time.deltaTime));
                _beam.intensity = _intensity * power;
            }
            _beam.enabled = lamp.IsOn;

            if (_bag.DressWound(_player.Health, keys.hKey.isPressed, Time.deltaTime))
                Notify($"Opatrzono ranę   •   Zostało {_bag.Bandages}");

            var eye = _player.Camera.transform;
            Pickup item = null;
            if (Physics.Raycast(eye.position, eye.forward, out var hit, 3f,
                GameLayers.InteractableMask | GameLayers.WorldMask, QueryTriggerInteraction.Collide))
                hit.collider.TryGetComponent(out item);

            if (item && keys.eKey.wasPressedThisFrame)
            {
                if (_bag.Take(item.Kind, PistolController.Instance?.Ammo))
                {
                    Notify(item.Kind switch
                    {
                        SupplyKind.Ammo => "+2 naboje",
                        SupplyKind.Battery => "Bateria +5 min   •   [F] Latarka",
                        _ => $"+1 bandaż   •   Przytrzymaj [H]"
                    });
                    _field.Collect(item);
                }
                else Notify("Brak miejsca");
            }

            if (_bag.HoldSeconds > 0)
                _hint.Show("Bandażowanie", _bag.HoldSeconds / Supplies.HoldDuration);
            else if (Time.time < _until)
                _hint.Show(_message);
            else if (item)
                _hint.Show(item.Prompt);
            else if (ExtraPrompt?.Invoke() is { Length: > 0 } extra)
                _hint.Show(extra, ExtraProgress?.Invoke() ?? 0);
            else
                _hint.Show(_bag.Bandages > 0 && _player.Health.Normalized < 1f ? "Przytrzymaj [H], aby opatrzyć ranę" : "");
        }

        private void Notify(string message)
        {
            _message = message;
            _until = Time.time + 1.4f;
        }
    }
}
