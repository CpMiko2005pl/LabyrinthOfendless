using LabyrinthOfEndless.Combat;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Enemies;
using LabyrinthOfEndless.Player;
using UnityEngine;
using UnityEngine.AI;

namespace LabyrinthOfEndless.Catwalks
{
    /// <summary>One opening shot per watch. Breaking sight buys a fresh warning.</summary>
    internal sealed class CatwalkAmbush
    {
        private const float Range = 22f;
        private const float Damage = 15f;
        private readonly AmbushWarning _warning = new AmbushWarning();

        public void Tick(EnemyCharacter enemy, PlayerCharacter player, CatwalkResources resources)
        {
            if (!_warning.Available(Time.time) || Time.deltaTime <= 0f) return;
            if (enemy == null || enemy.IsDead || player.Health.IsDead || enemy.Brain == null
                || !enemy.Brain.IsSeeingPlayer || enemy.Brain.State != EnemyState.Chase
                || enemy.Agent == null || !enemy.Agent.isOnNavMesh || enemy.Agent.isOnOffMeshLink
                || enemy.Audio == null || !enemy.Audio.Source || !enemy.Audio.Source.isActiveAndEnabled
                || !resources.BoardCrack || !resources.Shot)
            {
                Cancel(enemy);
                return;
            }

            Vector3 feet = enemy.transform.position;
            Vector3 from = feet + Vector3.up * enemy.Config.EyeHeight;
            Vector3 to = player.Camera.transform.position - from;
            if (to.y > -3f || to.sqrMagnitude > Range * Range
                || !NavMesh.SamplePosition(feet, out _, 0.6f, CatwalkNavMesh.AreaMask)
                || !Physics.Raycast(from, to, out RaycastHit hit, to.magnitude + 0.3f,
                    GameLayers.WorldMask | GameLayers.PlayerMask, QueryTriggerInteraction.Ignore)
                || !hit.transform.IsChildOf(player.transform))
            {
                Cancel(enemy);
                return;
            }

            enemy.Agent.isStopped = true;
            Vector3 flat = Vector3.ProjectOnPlane(to, Vector3.up);
            if (flat.sqrMagnitude > 0.01f) enemy.transform.rotation = Quaternion.LookRotation(flat);
            if (!_warning.Pending)
            {
                if (!CatwalkEvents.Warn(feet)) enemy.Audio.Source.PlayOneShot(resources.BoardCrack);
                _warning.Begin(Time.time);
                return;
            }
            if (!_warning.TryFinish(Time.time)) return;

            enemy.Agent.isStopped = false;
            enemy.Audio.Source.PlayOneShot(resources.Shot);
            Noise.Emit(from, 60f, enemy.gameObject);
            player.Health.ApplyDamage(new DamageInfo(Damage, DamageKind.Bullet, hit.point, to.normalized, enemy.gameObject));
        }

        public void Cancel(EnemyCharacter enemy)
        {
            if (!_warning.Pending) return;
            _warning.Cancel(Time.time);
            if (enemy != null && !enemy.IsDead && enemy.Agent != null && enemy.Agent.isOnNavMesh
                && enemy.Brain != null && enemy.Brain.State == EnemyState.Chase)
            {
                enemy.Agent.isStopped = false;
            }
        }
    }
}
