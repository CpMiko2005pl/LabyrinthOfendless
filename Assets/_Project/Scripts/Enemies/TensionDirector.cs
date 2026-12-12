using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Runtime;
using LabyrinthOfEndless.Player;
using UnityEngine;
using UnityEngine.AI;

namespace LabyrinthOfEndless.Enemies
{
    public sealed class TensionDirector : MonoBehaviour
    {
        public enum Phase { Build, Peak, Rest }

        private readonly RegionApproach _route = new();
        private Vector3 _anchor;
        private float _elapsed;
        private float _stationary;
        private float _nextWave;
        private bool _started;
        private bool _areaChanged;

        internal void RequestReinforcements() => _areaChanged = true;

        public static Phase PhaseAt(float seconds)
        {
            float cycle = Mathf.Repeat(seconds, 90f);
            return cycle < 45f ? Phase.Build : cycle < 65f ? Phase.Peak : Phase.Rest;
        }

        public static int Pressure(float seconds, float stationary)
        {
            Phase phase = PhaseAt(seconds);
            if (phase == Phase.Rest)
            {
                return 0;
            }

            return (phase == Phase.Peak ? 2 : 1) + (stationary >= 35f ? 1 : 0);
        }

        public void Shift(Vector3 offset) => _anchor += offset;

        private void LateUpdate()
        {
            PlayerCharacter player = PlayerCharacter.Instance;
            if (player == null || player.Camera == null || player.Health.IsDead || Time.deltaTime <= 0f)
            {
                return;
            }

            Vector3 position = player.transform.position;
            if (!_started || (position - _anchor).sqrMagnitude > 24f * 24f)
            {
                _started = true;
                _anchor = position;
                _stationary = 0f;
            }

            _elapsed += Time.deltaTime;
            _stationary += Time.deltaTime;
            bool wave = _elapsed >= _nextWave;
            if (!wave && !_areaChanged)
            {
                return;
            }

            _areaChanged = false;
            int pressure = LabyrinthOfEndless.Core.Dread.EpisodeActive ? 0 : Pressure(_elapsed, _stationary); // no waves on top of an Ono episode
            if (pressure == 0)
            {
                _nextWave = _elapsed + 1f;
                return;
            }

            EnemyBootstrap.Reinforce(player.Camera, pressure);
            if (!wave)
            {
                return;
            }

            _nextWave = _elapsed + (pressure > 1 ? 5f : 10f);
            if (_elapsed < 10f || MazeWorld.Instance == null)
            {
                return;
            }

            RegionData region = MazeWorld.Instance.Region;
            if (region == null || !_route.Plan(region, region.WorldToNode(position)))
            {
                return;
            }

            foreach (EnemyCharacter enemy in EnemyCharacter.All)
            {
                if (enemy == null || enemy.Faction != EnemyFaction.Lost ||
                    (enemy.Brain.State != EnemyState.Idle && enemy.Brain.State != EnemyState.Wander))
                {
                    continue;
                }

                Vector2Int start = region.WorldToNode(enemy.transform.position);
                if (!_route.TryAdvance(start, out Vector2Int waypoint))
                {
                    continue;
                }

                Vector3 goal = region.RegionToWorld(region.GetNodeCenter(waypoint));
                if (NavMesh.SamplePosition(goal, out NavMeshHit hit, 2f, NavMesh.AllAreas))
                {
                    enemy.Brain.AlertTo(hit.position);
                    if (--pressure == 0)
                    {
                        break;
                    }
                }
            }
        }
    }
}
