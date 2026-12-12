namespace LabyrinthOfEndless.Editor.World
{
    /// <summary>
    /// The files of one scanned CC0 material under Assets/_Project/Textures and the name of
    /// the mask packed from them.
    /// </summary>
    internal sealed class WorldScan
    {
        private WorldScan()
        {
        }

        /// <summary>Short name, used for the packed mask and in the report.</summary>
        public string Name { get; private set; }

        public string ColorPath { get; private set; }

        public string NormalPath { get; private set; }

        public string OcclusionPath { get; private set; }

        public int OcclusionChannel { get; private set; }

        public string RoughnessPath { get; private set; }

        public int RoughnessChannel { get; private set; }

        public string HeightPath { get; private set; }

        /// <summary>Real size of one repeat of the scan, in metres.</summary>
        public float MetresPerTile { get; private set; }

        public string MaskPath => WorldMaterialBuilder.TextureFolder + "/T_" + Name + WorldMaskPacker.MaskSuffix + ".png";

        /// <summary>A Poly Haven set: colour, nor_gl, arm (occlusion in r, roughness in g) and height.</summary>
        public static WorldScan PolyHaven(string group, string name, float metresPerTile, string color = "diff", string height = "disp")
        {
            string prefix = WorldMaterialBuilder.ScanRoot + "/" + group + "/" + name + "/" + name + "_";
            return new WorldScan
            {
                Name = name,
                ColorPath = prefix + color + "_2k.jpg",
                NormalPath = prefix + "nor_gl_2k.jpg",
                OcclusionPath = prefix + "arm_2k.jpg",
                OcclusionChannel = 0,
                RoughnessPath = prefix + "arm_2k.jpg",
                RoughnessChannel = 1,
                HeightPath = prefix + height + "_2k.jpg",
                MetresPerTile = metresPerTile,
            };
        }

        /// <summary>An ambientCG set: every map in its own file.</summary>
        public static WorldScan AmbientCg(string group, string name, float metresPerTile)
        {
            string prefix = WorldMaterialBuilder.ScanRoot + "/" + group + "/" + name + "/" + name + "_2K-JPG_";
            return new WorldScan
            {
                Name = name,
                ColorPath = prefix + "Color.jpg",
                NormalPath = prefix + "NormalGL.jpg",
                OcclusionPath = prefix + "AmbientOcclusion.jpg",
                OcclusionChannel = 0,
                RoughnessPath = prefix + "Roughness.jpg",
                RoughnessChannel = 0,
                HeightPath = prefix + "Displacement.jpg",
                MetresPerTile = metresPerTile,
            };
        }
    }
}
