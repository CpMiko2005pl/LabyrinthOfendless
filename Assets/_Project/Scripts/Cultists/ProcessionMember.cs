using LabyrinthOfEndless.Enemies;
using UnityEngine;

namespace LabyrinthOfEndless.Cultists
{
    /// <summary>
    /// One Cultist of a procession. In formation its <see cref="EnemyBrain"/> is switched off and
    /// the procession walks it; roused, the brain hunts and fights as for any enemy, until the
    /// procession calls it back.
    /// </summary>
    internal sealed class ProcessionMember
    {
        public ProcessionMember(int index, EnemyCharacter enemy, CultistTorch torch)
        {
            Index = index;
            Enemy = enemy;
            Torch = torch;
            Animation = new EnemyAnimation(enemy.Animator);
            LastDestination = new Vector3(float.MaxValue, 0f, 0f);
        }

        /// <summary>Place in the procession as planned (0 leads); stable, it names the member's id.</summary>
        public int Index { get; }

        public EnemyCharacter Enemy { get; }

        public CultistTorch Torch { get; }

        public EnemyAnimation Animation { get; }

        /// <summary>True while the brain hunts on its own, out of formation.</summary>
        public bool Roused { get; set; }

        public float RousedAt { get; set; }

        public Vector3 LastDestination { get; set; }

        public float RepathTimer { get; set; }

        /// <summary>Gone (destroyed by the bodies' limit) or dead.</summary>
        public bool IsDown => Enemy == null || Enemy.IsDead;

        /// <summary>Walks with the others: alive and not hunting.</summary>
        public bool InFormation => !IsDown && !Roused;
    }
}
