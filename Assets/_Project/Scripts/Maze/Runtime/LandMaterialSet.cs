using System.Collections.Generic;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Maze.Lands;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Runtime
{
    /// <summary>
    /// The wall, ground and water materials of every land: the world's own materials for the
    /// Overgrown Walls, and for every other land a copy changed by its <see cref="LandProfile"/>
    /// (same shader, other numbers, so the SRP Batcher still draws them in one go). A land with
    /// standing water starts its ground from the wet ground material (other mud and dirt
    /// scans), a dry land from the dry ground material (dry leaf litter and twiggy soil).
    /// Copies are made the first time a land is asked for and destroyed with the set.
    /// </summary>
    internal sealed class LandMaterialSet
    {
        private readonly Material _wall;
        private readonly Material _ground;
        private readonly Material _water;
        private readonly Material _wetGround;
        private readonly Material _dryGround;
        private readonly Material _ashGround;
        private readonly Material[] _walls = new Material[LandMap.Count];
        private readonly Material[] _grounds = new Material[LandMap.Count];
        private readonly Material[] _waters = new Material[LandMap.Count];
        private readonly List<Material> _owned = new List<Material>(6);

        /// <param name="wetGround">Ground the lands with standing water start from; null: <paramref name="ground"/>.</param>
        /// <param name="dryGround">Ground the dry lands start from; null: <paramref name="ground"/>.</param>
        /// <param name="ashGround">Ground the ash land (Popielisko) starts from; null: the dry ground.</param>
        public LandMaterialSet(Material wall, Material ground, Material water, Material wetGround = null, Material dryGround = null, Material ashGround = null)
        {
            _wall = wall;
            _ground = ground;
            _water = water;
            _wetGround = wetGround;
            _dryGround = dryGround;
            _ashGround = ashGround;
        }

        public Material Wall(LandKind land)
        {
            int index = (int)land;
            if (_walls[index] == null)
            {
                LandProfile profile = LandProfiles.Of(land);
                _walls[index] = ReferenceEquals(profile, LandProfiles.Overgrown) || _wall == null ? _wall : Copy(_wall, land, profile.ApplyToWall);
            }

            return _walls[index];
        }

        public Material Ground(LandKind land)
        {
            int index = (int)land;
            if (_grounds[index] == null)
            {
                LandProfile profile = LandProfiles.Of(land);
                Material source = profile.HasStandingWater && _wetGround != null ? _wetGround
                    : profile.UsesAshGround && _ashGround != null ? _ashGround
                    : profile.UsesDryGround && _dryGround != null ? _dryGround
                    : _ground;
                _grounds[index] = ReferenceEquals(profile, LandProfiles.Overgrown) || source == null ? source : Copy(source, land, profile.ApplyToGround);
            }

            return _grounds[index];
        }

        /// <summary>The material of the standing water of a land; null for a land without any.</summary>
        public Material Water(LandKind land)
        {
            int index = (int)land;
            LandProfile profile = LandProfiles.Of(land);
            if (!profile.HasStandingWater || _water == null)
            {
                return null;
            }

            if (_waters[index] == null)
            {
                _waters[index] = Copy(_water, land, profile.ApplyToWater);
            }

            return _waters[index];
        }

        public void Release()
        {
            for (int i = 0; i < _owned.Count; i++)
            {
                if (_owned[i] != null)
                {
                    if (Application.isPlaying)
                    {
                        Object.Destroy(_owned[i]);
                    }
                    else
                    {
                        Object.DestroyImmediate(_owned[i]);
                    }
                }
            }

            _owned.Clear();
            System.Array.Clear(_walls, 0, _walls.Length);
            System.Array.Clear(_grounds, 0, _grounds.Length);
            System.Array.Clear(_waters, 0, _waters.Length);
        }

        private Material Copy(Material source, LandKind land, System.Action<Material> change)
        {
            var copy = new Material(source)
            {
                name = source.name + " (" + land + ")",
                hideFlags = HideFlags.DontSave,
            };
            change(copy);
            _owned.Add(copy);
            return copy;
        }
    }
}
