using System;
using LabyrinthOfEndless.Core;
using UnityEngine;

namespace LabyrinthOfEndless.Environment
{
    /// <summary>
    /// Where the rain stops before it reaches the ground: for every square metre around the
    /// camera, the height of the first stone a drop falling from the sky would hit. Over a
    /// corridor that is the floor; under the roof of a hideout, the arch of a gate or the
    /// lintel of a door it is the stone above, so Labyrinth/Rain draws no drops beneath it.
    /// <para>
    /// The heights live in a small texture laid out as a ring over the scene (a cell's place
    /// is its world cell modulo <see cref="Size"/>), so when the camera moves only the cells
    /// that come into reach are measured again, nearest first, a few rays a frame. A cell is
    /// open sky until it has been measured. Each cell takes the lowest of four rays, so a
    /// cell only half under a roof keeps its rain.
    /// </para>
    /// </summary>
    internal sealed class RainOcclusion : IDisposable
    {
        /// <summary>Cells along each side of the map; it reaches half of this, in metres, from the camera.</summary>
        public const int Size = 32;

        /// <summary>Side of one cell, metres.</summary>
        public const float CellSize = 1f;

        /// <summary>Height of a cell under open sky, or one not measured yet.</summary>
        public const float Open = -10000f;

        // The rays start this high above the camera and reach this far down.
        private const float CastAbove = 14f;
        private const float CastLength = 40f;

        // The four rays of a cell, this far from its centre (in cells), toward its corners.
        private const float Probe = 0.3f;

        // Cells measured a frame: steadily, after a jump (the start, an origin shift), and
        // again as a slow sweep, so a door or a fallen block is picked up within seconds.
        private const int SteadyCells = 8;
        private const int BurstCells = 96;
        private const int RefreshCells = 3;

        private const int CellCount = Size * Size;
        private const int Unowned = int.MinValue;

        private static readonly int s_texture = Shader.PropertyToID("_RainOcclusion");
        private static readonly int s_params = Shader.PropertyToID("_RainOcclusionParams");
        private static int[] s_order;

        private readonly float[] _heights = new float[CellCount];
        private readonly int[] _ownerX = new int[CellCount];
        private readonly int[] _ownerZ = new int[CellCount];
        private readonly bool[] _pending = new bool[CellCount];
        private readonly Texture2D _texture;
        private int _pendingCount;
        private int _sweep;
        private bool _dirty;

        public RainOcclusion()
        {
            _texture = new Texture2D(Size, Size, TextureFormat.RFloat, false, true)
            {
                name = "LabyrinthRainOcclusion",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat,
                hideFlags = HideFlags.HideAndDontSave,
            };
            Invalidate();
            Upload();
        }

        /// <summary>Cells still waiting to be measured.</summary>
        public int Pending => _pendingCount;

        /// <summary>Hands the map to a material of Labyrinth/Rain.</summary>
        public void Bind(Material material)
        {
            if (material == null)
            {
                return;
            }

            material.SetTexture(s_texture, _texture);
            material.SetVector(s_params, new Vector4(1f / CellSize, Size, 0f, 0f));
        }

        /// <summary>Forgets every cell, for example when the world has moved under the camera.</summary>
        public void Invalidate()
        {
            for (int i = 0; i < CellCount; i++)
            {
                _heights[i] = Open;
                _ownerX[i] = Unowned;
                _ownerZ[i] = Unowned;
                _pending[i] = false;
            }

            _pendingCount = 0;
            _dirty = true;
        }

        /// <summary>The place in the map of the world cell (<paramref name="x"/>, <paramref name="z"/>).</summary>
        public static int SlotOf(int x, int z)
        {
            return Wrap(z) * Size + Wrap(x);
        }

