using LabyrinthOfEndless.Combat;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Enemies;
using UnityEngine;
using UnityEngine.AI;

namespace LabyrinthOfEndless.Barriers
{
    public sealed class PassageGate : MonoBehaviour
    {
        private GateState _state;
        private Transform _grate;
        private BoxCollider _block;
        private NavMeshObstacle _cut;
        private AudioSource _sound, _loop;
        private BarrierKit _kit;
        private float _height, _speed;
        private bool _dropping;
        private int _variant;

        public GateState State => _state;
        public float Progress => _state.Progress;

        public void Setup(GateState state, BarrierKit kit)
        {
            _kit = kit;
            _state = state;
            kit.Dress(gameObject);
            _grate = transform.Find("Grate");
            _height = state.Closed ? 0 : 2.6f;
            _grate.localPosition = Vector3.up * _height;
            _sound = Source();
            _loop = Source();
            _loop.loop = true;
            gameObject.layer = GameLayers.Prop;
            _block = gameObject.AddComponent<BoxCollider>();
            _block.size = new Vector3(4, 3.9f, .22f);
            _block.center = Vector3.up * 1.95f;
            _cut = gameObject.AddComponent<NavMeshObstacle>();
            _cut.shape = NavMeshObstacleShape.Box;
            _cut.center = _block.center;
            _cut.size = new Vector3(4.2f, 3.9f, .55f);
            _cut.carving = true;
            _cut.carveOnlyStationary = false;
            Block(state.Closed);
        }

        private AudioSource Source()
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.spatialBlend = 1;
            source.minDistance = 3;
            source.maxDistance = 45;
            source.rolloffMode = AudioRolloffMode.Linear;
            return source;
        }

        private void Block(bool closed)
        {
            _block.enabled = closed;
            _cut.enabled = closed;
        }

        public string Prompt(float side)
        {
            if (_dropping) return null;
            if (!_state.Closed) return _height >= 2.6f && Mathf.Abs(side) >= .65f ? "[E]  Zatrzaśnij kratę" : null;
            return _state.CanLift(side) ? "[E]  Przytrzymaj, aby podnieść kratę" : null;
        }

        public bool Close(float side)
        {
            if (_height < 2.6f || !_state.Close(side)) return false;
            _dropping = true;
            _speed = 0;
            _sound.PlayOneShot(_kit.Sound("gate_release_01"));
            Block(true);
            return true;
        }

        private bool HunterAtGate()
        {
            foreach (var enemy in EnemyCharacter.All)
            {
                if (!enemy || enemy.Faction != EnemyFaction.Hunter || enemy.IsDead) continue;
                var p = transform.InverseTransformPoint(enemy.transform.position);
                if (Mathf.Abs(p.z) < 1.9f && Mathf.Abs(p.x) < 2 && Mathf.Abs(p.y) < 1) return true;
            }
            return false;
        }

        public void Advance(float dt, float side, bool held)
        {
            if (_dropping)
            {
                _speed += 16 * dt;
                _height = Mathf.Max(0, _height - _speed * dt);
                if (_height <= 0)
                {
                    _dropping = false;
                    _sound.PlayOneShot(_kit.Sound("gate_slam_0" + (++_variant % 3 + 1)));
                    Noise.Emit(transform.position, 48, gameObject);
                }
            }
            else
            {
                bool hunter = _state.Closed && HunterAtGate();
                if (_state.Tick(dt, side, held, hunter))
                {
                    _sound.PlayOneShot(_kit.Sound("gate_raised_01"));
                    Block(false);
                }
                string key = _state.Progress > 0 ? "gate_lift_loop_01" :
                    hunter && _state.Closed ? "gate_pry_loop_01" : null;
                if (key == null) _loop.Stop();
                else if (!_loop.isPlaying || _loop.clip.name != key)
                {
                    _loop.clip = _kit.Sound(key);
                    _loop.Play();
                }
                float target = _state.Closed ? _state.Progress * 1.65f : 2.6f;
                _height = Mathf.MoveTowards(_height, target, 4 * dt);
            }
            _grate.localPosition = Vector3.up * _height;
        }
    }
}
