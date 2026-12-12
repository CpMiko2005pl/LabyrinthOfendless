namespace LabyrinthOfEndless.Enemies
{
    /// <summary>Who fights whom. The player is always fair game; factions fight every other faction.</summary>
    public static class EnemyHostility
    {
        /// <summary>True when <paramref name="self"/> will attack another enemy of <paramref name="other"/>.</summary>
        public static bool IsHostile(EnemyFaction self, EnemyFaction other)
        {
            return self != other;
        }

        /// <summary>True when <paramref name="attacker"/> will treat <paramref name="victim"/> as a combat target.</summary>
        public static bool IsHostile(EnemyCharacter attacker, EnemyCharacter victim)
        {
            return attacker != null
                && victim != null
                && attacker != victim
                && !attacker.IsDead
                && !victim.IsDead
                && IsHostile(attacker.Faction, victim.Faction);
        }
    }
}
