using UnityEngine;

namespace LabyrinthOfEndless.Enemies
{
    /// <summary>Drives the enemy's animator: the locomotion blend by speed and one-off states by cross-fade. Silent without an animator.</summary>
    public sealed class EnemyAnimation
    {
        private const float SpeedDampTime = 0.1f;

        private readonly Animator _animator;

        public EnemyAnimation(Animator animator)
        {
            _animator = animator != null && animator.runtimeAnimatorController != null ? animator : null;
        }

        /// <summary>The animator in use, or null for the placeholder body.</summary>
        public Animator Animator => _animator;

        public void SetSpeed(float metresPerSecond, float deltaTime)
        {
            if (_animator != null)
            {
                _animator.SetFloat(EnemyAnimatorStates.SpeedHash, metresPerSecond, SpeedDampTime, deltaTime);
            }
        }

        /// <summary>Fades into a state on the base layer. Unknown states are ignored.</summary>
        public void Play(int stateHash, float fadeSeconds)
        {
            if (_animator != null && _animator.HasState(0, stateHash))
            {
                _animator.CrossFadeInFixedTime(stateHash, fadeSeconds, 0);
            }
        }

        public void Play(string stateName, float fadeSeconds)
        {
            Play(Animator.StringToHash(stateName), fadeSeconds);
        }
    }
}