        /// <summary>Takes in the cells around <paramref name="eye"/> and measures some of them.</summary>
        public void Update(Vector3 eye)
        {
            int[] order = Order();
            int centreX = Mathf.FloorToInt(eye.x / CellSize);
            int centreZ = Mathf.FloorToInt(eye.z / CellSize);

            // Claim the cells that have come into reach, nearest first.
            for (int i = 0; i < CellCount; i++)
            {
                int x = centreX + order[i] % Size - Size / 2;
                int z = centreZ + order[i] / Size - Size / 2;
                int slot = SlotOf(x, z);
                if (_ownerX[slot] == x && _ownerZ[slot] == z)
                {
                    continue;
                }

                _ownerX[slot] = x;
                _ownerZ[slot] = z;
                if (_heights[slot] != Open)
                {
                    _heights[slot] = Open;
                    _dirty = true;
                }

                if (!_pending[slot])
                {
                    _pending[slot] = true;
                    _pendingCount++;
                }
            }

            // A hideout's roof is collided only from below, where the player stands under it; a
            // drop comes from above. Back faces count for these rays only.
            bool backfaces = Physics.queriesHitBackfaces;
            Physics.queriesHitBackfaces = true;
            int budget = _pendingCount > CellCount / 4 ? BurstCells : SteadyCells;
            for (int i = 0; i < CellCount && budget > 0 && _pendingCount > 0; i++)
            {
                int x = centreX + order[i] % Size - Size / 2;
                int z = centreZ + order[i] / Size - Size / 2;
                int slot = SlotOf(x, z);
                if (!_pending[slot])
                {
                    continue;
                }

                Measure(slot, x, z, eye.y);
                _pending[slot] = false;
                _pendingCount--;
                budget--;
            }

            for (int i = 0; i < RefreshCells; i++)
            {
                _sweep = (_sweep + 1) % CellCount;
                int slot = _sweep;
                if (!_pending[slot] && _ownerX[slot] != Unowned)
                {
                    Measure(slot, _ownerX[slot], _ownerZ[slot], eye.y);
                }
            }

            Physics.queriesHitBackfaces = backfaces;

            Upload();
        }

        /// <summary>The height stored for the world cell under <paramref name="position"/>, or <see cref="Open"/>.</summary>
        public float HeightAt(Vector3 position)
        {
            int x = Mathf.FloorToInt(position.x / CellSize);
            int z = Mathf.FloorToInt(position.z / CellSize);
            int slot = SlotOf(x, z);
            return _ownerX[slot] == x && _ownerZ[slot] == z ? _heights[slot] : Open;
        }

        public void Dispose()
        {
            WeatherResources.Release(_texture);
        }

        private void Measure(int slot, int x, int z, float eyeY)
        {
            var world = Maze.Runtime.MazeWorld.Instance;
            var point = new Vector3((x + 0.5f) * CellSize, eyeY, (z + 0.5f) * CellSize);
            if (world != null && world.IsReady)
            {
                var region = world.Streamer.GetBundle(world.RegionAt(point))?.Region;
                if (region != null)
                {
                    Vector2Int tile = region.WorldToTile(point);
                    if (region.IsUntouchedTile(tile.x, tile.y))
                    {
                        _heights[slot] = eyeY + CastAbove;
                        _dirty = true;
                        return;
                    }
                }
            }

            float top = eyeY + CastAbove;
            float lowest = float.MaxValue;
            for (int corner = 0; corner < 4; corner++)
            {
                float px = (x + 0.5f + ((corner & 1) == 0 ? -Probe : Probe)) * CellSize;
                float pz = (z + 0.5f + ((corner & 2) == 0 ? -Probe : Probe)) * CellSize;
                if (!Physics.Raycast(new Vector3(px, top, pz), Vector3.down, out RaycastHit hit, CastLength,
                        GameLayers.GroundMask | GameLayers.WallMask, QueryTriggerInteraction.Ignore))
                {
                    lowest = Open;
                    break;
                }

                lowest = Mathf.Min(lowest, hit.point.y);
            }

            if (_heights[slot] != lowest)
            {
                _heights[slot] = lowest;
                _dirty = true;
            }
        }

        private void Upload()
        {
            if (!_dirty || _texture == null)
            {
                return;
            }

            _texture.SetPixelData(_heights, 0);
            _texture.Apply(false, false);
            _dirty = false;
        }

        private static int Wrap(int value)
        {
            int wrapped = value % Size;
            return wrapped < 0 ? wrapped + Size : wrapped;
        }

        // The cells of the window sorted by distance from its middle (as x + z * Size).
        private static int[] Order()
        {
            if (s_order != null)
            {
                return s_order;
            }

            var order = new int[CellCount];
            var distance = new float[CellCount];
            for (int i = 0; i < CellCount; i++)
            {
                order[i] = i;
                float dx = i % Size - Size / 2 + 0.5f;
                float dz = i / Size - Size / 2 + 0.5f;
                distance[i] = dx * dx + dz * dz;
            }

            Array.Sort(distance, order);
            s_order = order;
            return order;
        }
    }
}
