using System.Collections.Generic;
using LabyrinthOfEndless.Enemies;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace LabyrinthOfEndless.Catwalks
{
    /// <summary>
    /// Moves hunters over off-mesh links by hand (their agents do not cross links on their own while
    /// the catwalks are about): up and down the ladders of the runs, facing the wall, rung by rung,
    /// over the rail at the top; across any other link (a hideout door) in a straight line at their
    /// speed, as the agent would have.
    /// </summary>
    internal sealed class CatwalkClimbs
    {
        public const float ClimbSpeed = 1.7f;
        public const float DescendSpeed = 2.3f;
        private const float StepSpeed = 1.6f;
        private const float BodyOffset = 0.36f;
        private const float RungSpacing = 0.6f;
        private const float LinkMatch = 0.9f;
        private const float VaultHeight = 0.55f;
        private const float ClipSpeed = 1.15f;

        private readonly Dictionary<NavMeshAgent, Climb> _climbs = new Dictionary<NavMeshAgent, Climb>();
        private readonly List<NavMeshAgent> _done = new List<NavMeshAgent>();

        public int Count => _climbs.Count;

        /// <summary>One frame: start a crossing for every hunter that has come onto a link, move the rest.</summary>
        public void Tick(IReadOnlyList<CatwalkStand> stands, AnimationClip clip, float delta)
        {
            IReadOnlyList<EnemyCharacter> all = EnemyCharacter.All;
            for (int i = 0; i < all.Count; i++)
            {
                EnemyCharacter enemy = all[i];
                NavMeshAgent agent = enemy != null ? enemy.Agent : null;
                if (agent == null || !agent.enabled || enemy.Faction != EnemyFaction.Hunter || _climbs.ContainsKey(agent)
                    || !agent.isOnOffMeshLink)
                {
                    continue;
                }

                _climbs.Add(agent, Begin(enemy, agent, stands, clip));
            }

            _done.Clear();
            foreach (KeyValuePair<NavMeshAgent, Climb> pair in _climbs)
            {
                if (!Step(pair.Value, delta))
                {
                    _done.Add(pair.Key);
                }
            }

            foreach (NavMeshAgent agent in _done)
            {
                if (_climbs.TryGetValue(agent, out Climb climb))
                {
                    climb.Release();
                }

                _climbs.Remove(agent);
            }
        }

        public void Shift(Vector3 offset)
        {
            foreach (Climb climb in _climbs.Values)
            {
                for (int i = 0; i < climb.Points.Count; i++)
                {
                    climb.Points[i] += offset;
                }
            }
        }

        public void Clear()
        {
            foreach (Climb climb in _climbs.Values)
            {
                climb.Release();
            }

            _climbs.Clear();
        }

        /// <summary>True while the hunter is on a ladder of the runs.</summary>
        public bool IsClimbing(NavMeshAgent agent) => agent != null && _climbs.TryGetValue(agent, out Climb climb) && climb.Ladder;

        private static Climb Begin(EnemyCharacter enemy, NavMeshAgent agent, IReadOnlyList<CatwalkStand> stands, AnimationClip clip)
        {
            OffMeshLinkData link = agent.currentOffMeshLinkData;
            var climb = new Climb(enemy, agent);
            Vector3 here = enemy.transform.position;
            climb.Points.Add(here);
            for (int s = 0; s < stands.Count; s++)
            {
                CatwalkStand stand = stands[s];
                if (stand == null)
                {
                    continue;
                }

                foreach (CatwalkLadderStand ladder in stand.Ladders)
                {
                    Vector3 foot = stand.ToScene(ladder.Foot);
                    Vector3 landing = stand.ToScene(ladder.Landing);
                    bool up = Near(link.startPos, foot) && Near(link.endPos, landing);
                    bool down = Near(link.startPos, landing) && Near(link.endPos, foot);
                    if (!up && !down)
                    {
                        continue;
                    }

                    Vector3 rail = stand.ToScene(ladder.RailFoot) + ladder.Outward * BodyOffset;
                    Vector3 top = stand.ToScene(ladder.Top) + ladder.Outward * BodyOffset;
                    // Feet at the top of the ladder: level with the deck, beside it.
                    top.y = landing.y + 0.15f;
                    var path = new List<Vector3> { rail, top, landing };
                    if (!up)
                    {
                        path = new List<Vector3> { top, rail, foot };
                    }

                    climb.Points.AddRange(path);
                    climb.Ladder = true;
                    climb.Up = up;
                    climb.Wall = -ladder.Outward;
                    CatwalkEvents.RaiseLadderStarted(up ? rail : top, up);
                    climb.Animate(clip);
                    return climb;
                }
            }

            // Somebody else's link: straight across at the agent's speed.
            climb.Points.Add(link.endPos + Vector3.up * agent.baseOffset);
            climb.Speed = Mathf.Max(1f, agent.speed);
            return climb;
        }

        // False once the crossing is over.
        private static bool Step(Climb climb, float delta)
        {
            EnemyCharacter enemy = climb.Enemy;
            NavMeshAgent agent = climb.Agent;
            if (enemy == null || agent == null)
            {
                return false;
            }

            Transform body = enemy.transform;
            if (enemy.IsDead)
            {
                // Death turns the agent off; a body does not hang on a ladder, it drops to its foot.
                if (climb.Ladder)
                {
                    Vector3 ground = climb.Points[climb.Up ? 1 : 2];
                    if (body.position.y > ground.y + 0.2f)
                    {
                        body.position = ground;
                    }
                }

                return false;
            }

            if (!agent.enabled || !agent.isOnOffMeshLink)
            {
                return false;
            }

            int leg = climb.Leg;
            Vector3 from = climb.Points[leg];
            Vector3 to = climb.Points[leg + 1];
            bool vertical = climb.Ladder && leg == 1;
            bool vault = climb.Ladder && ((climb.Up && leg == 2) || (!climb.Up && leg == 0));
            float speed = climb.Ladder ? (vertical ? (climb.Up ? ClimbSpeed : DescendSpeed) : StepSpeed) : climb.Speed;
            float length = Mathf.Max(0.01f, Vector3.Distance(from, to));
            climb.T = Mathf.Min(1f, climb.T + speed * delta / length);
            Vector3 position = Vector3.Lerp(from, to, climb.T);
            if (vault)
            {
                position.y += Mathf.Sin(climb.T * Mathf.PI) * VaultHeight;
            }

            body.position = position;
            Vector3 look = climb.Ladder && (vertical || vault) ? climb.Wall : to - from;
            look.y = 0f;
            if (look.sqrMagnitude > 0.0001f)
            {
                body.rotation = Quaternion.Slerp(body.rotation, Quaternion.LookRotation(look), delta * 10f);
            }

            if (vertical)
            {
                climb.Rung += Mathf.Abs(to.y - from.y) * speed * delta / length;
                if (climb.Rung >= RungSpacing)
                {
                    climb.Rung = 0f;
                    CatwalkEvents.RaiseLadderRung(position);
                }
            }

            climb.TickClip(delta);
            if (climb.T < 1f)
            {
                return true;
            }

            climb.T = 0f;
            climb.Leg++;
            if (climb.Leg + 1 < climb.Points.Count)
            {
                return true;
            }

            agent.CompleteOffMeshLink();
            if (climb.Ladder)
            {
                CatwalkEvents.RaiseLadderFinished(position, climb.Up);
            }

            return false;
        }

        private static bool Near(Vector3 a, Vector3 b)
        {
            return (a - b).sqrMagnitude < LinkMatch * LinkMatch;
        }

        private sealed class Climb
        {
            private PlayableGraph _graph;
            private AnimationClipPlayable _clip;

            public Climb(EnemyCharacter enemy, NavMeshAgent agent)
            {
                Enemy = enemy;
                Agent = agent;
            }

            public EnemyCharacter Enemy { get; }
            public NavMeshAgent Agent { get; }
            public List<Vector3> Points { get; } = new List<Vector3>(4);
            public int Leg { get; set; }
            public float T { get; set; }
            public float Speed { get; set; } = 2f;
            public float Rung { get; set; }
            public bool Ladder { get; set; }
            public bool Up { get; set; }
            public Vector3 Wall { get; set; }

            // The clip takes over the hunter's animator while it is on the ladder.
            public void Animate(AnimationClip clip)
            {
                Animator animator = Enemy.Animator;
                if (clip == null || animator == null || !animator.isActiveAndEnabled)
                {
                    return;
                }

                _clip = AnimationPlayableUtilities.PlayClip(animator, clip, out _graph);
                _clip.SetSpeed(ClipSpeed);
            }

            public void TickClip(float delta)
            {
                if (!_graph.IsValid())
                {
                    return;
                }

                double length = _clip.GetAnimationClip().length;
                if (_clip.GetTime() >= length)
                {
                    _clip.SetTime(0.0);
                }
            }

            public void Release()
            {
                if (_graph.IsValid())
                {
                    _graph.Destroy();
                }
            }
        }
    }
}
