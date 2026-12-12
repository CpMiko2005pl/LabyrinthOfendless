namespace LabyrinthOfEndless.Maze.Lands
{
    /// <summary>
    /// How thickly a forest land fills its corridors and chambers with dead trees, fallen trunks,
    /// stumps, dry branches and roots that burst the walls (planned by ChamberDresser.Forest). Chances
    /// are per corridor node or per wall face as noted. Treat an instance as read-only: worker
    /// threads read it.
    /// </summary>
    public sealed class ForestDressing
    {
        /// <summary>Chance that a corridor node grows a standing dead tree through its paving.</summary>
        public float CorridorTree { get; set; } = 0.3f;

        /// <summary>Chance that a straight corridor node has a heavy trunk fallen along one wall (thin logs lie across, see GroundWood).</summary>
        public float FallenTrunk { get; set; } = 0.05f;

        /// <summary>Chance that a corridor node has a thin log, a stump or a heap of branches.</summary>
        public float GroundWood { get; set; } = 0.12f;

        /// <summary>Chance that a wall face beside a corridor node is burst by roots.</summary>
        public float WallRoots { get; set; } = 0.05f;

        /// <summary>Standing dead trees in a chamber per 100 m² of its floor (planted in groups of two to four).</summary>
        public float ChamberTreesPer100 { get; set; } = 1.2f;

        /// <summary>Great root masses in a chamber (at its walls), at most.</summary>
        public int ChamberRootMasses { get; set; } = 2;

        /// <summary>Extra chance of roots and trees within two nodes of a place where an enemy may start (cover for them).</summary>
        public float NearEnemyBoost { get; set; } = 2.2f;
    }
}
