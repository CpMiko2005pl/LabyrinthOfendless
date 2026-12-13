using System.Collections.Generic;
using System.Diagnostics;
using LabyrinthOfEndless.Maze.Building;
using LabyrinthOfEndless.Maze.Decoration.Props;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Landmarks;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Runtime
{
    /// <summary>
    /// Everything the world knows about one region before any of it is built: the generated
    /// data, the planned chamber dressing and the landmarks. Made in one go, usually on a worker thread,
    /// from the world seed and the region's coordinates alone.
    /// </summary>
    public sealed class RegionBundle
    {
        private FragmentMeshBuilder _mainBuilder;

        private RegionBundle(RegionData region, RegionDressing dressing, List<Landmark> landmarks, double milliseconds)
        {
            Region = region;
            Dressing = dressing;
            Landmarks = landmarks;
            GenerationMilliseconds = milliseconds;
            WorkerBuilder = new FragmentMeshBuilder(region, dressing);
        }

        public RegionData Region { get; }

        public RegionDressing Dressing { get; }

        /// <summary>What rises above the walls of the region; shown as soon as the region is known.</summary>
        public IReadOnlyList<Landmark> Landmarks { get; }

        public Vector2Int Coordinates => Region.Coordinates;

        /// <summary>How many times the Shift has rebuilt the region; see <see cref="RegionData.Version"/>.</summary>
        public int Version => Region.Version;

        /// <summary>Time it took to generate the region and plan its dressing.</summary>
        public double GenerationMilliseconds { get; }

        /// <summary>Fragments of the region the world holds or is making right now.</summary>
        public int FragmentCount { get; internal set; }

        /// <summary>Fills fragment meshes on the streaming thread; never used elsewhere.</summary>
        internal FragmentMeshBuilder WorkerBuilder { get; }

        /// <summary>Fills fragment meshes on the main thread, for fragments that cannot wait.</summary>
        internal FragmentMeshBuilder MainBuilder => _mainBuilder ??= new FragmentMeshBuilder(Region, Dressing);

        /// <summary>
        /// Props and great trees stand on the dry floor (height 0): where the region has
        /// standing water, the ground under each of them stays dry, a hummock in the marsh.
        /// </summary>
        public static void KeepDryUnder(RegionData region, RegionDressing dressing, List<Landmark> landmarks)
        {
            Lands.RegionWater water = region.Water;
            if (water == null)
            {
                return;
            }

            IReadOnlyList<PropPlacement> props = dressing.Props;
            for (int i = 0; i < props.Count; i++)
            {
                PropFootprint footprint = props[i].Footprint;
                water.KeepDry(footprint.Center.x, footprint.Center.y, footprint.BoundingRadius);
            }

            for (int i = 0; i < landmarks.Count; i++)
            {
                Landmark landmark = landmarks[i];
                if (!landmark.IsTower)
                {
                    water.KeepDry(landmark.Position.x, landmark.Position.z, landmark.Width * 0.5f + 0.5f);
                }
            }
        }

        /// <summary>Generates a region and plans its dressing. Safe to call from any thread.</summary>
        public static RegionBundle Generate(int worldSeed, Vector2Int coordinates, RegionSettings settings)
        {
            return Generate(worldSeed, coordinates, 0, settings);
        }

        /// <summary>Generates one version of a region and plans its dressing. Safe to call from any thread.</summary>
        public static RegionBundle Generate(int worldSeed, Vector2Int coordinates, int version, RegionSettings settings)
        {
            var watch = Stopwatch.StartNew();
            RegionData region = RegionGenerator.Generate(worldSeed, coordinates, version, settings);
            RegionDressing dressing = ChamberDresser.Plan(region);
            if (region.Land == Core.LandKind.HunterQuarter)
            {
                var sources = new List<Vector3>();
                foreach (var prop in dressing.Props)
                    if (prop.Lit && (prop.Kind == PropKind.FirePit || prop.Kind == PropKind.HunterWatch ||
                        prop.Kind == PropKind.Brazier || prop.Kind == PropKind.WallTorch))
                        sources.Add(prop.Position + prop.Rotation * Vector3.up * prop.Size.y);
                region.SootSources = sources;
            }
            List<Landmark> landmarks = LandmarkPlanner.Plan(region);
            KeepDryUnder(region, dressing, landmarks);
            return new RegionBundle(region, dressing, landmarks, watch.Elapsed.TotalMilliseconds);
        }
    }
}
