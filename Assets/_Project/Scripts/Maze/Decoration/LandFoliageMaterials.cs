using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Maze.Lands;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Decoration
{
    /// <summary>
    /// The foliage materials of every land: the built ones for a land whose plants are alive,
    /// and for a land with <see cref="LandProfile.FoliageDryness"/> a copy of each turned dry and
    /// brown (same shader, other numbers, so the SRP Batcher still draws them in one go). Copies
    /// are made the first time a land is asked for and destroyed with the set. Main thread only.
    /// </summary>
    internal sealed class LandFoliageMaterials
    {
        public const int PartCount = 4;

        private readonly Material[] _source = new Material[PartCount];
        private readonly Material[][] _lands = new Material[LandMap.Count][];

        public LandFoliageMaterials(FoliageVisualSettings settings)
        {
            _source[0] = settings.IvyMaterial;
            _source[1] = settings.GrassMaterial;
            _source[2] = settings.FernMaterial;
            _source[3] = settings.ReedMaterial;
        }

        /// <summary>The material of a part (0 ivy, 1 grass, 2 ferns, 3 reeds) in a land; null when there is none.</summary>
        public Material Get(LandKind land, int part)
        {
            int index = (int)land;
            if (index < 0 || index >= _lands.Length)
            {
                return _source[part];
            }

            Material[] set = _lands[index];
            if (set == null)
            {
                set = _lands[index] = new Material[PartCount];
                LandProfile profile = LandProfiles.Of(land);
                for (int i = 0; i < PartCount; i++)
                {
                    if (_source[i] == null || profile.FoliageDryness <= 0f)
                    {
                        set[i] = _source[i];
                        continue;
                    }

                    var copy = new Material(_source[i])
                    {
                        name = _source[i].name + " (" + land + ")",
                        hideFlags = HideFlags.DontSave,
                    };
                    profile.ApplyToFoliage(copy, i);
                    set[i] = copy;
                }
            }

            return set[part];
        }

        public void Release()
        {
            for (int l = 0; l < _lands.Length; l++)
            {
                Material[] set = _lands[l];
                if (set == null)
                {
                    continue;
                }

                for (int i = 0; i < PartCount; i++)
                {
                    if (set[i] != null && set[i] != _source[i])
                    {
                        if (Application.isPlaying)
                        {
                            Object.Destroy(set[i]);
                        }
                        else
                        {
                            Object.DestroyImmediate(set[i]);
                        }
                    }
                }

                _lands[l] = null;
            }
        }
    }
}
