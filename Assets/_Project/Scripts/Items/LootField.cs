using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Maze.Decoration;
using UnityEngine;

namespace LabyrinthOfEndless.Items
{
    public sealed class LootField : MonoBehaviour
    {
        private void Start()
        {
            var world = WorldEvents.Current;
            if (world == null) return;
            foreach (var spot in world.LootSpots)
                Pickup.Create(transform, spot.Position, (SupplyKind)((spot.Id ^ world.Seed) & 1));

            foreach (var crate in WorldProps.Crates)
                if (Physics.Raycast(crate + Vector3.up, Vector3.down, out var hit, 1f, GameLayers.PropMask))
                    Pickup.Create(transform, hit.point, (SupplyKind)(Mathf.RoundToInt(crate.x * 10) & 1));
        }

        private void OnEnable() => WorldEvents.OriginShifted += Shift;
        private void OnDisable() => WorldEvents.OriginShifted -= Shift;
        private void Shift(Vector3 offset) => transform.position += offset;
        public void Collect(Pickup item) => Destroy(item.gameObject);
    }
}
