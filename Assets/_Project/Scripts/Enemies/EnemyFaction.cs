namespace LabyrinthOfEndless.Enemies
{
    /// <summary>
    /// Who an enemy belongs to (DESIGN.md 5). Factions are hostile to each other and to the player;
    /// members of the same faction do not fight one another.
    /// </summary>
    public enum EnemyFaction
    {
        /// <summary>Lone lost humans. Hostile to everyone.</summary>
        Lost = 0,

        /// <summary>Organised hunters who work in pairs. Hostile to the Lost and to the player.</summary>
        Hunter = 1,

        /// <summary>The sect that worships the labyrinth (Scripts/Cultists): processions with torches; takes the player alive.</summary>
        Cultist = 2,
    }
}
