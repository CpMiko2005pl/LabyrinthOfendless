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
        /// <summary>The thrown stones and flares, or null before Start.</summary>
        public PlayerThrowing Throwing => _throwing;
        /// <summary>The chalk marks on the walls, or null before Start.</summary>
        public ChalkWall Chalk => _chalk;
        /// <summary>Prompt for something else the player looks at (a note); empty when nothing.</summary>
        public static System.Func<string> ExtraPrompt;
        /// <summary>Hold progress 0-1 for <see cref="ExtraPrompt"/> (a bell line being taken down); 0 when none.</summary>
        public static System.Func<float> ExtraProgress;
        /// <summary>Raised once the loot field exists, so a restored save can hand it the taken spots.</summary>
        public static System.Action<LootField> FieldCreated;
        public event System.Action FlashlightToggled;
        public event System.Action BandageStarted;
        private PlayerCharacter _player;
        private LootField _field;
        private PlayerThrowing _throwing;
        private ChalkWall _chalk;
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
            _throwing = PlayerThrowing.Create(_player);
            _chalk = ChalkWall.Create();
            _hint = new SupplyHint(transform);
        }

        private void OnDestroy()
        {
            if (_field) Destroy(_field.gameObject);
            if (_throwing) Destroy(_throwing.gameObject);
            if (_chalk) Destroy(_chalk.gameObject);
        }

        private void LateUpdate()
        {
            // A script reload in Play keeps the Unity objects but not the plain hint, whose old
            // canvas stays behind: take that one down and build the hint again.
            if (_hint == null)
            {
                Transform stale = transform.Find("Supply hints");
                if (stale) Destroy(stale.gameObject);
                _hint = new SupplyHint(transform);
            }

            if (!_player) return;

            // No keyboard (the Editor often has none) only means no keys pressed this frame:
            // the lamp still ticks and its beam still follows the lamp, further below.
            var keys = Keyboard.current;
            if (!_player.ControlEnabled || _player.Health.IsDead || Time.timeScale == 0)
            {
                _bag.DressWound(_player.Health, false, 0);
                _hint.Show("");
                return;
            }

            var lamp = _bag.Lamp;
            if (keys != null && keys.fKey.wasPressedThisFrame)
            {
                lamp.Toggle();
                FlashlightToggled?.Invoke();
                Notify(lamp.Remaining <= 0 ? "Brak baterii" : $"Latarka   {System.TimeSpan.FromSeconds(lamp.Remaining):mm\\:ss}");
            }
            float power = lamp.Tick(Time.deltaTime);
            if (_beam.enabled && !lamp.IsOn && lamp.Remaining <= 0) Notify("Brak baterii");
            UpdateBeam(power);

            float bandageProgress = _bag.HoldSeconds;
            bool bandaged = _bag.DressWound(_player.Health, keys != null && keys.hKey.isPressed, Time.deltaTime);
            if (bandageProgress <= 0f && _bag.HoldSeconds > 0f)
                BandageStarted?.Invoke();
            if (bandaged)
                Notify($"Opatrzono ranę   •   Zostało {_bag.Bandages}");

            if (keys != null && keys.gKey.wasPressedThisFrame)
            {
                if (_bag.UseStone() && _throwing.ThrowStone())
                    Notify(_bag.Stones > 0 ? $"Kamienie: {_bag.Stones}" : "Ostatni kamień");
                else
                    Notify("Brak kamieni");
            }

            if (keys != null && keys.qKey.wasPressedThisFrame)
            {
                if (_bag.Flares == 0)
                    Notify("Brak flar");
                else if (_throwing.ThrowFlare() && _bag.UseFlare())
                    Notify($"Flara   •   Zostało {_bag.Flares}");
            }

            var eye = _player.Camera.transform;
            if (keys != null && keys.vKey.wasPressedThisFrame)
                Notify(_chalk.Draw(eye, _bag, out _));

            Pickup item = null;
            if (Physics.Raycast(eye.position, eye.forward, out var hit, 3f,
                GameLayers.InteractableMask | GameLayers.WorldMask, QueryTriggerInteraction.Collide))
                hit.collider.TryGetComponent(out item);

            if (item && item.Loose && keys != null && keys.eKey.wasPressedThisFrame)
            {
                if (_bag.Stones < Supplies.MaxStones && _throwing.PickUpStone(item) && _bag.AddLooseStone())
                    Notify($"Kamienie: {_bag.Stones}   •   [G] Rzuć");
                else
                    Notify("Brak miejsca");
            }
            else if (item && keys != null && keys.eKey.wasPressedThisFrame)
            {
                if (_bag.Take(item.Kind, PistolController.Instance?.Ammo))
                {
                    Notify(item.Kind switch
                    {
                        SupplyKind.Ammo => "+2 naboje",
                        SupplyKind.Battery => "Bateria +5 min   •   [F] Latarka",
                        SupplyKind.Stone => $"Kamienie: {_bag.Stones}   •   [G] Rzuć",
                        SupplyKind.Flare => $"Flary: {_bag.Flares}   •   [Q] Zapal i rzuć",
                        SupplyKind.Chalk => "Kreda   •   [V] Znak na murze",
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

        // The beam follows the lamp alone: keyboard or not, on means lit, off means dark.
        public void UpdateBeam(float power)
        {
            if (_beam == null)
            {
                return;
            }

            var lamp = _bag.Lamp;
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
        }

        private void Notify(string message)
        {
            _message = message;
            _until = Time.time + 1.4f;
        }

        /// <summary>A short line for the player through the same hint the supplies use.</summary>
        public void ShowMessage(string message)
        {
            Notify(message);
        }
    }
}
