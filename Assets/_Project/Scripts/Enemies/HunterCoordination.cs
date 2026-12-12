using UnityEngine;

namespace LabyrinthOfEndless.Enemies
{
    /// <summary>
    /// Links two hunters into a hunting pair (DESIGN.md 5). When one chases or fights, the other
    /// is called to the same place so they cut the prey off together.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HunterCoordination : MonoBehaviour
    {
        private EnemyCharacter _self;
        private EnemyBrain _brain;
        private bool _bound;

        /// <summary>Shared id of the pair; both partners carry the same value.</summary>
        public int PairId { get; private set; } = -1;

        /// <summary>The other hunter, or null while alone or after the partner died.</summary>
        public EnemyCharacter Partner { get; private set; }

        public void Bind(int pairId, EnemyCharacter self, EnemyCharacter partner)
        {
            Unbind();
            PairId = pairId;
            _self = self;
            Partner = partner;
            _brain = self != null ? self.Brain : null;
            if (_brain != null && _brain.Machine != null)
            {
                _brain.Machine.Changed += OnStateChanged;
                _bound = true;
            }
        }

        /// <summary>Clears the partner link without destroying this component.</summary>
        public void ClearPartner()
        {
            Partner = null;
        }

        private void OnStateChanged(EnemyState previous, EnemyState current)
        {
            if (current != EnemyState.Chase && current != EnemyState.Attack)
            {
                return;
            }

            EnemyCharacter partner = Partner;
            if (partner == null || partner.IsDead || partner.Brain == null)
            {
                ClearPartner();
                return;
            }

            float callRadius = _self.Config.AllyCallRadius;
            if (callRadius <= 0f)
            {
                return;
            }

            float distance = Vector3.Distance(_self.transform.position, partner.transform.position);
            if (distance > callRadius)
            {
                return;
            }

            Vector3 callPoint = _brain.Machine.LastKnownTargetPosition;
            if (callPoint == Vector3.zero)
            {
                callPoint = _self.transform.position;
            }

            partner.Brain.AlertTo(callPoint);
            if (current == EnemyState.Chase && partner.Brain.State != EnemyState.Attack)
            {
                EnemyEvents.ReportHunterCalled(PairId, _self.transform.position);
            }
        }

        private void Unbind()
        {
            if (_bound && _brain != null && _brain.Machine != null)
            {
                _brain.Machine.Changed -= OnStateChanged;
            }

            _bound = false;
            _brain = null;
            _self = null;
            Partner = null;
            PairId = -1;
        }

        private void OnDestroy()
        {
            if (Partner != null)
            {
                HunterCoordination other = Partner.GetComponent<HunterCoordination>();
                if (other != null)
                {
                    other.ClearPartner();
                }
            }

            Unbind();
        }
    }
}
