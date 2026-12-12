using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Player;
using LabyrinthOfEndless.Weapons;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LabyrinthOfEndless.Items
{
    public sealed class PlayerSupplies : MonoBehaviour
    {
        private readonly Supplies _bag = new Supplies();
        private PlayerCharacter _player;
        private LootField _field;
        private Text _hint;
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
            _field = new GameObject("Loot").AddComponent<LootField>();
            var canvas = new GameObject("Supply hints", typeof(Canvas)).GetComponent<Canvas>();
            canvas.transform.SetParent(transform, false);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            _hint = new GameObject("Hint", typeof(Text), typeof(Shadow)).GetComponent<Text>();
            _hint.transform.SetParent(canvas.transform, false);
            _hint.rectTransform.sizeDelta = new Vector2(460, 50);
            _hint.rectTransform.anchoredPosition = new Vector2(0, -68);
            _hint.alignment = TextAnchor.MiddleCenter;
            _hint.raycastTarget = false;
            _hint.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _hint.fontSize = 18;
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
                _hint.text = "";
                return;
            }

            if (_bag.DressWound(_player.Health, keys.hKey.isPressed, Time.deltaTime))
                Notify($"Opatrzono ran?   ?   Banda?e {_bag.Bandages}");

            var eye = _player.Camera.transform;
            Pickup item = null;
            if (Physics.Raycast(eye.position, eye.forward, out var hit, 3f,
                GameLayers.InteractableMask | GameLayers.WorldMask, QueryTriggerInteraction.Collide))
                hit.collider.TryGetComponent(out item);

            if (item && keys.eKey.wasPressedThisFrame)
            {
                if (_bag.Take(item.Kind, PistolController.Instance?.Ammo))
                {
                    Notify(item.Kind == SupplyKind.Ammo ? "+2 naboje" : $"+1 banda?   ?   H przytrzymaj   ({_bag.Bandages})");
                    _field.Collect(item);
                }
                else Notify("Brak miejsca");
            }

            _hint.text = _bag.HoldSeconds > 0 ? (_bag.HoldSeconds < 1 ? "Banda?owanie  ?" : "Banda?owanie  ? ?")
                : Time.time < _until ? _message : item ? item.Prompt
                : _bag.Bandages > 0 && _player.Health.Normalized < 1f ? "H   Przytrzymaj, aby opatrzy? ran?" : "";
        }

        private void Notify(string message)
        {
            _message = message;
            _until = Time.time + 1.4f;
        }
    }
}
