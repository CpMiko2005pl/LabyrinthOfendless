using System.Collections.Generic;
using System;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Runtime;
using LabyrinthOfEndless.Player;
using UnityEngine;

namespace LabyrinthOfEndless.Map
{
    public sealed class Sketchbook : MonoBehaviour
    {
        public static event Action SegmentAdded;

        public const int PageLimit = 8;
        public List<SketchPage> Pages { get; } = new(PageLimit);
        public int Revision { get; private set; }
        private SketchPage _page;
        private Vector2Int _previous;
        private Vector3 _sample;
        private bool _sampled;
        private bool _placing;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetAudioEvents() => SegmentAdded = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            PlayerCharacter.Spawned -= Attach;
            PlayerCharacter.Spawned += Attach;
        }

        private static void Attach(PlayerCharacter player)
        {
            player.gameObject.AddComponent<Sketchbook>();
            player.gameObject.AddComponent<HeldSketchbook>();
            player.gameObject.AddComponent<SketchCheckpoint>();
        }

        private void OnEnable()
        {
            WorldEvents.RegionChanged += OnRegionChanged;
            WorldEvents.OriginShifted += Shift;
        }

        private void OnDisable()
        {
            WorldEvents.RegionChanged -= OnRegionChanged;
            WorldEvents.OriginShifted -= Shift;
        }

        private void OnRegionChanged(RegionChange change) => _sampled = false;

        public void Shift(Vector3 offset) => _sample += offset;

        private void LateUpdate()
        {
            var world = MazeWorld.Instance;
            if (world != null && world.IsReady && world.Region != null)
                Observe(world.Region, transform.position);
        }

        public void Restore(List<SketchPage> pages)
        {
            Pages.Clear();
            Pages.AddRange(pages);
            _page = Pages.Count > 0 ? Pages[Pages.Count - 1] : null;
            _placing = _page != null;
            _sampled = false;
            Revision++;
        }

        public void Observe(RegionData region, Vector3 position)
        {
            if (_placing && _page.region != region.Coordinates) return;
            _placing = false;
            if (_page == null || _page.region != region.Coordinates)
            {
                if (Pages.Count == PageLimit) Pages.RemoveAt(0);
                _page = new SketchPage { region = region.Coordinates, columns = region.NodesX };
                Pages.Add(_page);
                _sampled = false;
                Revision++;
            }

            if (_sampled && (position - _sample).sqrMagnitude < 0.01f) return;
            Vector2Int node = region.WorldToNode(position);
            if (!region.ContainsNode(node.x, node.y)) return;
            _sample = position;
            if (_sampled && node == _previous) return;
            int linkCount = _page.links.Count;
            _page.Visit(region, node, _sampled ? _previous : node, WorldWater.IsInWater(position));
            if (_page.links.Count > linkCount) SegmentAdded?.Invoke();
            _previous = node;
            _sampled = true;
            Revision++;
        }
    }
}
