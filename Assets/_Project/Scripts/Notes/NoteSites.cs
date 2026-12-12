using System.Collections.Generic;
using LabyrinthOfEndless.Maze.Decoration.Props;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Runtime;
using UnityEngine;

namespace LabyrinthOfEndless.Notes
{
    /// <summary>
    /// Picks the note places of a region: at most <see cref="PerRegion"/>, one of each kind
    /// (a dead end, a camp, bones) the region has. Regions are 384 m across, and a walk
    /// through one passes about one of them every few hundred metres. In the region where the
    /// player wakes, the first page lies in the dead end nearest to the start.
    /// </summary>
    public static class NoteSites
    {
        public const int PerRegion = 3;
        public const int SpotKind = 3;
        private const float DeadEndOffset = 0.85f;
        private const float PropGap = 0.4f;

        public static List<NoteSite> Plan(RegionBundle bundle)
        {
            var sites = new List<NoteSite>(PerRegion);
            RegionData region = bundle.Region;
            uint seed = Mix(unchecked((uint)region.Seed) ^ 0x6E6F7465u);

            var byKind = new NoteSite?[3];
            byKind[0] = DeadEnd(bundle, seed);
            byKind[1] = BesideProp(bundle, NoteSiteKind.Camp, seed);
            byKind[2] = BesideProp(bundle, NoteSiteKind.Bones, seed);

            int first = region.IsHome ? 0 : (int)(seed % 3);
            for (int k = 0; k < 3 && sites.Count < PerRegion; k++)
            {
                var site = byKind[(first + k) % 3];
                if (site.HasValue) sites.Add(site.Value);
            }
            return sites;
        }

        public static long MakeId(Vector2Int region, NoteSiteKind kind, int index)
        {
            return ((long)(region.x & 0xFFFFF) << 44)
                | ((long)(region.y & 0xFFFFF) << 24)
                | ((long)SpotKind << 20)
                | ((long)kind << 16)
                | (uint)(index & 0xFFFF);
        }

        /// <summary>
        /// The id of a place in one version of its region (the Shift rebuilds regions far behind
        /// the player): a rebuilt region has new places, which never count as emptied because a
        /// place of the old layout was. Version 0 gives <see cref="MakeId(Vector2Int, NoteSiteKind, int)"/>.
        /// </summary>
        public static long MakeId(Vector2Int region, NoteSiteKind kind, int index, int version)
        {
            return WorldLayout.VersionedId(MakeId(region, kind, index), version);
        }

        private static NoteSite? DeadEnd(RegionBundle bundle, uint seed)
        {
            RegionData region = bundle.Region;
            IReadOnlyList<Vector2Int> nodes = region.LootNodes;
            if (nodes.Count == 0) return null;
            Vector2Int node = nodes[(int)(seed % (uint)nodes.Count)];
            if (region.IsHome)
            {
                foreach (var candidate in nodes)
                    if ((candidate - region.StartNode).sqrMagnitude < (node - region.StartNode).sqrMagnitude)
                        node = candidate;
            }

            // Loot lies on the middle of the dead end; the page beside it.
            float angle = (Mix(seed ^ (uint)node.x * 73856093u ^ (uint)node.y * 19349663u) % 360u) * Mathf.Deg2Rad;
            Vector3 centre = region.GetNodeCenter(node);
            var candidates = new Vector3[4];
            for (int i = 0; i < candidates.Length; i++)
            {
                float a = angle + i * Mathf.PI * 0.5f;
                candidates[i] = centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * DeadEndOffset;
                candidates[i].y = 0f;
            }

            return new NoteSite(MakeId(region.Coordinates, NoteSiteKind.DeadEnd, node.y * region.NodesX + node.x, region.Version),
                NoteSiteKind.DeadEnd, region.Coordinates, bundle.Dressing.FragmentOf(centre.x, centre.z),
                candidates, angle * Mathf.Rad2Deg * 1.7f);
        }

        private static NoteSite? BesideProp(RegionBundle bundle, NoteSiteKind kind, uint seed)
        {
            IReadOnlyList<PropPlacement> props = bundle.Dressing.Props;
            int chosen = -1;
            uint best = uint.MaxValue;
            for (int i = 0; i < props.Count; i++)
            {
                PropPlacement p = props[i];
                bool match = kind == NoteSiteKind.Camp
                    ? p.Kind == PropKind.Bedroll
                    : p.Kind == PropKind.Skull || p.Kind == PropKind.BonesPile;
                if (!match || p.Position.y < -0.05f) continue;
                if (p.Chamber >= 0 && bundle.Region.Chambers[p.Chamber].Kind == ChamberKind.Anomaly) continue;
                uint rank = Mix(p.Seed ^ seed);
                if (rank < best)
                {
                    best = rank;
                    chosen = i;
                }
            }
            if (chosen < 0) return null;

            PropPlacement prop = props[chosen];
            Vector3 right = prop.Rotation * Vector3.right;
            Vector3 forward = prop.Rotation * Vector3.forward;
            right.y = forward.y = 0f;
            right.Normalize();
            forward.Normalize();
            float halfX = prop.Size.x * 0.5f + PropGap;
            float halfZ = prop.Size.z * 0.5f + PropGap;
            // Beside the long sides first, then off the ends.
            var candidates = new[]
            {
                prop.Position + right * halfX + forward * (prop.Size.z * 0.2f),
                prop.Position - right * halfX - forward * (prop.Size.z * 0.2f),
                prop.Position + forward * halfZ,
                prop.Position - forward * halfZ,
            };
            for (int i = 0; i < candidates.Length; i++) candidates[i].y = 0f;

            float yaw = prop.Rotation.eulerAngles.y + (Mix(prop.Seed) % 50u) - 25f;
            return new NoteSite(MakeId(bundle.Coordinates, kind, chosen, bundle.Version), kind, bundle.Coordinates,
                bundle.Dressing.FragmentOf(prop.Position.x, prop.Position.z), candidates, yaw);
        }

        private static uint Mix(uint x)
        {
            unchecked
            {
                x ^= x >> 16;
                x *= 0x7FEB352Du;
                x ^= x >> 15;
                x *= 0x846CA68Bu;
                x ^= x >> 16;
                return x;
            }
        }
    }
}
