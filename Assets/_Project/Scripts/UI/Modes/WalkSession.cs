using LabyrinthOfEndless.Combat;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Entity;
using LabyrinthOfEndless.Hideouts;
using LabyrinthOfEndless.Player;
using UnityEngine;

namespace LabyrinthOfEndless.UI.Modes
{
    /// <summary>Scene-local rules for sightseeing. The rest service survives a scene reload.</summary>
    public sealed class WalkSession : MonoBehaviour
    {
        private Health _health;
        private HideoutRest _rest;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            PlayerCharacter.Spawned -= OnSpawned;
            PlayerCharacter.Spawned += OnSpawned;
        }

        private static void OnSpawned(PlayerCharacter player)
        {
            if (!RunMode.IsWalk || player == null) return;
            var session = player.gameObject.AddComponent<WalkSession>();
            session._health = player.Health;
            session._health.Damaged += session.Recover;
            session._rest = FindFirstObjectByType<HideoutRest>();
            if (session._rest != null) session._rest.enabled = false;
        }

        // All world-ready callbacks have finished before Start, regardless of subscription order.
        private void Start()
        {
            var director = OnoDirector.Instance;
            if (director == null) return;
            director.enabled = false;
            Destroy(director.gameObject);
        }

        // Health publishes damage before deciding whether the player died.
        private void Recover(DamageInfo damage) => _health.Restore(_health.Max);

        private void OnDestroy()
        {
            if (_health != null) _health.Damaged -= Recover;
            if (_rest != null) _rest.enabled = true;
        }
    }
}
