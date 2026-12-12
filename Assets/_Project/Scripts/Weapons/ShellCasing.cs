using UnityEngine;

namespace LabyrinthOfEndless.Weapons
{
    /// <summary>The first hit of an ejected casing plays the tick. Later hits stay quiet.</summary>
    public sealed class ShellCasing : MonoBehaviour
    {
        private ShellCasingPool.Slot _slot;

        public void Bind(ShellCasingPool.Slot slot)
        {
            _slot = slot;
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (_slot == null || _slot.Bounced || collision.contactCount == 0)
            {
                return;
            }

            _slot.Bounced = true;
            _slot.Collider.sharedMaterial = _slot.Dead;
            if (_slot.Tick != null && _slot.Audio != null)
            {
                _slot.Audio.PlayOneShot(_slot.Tick, 0.35f);
            }
        }
    }
}
