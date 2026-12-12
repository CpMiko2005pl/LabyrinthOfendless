using System.Collections.Generic;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Generation
{
    /// <summary>
    /// Step 1 of generation: lays out the chambers. In the home region the start chamber goes
    /// on the south edge, clear of the south gate; then the great courtyard near the middle,
    /// then the ordinary chambers from the largest to the smallest. Chambers keep at least one
    /// node between each other and the border, so the nodes at the gates are always corridor.
    /// </summary>
    internal static class ChamberPlacer
    {
        // Region pitch is 384 m. Row 16 begins at 6144 m from the southern boundary.
        private const int FirstAnomalyRow = 16;
        private const int StartChamberSize = 2;
        private const int BorderMargin = 1;
        private const int Spacing = 1;
        private const int AttemptsPerSize = 60;

        private static readonly ChamberKind[] s_fillKinds =
        {
            ChamberKind.Courtyard, ChamberKind.Garden, ChamberKind.Rubble, ChamberKind.Cistern, ChamberKind.Camp,
        };

        public static void Place(RegionDraft draft, ref MazeRandom rng)
        {
            RegionSettings settings = draft.Settings;

            if (draft.IsHome)
            {
                PlaceStart(draft, ref rng);
            }

            PlaceGreatCourtyard(draft, ref rng);

            int target = rng.Range(settings.MinChambers, settings.MaxChambers + 1);
            var sizes = new List<Vector2Int>(target);
            for (int i = 0; i < target; i++)
            {
                int width = rng.Range(settings.MinChamberSize, settings.MaxChamberSize + 1);
                int height = Mathf.Clamp(width + rng.Range(-2, 3), settings.MinChamberSize, settings.MaxChamberSize);
                sizes.Add(new Vector2Int(width, height));
            }

            SortByAreaDescending(sizes);

            // Kinds cycle through a shuffled order, so every kind gets large and small chambers.
            var kinds = (ChamberKind[])s_fillKinds.Clone();
            for (int i = kinds.Length - 1; i > 0; i--)
            {
                int j = rng.Range(0, i + 1);
                ChamberKind swap = kinds[i];
                kinds[i] = kinds[j];
                kinds[j] = swap;
            }

            for (int i = 0; i < sizes.Count; i++)
            {
                TryPlace(draft, ref rng, kinds[i % kinds.Length], sizes[i].x, sizes[i].y, settings.MinChamberSize);
            }

#if UNITY_EDITOR
            if (draft.IsHome && draft.Settings.PreviewAnomalies)
            {
                // Consume only the draft copy. Replaying the original home must never recurse.
                draft.Settings.PreviewAnomalies = false;
                var preview = new MazeRandom(draft.Seed, 0x414C);
                PlaceAnomaly(draft, ref preview, AnomalyKind.Twin);
                PlaceAnomaly(draft, ref preview, AnomalyKind.Untouched);
                PlaceAnomaly(draft, ref preview, AnomalyKind.Mirrored);
            }
#endif
            if (draft.Coordinates.y >= FirstAnomalyRow)
            {
                var anomaly = new MazeRandom(draft.Seed, 0x414C);
                if (anomaly.Chance(0.29f))
                    PlaceAnomaly(draft, ref anomaly, (AnomalyKind)anomaly.Range(1, 4));
            }
        }

        private static void PlaceAnomaly(RegionDraft draft, ref MazeRandom rng, AnomalyKind kind)
        {
            if (!TryPlace(draft, ref rng, ChamberKind.Anomaly, StartChamberSize, StartChamberSize, StartChamberSize))
                return;

            Chamber room = draft.Chambers[draft.Chambers.Count - 1];
            room.Anomaly = kind;
            if (kind == AnomalyKind.Twin || kind == AnomalyKind.Mirrored)
            {
                // Replay the original (unshifted) awakening. The north door is in the
                // same column as the wake point, reflected for the reversed room.
                RegionData home = RegionGenerator.Generate(draft.WorldSeed, draft.Settings);
                int column = home.StartNode.x - home.StartChamber.X;
                if (kind == AnomalyKind.Mirrored) column = room.Width - 1 - column;
                room.WakeNode = new Vector2Int(room.X + column, room.Y);
            }
        }

        private static void PlaceStart(RegionDraft draft, ref MazeRandom rng)
        {
            int size = Mathf.Min(StartChamberSize, draft.NodesX - 2);
            int spread = draft.NodesX / 8;
            int x = draft.NodesX / 2 - size / 2 + rng.Range(-spread, spread + 1);
            x = Mathf.Clamp(x, BorderMargin, draft.NodesX - size - BorderMargin);

            // The south gate keeps its own corridor: the chamber stands at least one node aside.
            int gate = draft.Gates[(int)MazeDirection.South].x;
            if (gate >= x - 1 && gate <= x + size)
            {
                int east = gate + 2;
                int west = gate - size - 1;
                bool eastFits = east + size <= draft.NodesX - BorderMargin;
                bool westFits = west >= BorderMargin;
                if (eastFits && (x >= gate || !westFits))
                {
                    x = east;
                }
                else if (westFits)
                {
                    x = west;
                }
            }

            Add(draft, ChamberKind.Start, new RectInt(x, 0, size, size));
        }

        private static void PlaceGreatCourtyard(RegionDraft draft, ref MazeRandom rng)
        {
            RegionSettings settings = draft.Settings;
            int limitX = draft.NodesX - 2 * BorderMargin - 2;
            int limitY = draft.NodesY - 2 * BorderMargin - StartChamberSize - 2;
            int width = Mathf.Min(rng.Range(settings.GreatCourtyardMinSize, settings.GreatCourtyardMaxSize + 1), limitX);
            int height = Mathf.Min(rng.Range(settings.GreatCourtyardMinSize, settings.GreatCourtyardMaxSize + 1), limitY);
            if (width < 2 || height < 2)
            {
                return;
            }

            // Keep it in the central part of the region, where every route can brush past it.
            int bandX = draft.NodesX / 5;
            int bandY = draft.NodesY / 5;
            int minX = Mathf.Max(BorderMargin, bandX);
            int maxX = Mathf.Min(draft.NodesX - width - BorderMargin, draft.NodesX - width - bandX);
            int minY = Mathf.Max(BorderMargin, bandY);
            int maxY = Mathf.Min(draft.NodesY - height - BorderMargin, draft.NodesY - height - bandY);
            if (maxX < minX)
            {
                minX = BorderMargin;
                maxX = draft.NodesX - width - BorderMargin;
            }

            if (maxY < minY)
            {
                minY = BorderMargin;
                maxY = draft.NodesY - height - BorderMargin;
            }

            for (int attempt = 0; attempt < AttemptsPerSize; attempt++)
            {
                int x = rng.Range(minX, maxX + 1);
                int y = rng.Range(minY, maxY + 1);
                if (Fits(draft, x, y, width, height))
                {
                    Add(draft, ChamberKind.Courtyard, new RectInt(x, y, width, height));
                    return;
                }
            }
        }

        private static bool TryPlace(RegionDraft draft, ref MazeRandom rng, ChamberKind kind, int width, int height, int smallest)
        {
            while (true)
            {
                int maxX = draft.NodesX - width - BorderMargin;
                int maxY = draft.NodesY - height - BorderMargin;
                if (maxX >= BorderMargin && maxY >= BorderMargin)
                {
                    for (int attempt = 0; attempt < AttemptsPerSize; attempt++)
                    {
                        int x = rng.Range(BorderMargin, maxX + 1);
                        int y = rng.Range(BorderMargin, maxY + 1);
                        if (Fits(draft, x, y, width, height))
                        {
                            Add(draft, kind, new RectInt(x, y, width, height));
                            return true;
                        }
                    }
                }

                // No room for this size: try a smaller chamber before giving up.
                if (width <= smallest && height <= smallest)
                {
                    return false;
                }

                width = Mathf.Max(smallest, width - 1);
                height = Mathf.Max(smallest, height - 1);
            }
        }

        private static bool Fits(RegionDraft draft, int x, int y, int width, int height)
        {
            if (x < 0 || y < 0 || x + width > draft.NodesX || y + height > draft.NodesY)
            {
                return false;
            }

            for (int i = 0; i < draft.Chambers.Count; i++)
            {
                Chamber other = draft.Chambers[i];
                bool apartX = x >= other.XMax + Spacing || x + width + Spacing <= other.X;
                bool apartY = y >= other.YMax + Spacing || y + height + Spacing <= other.Y;
                if (!apartX && !apartY)
                {
                    return false;
                }
            }

            return true;
        }

        private static void Add(RegionDraft draft, ChamberKind kind, RectInt nodes)
        {
            int index = draft.Chambers.Count;
            draft.Chambers.Add(new Chamber(index, kind, nodes));
            for (int y = nodes.yMin; y < nodes.yMax; y++)
            {
                for (int x = nodes.xMin; x < nodes.xMax; x++)
                {
                    draft.ChamberIndex[draft.NodeIndex(x, y)] = (short)index;
                }
            }
        }

        // Insertion sort: stable, so equal areas keep the order in which they were drawn.
        private static void SortByAreaDescending(List<Vector2Int> sizes)
        {
            for (int i = 1; i < sizes.Count; i++)
            {
                Vector2Int item = sizes[i];
                int area = item.x * item.y;
                int j = i - 1;
                while (j >= 0 && sizes[j].x * sizes[j].y < area)
                {
                    sizes[j + 1] = sizes[j];
                    j--;
                }

                sizes[j + 1] = item;
            }
        }
    }
}
