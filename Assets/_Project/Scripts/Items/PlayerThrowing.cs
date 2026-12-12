using System.Collections.Generic;
using System;
using LabyrinthOfEndless.Combat;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Maze.Runtime;
using LabyrinthOfEndless.Player;
using UnityEngine;

namespace LabyrinthOfEndless.Items
{
    /// <summary>
    /// What the player throws: stones that make a noise where they land and draw enemies there,
    /// and flares that light a chamber for 40 s (DESIGN 4.3 and 14.1). Keeps the thrown things in
    /// small pools, moves them with the origin and publishes the burning flares to
    /// <see cref="WorldFlares"/>; the enemies read them there (Enemies.FlareFear).
    /// </summary>
    public sealed class PlayerThrowing : MonoBehaviour
    {
        /// <summary>Raised when the player releases a thrown stone.</summary>
        public static event Action StoneThrown;

        /// <summary>Thrown stones kept in the world at once; the oldest is taken back first.</summary>
        public const int StonePool = 8;

        /// <summary>Flares in the world at once, burning or spent.</summary>
        public const int FlarePool = 3;

        private readonly List<ThrownStone> _stones = new List<ThrownStone>(StonePool);
        private readonly List<RoadFlare> _flares = new List<RoadFlare>(FlarePool);
        private readonly List<BurningFlare> _burning = new List<BurningFlare>(FlarePool);
        private PlayerCharacter _player;
        private Collider _playerCollider;
        private ItemResources _resources;
        private AudioSource _hand;
        private int _nextStone;
        private uint _seed = 0x6C8E9CF5u;

        /// <summary>Flares burning right now.</summary>
        public int BurningFlares => _burning.Count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetAudioEvents() => StoneThrown = null;

        /// <summary>Builds the throwing for <paramref name="player"/>.</summary>
        public static PlayerThrowing Create(PlayerCharacter player)
        {
            var host = new GameObject("Throwing");
            var throwing = host.AddComponent<PlayerThrowing>();
            throwing._player = player;
            throwing._playerCollider = player.GetComponent<Collider>();
            throwing._resources = ItemResources.Load();
            throwing._hand = player.Camera.gameObject.AddComponent<AudioSource>();
            throwing._hand.playOnAwake = false;
            throwing._hand.spatialBlend = 0f;
            return throwing;
        }

        private void OnEnable()
        {
            WorldEvents.OriginShifted += Shift;
        }

        private void OnDisable()
        {
            WorldEvents.OriginShifted -= Shift;
            for (int i = 0; i < _flares.Count; i++)
            {
                if (_flares[i] != null) _flares[i].Stow();
            }

            _burning.Clear();
            WorldFlares.Publish(_burning);
        }

        /// <summary>Throws a stone where the player looks. False when the hand cannot throw now.</summary>
        public bool ThrowStone()
        {
            ThrownStone stone = NextStone();
            Transform eye = _player.Camera.transform;
            Vector3 start = HandPosition(eye);
            Vector3 velocity = ThrowModel.LaunchVelocity(eye.forward, ThrowModel.StoneSpeed, _player.Motor != null ? _player.Motor.Velocity : Vector3.zero);
            stone.Launch(start, velocity, _playerCollider);
            StoneThrown?.Invoke();
            return true;
        }

        /// <summary>Strikes a flare and lobs it ahead. False when every flare of the pool still burns.</summary>
        public bool ThrowFlare()
        {
            RoadFlare flare = NextFlare();
            if (flare == null)
            {
                return false;
            }

            Transform eye = _player.Camera.transform;
            Vector3 start = HandPosition(eye);
            Vector3 velocity = ThrowModel.LaunchVelocity(eye.forward, ThrowModel.FlareSpeed, _player.Motor != null ? _player.Motor.Velocity : Vector3.zero);
            // One flare at a time throws shadows; the second burns without, to keep the cost down.
            bool shadows = FireLightBudget.ReservedShadows == 0;
            flare.Launch(start, velocity, _playerCollider, shadows);
            if (_resources.FlareIgnite != null)
            {
                _hand.PlayOneShot(_resources.FlareIgnite, 0.85f);
            }

            Noise.Emit(eye.position, FlareModel.IgniteNoise, _player.gameObject);
            return true;
        }

        /// <summary>Takes back a thrown stone lying at rest; false if <paramref name="item"/> is not one.</summary>
        public bool PickUpStone(Pickup item)
        {
            if (item == null || !item.TryGetComponent(out ThrownStone stone) || stone.Flying)
            {
                return false;
            }

            stone.Stow();
            return true;
        }

        private void Update()
        {
            float deltaTime = Time.deltaTime;
            Vector3 wind = WorldWind.Direction * WorldWind.Strength;
            _burning.Clear();
            for (int i = 0; i < _flares.Count; i++)
            {
                RoadFlare flare = _flares[i];
                flare.Tick(deltaTime, wind);
                if (flare.Burning)
                {
                    _burning.Add(new BurningFlare
                    {
                        Position = flare.FlamePosition,
                        LightRadius = FlareModel.LightRange,
                        SecondsLeft = FlareModel.BurnSeconds - flare.Age,
                    });
                }
            }

            WorldFlares.Publish(_burning);
        }

        private ThrownStone NextStone()
        {
            if (_stones.Count < StonePool)
            {
                ThrownStone created = ThrownStone.Create(transform, _resources, NextSeed());
                _stones.Add(created);
                return created;
            }

            // The oldest goes; one still in the air is skipped if another is free.
            for (int i = 0; i < _stones.Count; i++)
            {
                ThrownStone candidate = _stones[(_nextStone + i) % _stones.Count];
                if (!candidate.Flying)
                {
                    _nextStone = (_nextStone + i + 1) % _stones.Count;
                    return candidate;
                }
            }

            ThrownStone oldest = _stones[_nextStone];
            _nextStone = (_nextStone + 1) % _stones.Count;
            return oldest;
        }

        private RoadFlare NextFlare()
        {
            for (int i = 0; i < _flares.Count; i++)
            {
                if (!_flares[i].InUse)
                {
                    return _flares[i];
                }
            }

            if (_flares.Count < FlarePool)
            {
                RoadFlare created = RoadFlare.Create(transform, _resources, _flares.Count * 3.7f + 1.3f);
                _flares.Add(created);
                return created;
            }

            // A spent flare can be cleared for a new one; a burning one cannot.
            for (int i = 0; i < _flares.Count; i++)
            {
                if (!_flares[i].Burning)
                {
                    _flares[i].Stow();
                    return _flares[i];
                }
            }

            return null;
        }

        private static Vector3 HandPosition(Transform eye)
        {
            return eye.position + eye.forward * 0.35f + eye.right * 0.18f - eye.up * 0.15f;
        }

        private uint NextSeed()
        {
            _seed ^= _seed << 13;
            _seed ^= _seed >> 17;
            _seed ^= _seed << 5;
            return _seed;
        }

        private void Shift(Vector3 offset)
        {
            for (int i = 0; i < _stones.Count; i++)
            {
                if (_stones[i].gameObject.activeSelf) _stones[i].Shift(offset);
            }

            for (int i = 0; i < _flares.Count; i++)
            {
                if (_flares[i].InUse) _flares[i].Shift(offset);
            }
        }
    }
}
