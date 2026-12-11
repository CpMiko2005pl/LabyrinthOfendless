namespace LabyrinthOfEndless.Combat
{
    /// <summary>
    /// Anything that can be hurt. Weapons find it from the collider they hit with
    /// <see cref="Damage.FindTarget"/>: a <see cref="Hitbox"/> on that collider, or a
    /// <see cref="Health"/> on it or one of its parents.
    /// </summary>
    public interface IDamageable
    {
        bool IsDead { get; }

        void ApplyDamage(in DamageInfo damage);
    }
}
