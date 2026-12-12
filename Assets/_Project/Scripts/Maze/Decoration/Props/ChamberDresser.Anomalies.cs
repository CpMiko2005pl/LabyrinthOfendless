using LabyrinthOfEndless.Maze.Generation;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Decoration.Props
{
    public sealed partial class ChamberDresser
    {
        private void DressAnomaly(Chamber room)
        {
            if (room.Anomaly == AnomalyKind.Untouched)
            {
                // Three matching pairs. The fourth wall carries the only exit.
                foreach (Vector2 inward in new[] { Vector2.right, Vector2.left, Vector2.up })
                {
                    Vector2 middle = _layout.Center - inward * (_layout.Size.x * 0.5f - 0.005f);
                    Vector2 along = new Vector2(inward.y, -inward.x);
                    for (int sign = -1; sign <= 1; sign += 2)
                        MountOnWall(PropKind.WallTorch, middle + along * (sign * 2.5f), inward,
                            TorchHeight, 1f, true, room.Index, false);
                }
                return;
            }

            // Replay the real home layout, including clearance around the original wake node,
            // ground cover checks, rotations, buried stones and individual prop seeds.
            RegionData home = RegionGenerator.Generate(_region.WorldSeed, _region.Settings);
            var original = new ChamberDresser(home);
            original.Dress(home.StartChamber);
            bool mirror = room.Anomaly == AnomalyKind.Mirrored;
            foreach (PropPlacement prop in original._props)
            {
                Vector3 offset = prop.Position - home.StartChamber.WorldCenter;
                Quaternion rotation = prop.Rotation;
                Vector3 scale = prop.Scale;
                if (mirror)
                {
                    offset.x = -offset.x;
                    rotation = new Quaternion(rotation.x, -rotation.y, -rotation.z, rotation.w);
                    scale.x = -scale.x;
                }
                Vector3 position = room.WorldCenter + offset;
                PropFootprint footprint = PropFootprint.FromBox(position, rotation, prop.Size);
                _props.Add(new PropPlacement(prop.Kind, room.Index, position, rotation, scale,
                    prop.Size, footprint, prop.Solid, prop.Lit, prop.Seed));
                _taken.Add(footprint);
            }

            if (!mirror) return;
            // A single doorway makes the arrival direction unambiguous, even after re-entry.
            Vector2 door = _layout.Doors[0].Edge;
            Vector3 target = new Vector3(door.x, 0f, door.y);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 basePoint = room.WorldCenter + new Vector3(side * 2.6f, 0f, -1.65f);
                for (int step = 0; step < 5; step++)
                {
                    Vector3 point = basePoint + Vector3.forward * (step * 0.65f);
                    if (FaceDoor(PropKind.Statue, point, target, 0.8f)) break;
                }
            }
            for (int i = -3; i <= 3; i++)
            {
                float x = i * 0.61f;
                FaceDoor(PropKind.Skull, room.WorldCenter + new Vector3(x, 0f, 1.4f - x * x * 0.16f), target, 1.1f);
            }
        }

        private bool FaceDoor(PropKind kind, Vector3 point, Vector3 target, float scale)
        {
            Vector3 direction = target - point;
            return TryAdd(kind, point, Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg, scale);
        }
    }
}
