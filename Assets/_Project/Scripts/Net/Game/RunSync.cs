using System.Collections.Generic;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Maze.Runtime;
using LabyrinthOfEndless.Net.Session;
using LabyrinthOfEndless.Player;
using UnityEngine;

namespace LabyrinthOfEndless.Net.Game
{
    /// <summary>
    /// Gets everyone into the same labyrinth: hands over the seed, the region versions, the
    /// time of day and the weather, compares checksums of the regions and keeps the sky in step.
    /// </summary>
    internal sealed class RunSync : ICoopSystem
    {
        private const double SkyInterval = 2d;
        private const int SkyKey = 1;
        /// <summary>Clocks further apart than this (about 4 s of a 30-minute day) are set right at once.</summary>
        private const float TimeTolerance = 0.0025f;
        private const float PlaceTimeout = 12f;

        private readonly CoopGame _game;
        private readonly List<byte> _waiting = new List<byte>();
        private readonly HashSet<Vector2Int> _compared = new HashSet<Vector2Int>();
        private RunStart _start;
        private double _nextSky;
        private float _placing = -1f;
        private bool _announced;
        private bool _shiftsWereEnabled;

        public RunSync(CoopGame game)
        {
            _game = game;
            _shiftsWereEnabled = WorldShifts.Enabled;
            game.Session.On(MessageKind.Start, OnStart);
            game.Session.On(MessageKind.WorldReady, OnWorldReadyMessage);
            game.Session.On(MessageKind.Sky, OnSky);
            game.Session.On(MessageKind.RegionSum, OnRegionSum);
            if (game.Session is HostSession host) host.Arrived += OnArrived;
            WorldEvents.RegionChanged += OnRegionChanged;
        }

        /// <summary>The local player stands in the shared world.</summary>
        public bool IsInWorld { get; private set; }

        /// <summary>Regions whose checksum agreed with the host's, for the trial's report.</summary>
        public int RegionsAgreed { get; private set; }

        /// <summary>Host: everyone in the lobby starts; those who come later are told when the world stands.</summary>
        public void AnnounceStart(int seed)
        {
            _announced = true;
            _start = new RunStart { Seed = seed };
            _start.Write(_game.Begin(MessageKind.Start));
            _game.Session.SendAll(_game.Writer.ToArray());
        }

        public void Tick(float deltaTime)
        {
            MazeWorld world = MazeWorld.Instance;
            bool standing = _game.Service.Phase == CoopPhase.Running && world != null && world.IsReady && PlayerCharacter.Instance != null;
            if (!standing)
            {
                IsInWorld = false;
                return;
            }

            if (!IsInWorld && !Settle(deltaTime)) return;
            if (!_game.IsHost) return;

            for (int i = _waiting.Count - 1; i >= 0; i--)
            {
                SendStartUnderWay(_waiting[i], world);
                _waiting.RemoveAt(i);
            }

            if (_game.Session.Clock() < _nextSky) return;
            _nextSky = _game.Session.Clock() + SkyInterval;
            _game.Begin(MessageKind.Sky).Float(Atmosphere.TimeOfDay).Byte((byte)Atmosphere.Weather);
            _game.Session.SendLatest(_game.Writer.ToArray(), SkyKey);
        }

        public void LateTick(float deltaTime)
        {
        }

        public void OnMemberReady(byte id)
        {
        }

        public void OnMemberGone(byte id) => _waiting.Remove(id);

        public void Dispose()
        {
            WorldEvents.RegionChanged -= OnRegionChanged;
            WorldShifts.Enabled = _shiftsWereEnabled;
        }

        private void OnArrived(byte id)
        {
            if (_announced) _waiting.Add(id);
        }

        private void SendStartUnderWay(byte id, MazeWorld world)
        {
            PlayerCharacter player = PlayerCharacter.Instance;
            ShiftRecord shift = world.Shifts.Capture();
            var start = new RunStart
            {
                Seed = world.Seed,
                UnderWay = true,
                Place = NetPosition.FromScene(player.transform.position, world),
                Yaw = player.transform.eulerAngles.y,
                TimeOfDay = Atmosphere.TimeOfDay,
                Weather = (byte)Atmosphere.Weather,
                ShiftCount = shift.Count,
                SecondsToShift = shift.SecondsToNext
            };
            start.Versions.AddRange(shift.Versions);
            start.Write(_game.Begin(MessageKind.Start));
            _game.Session.Send(id, _game.Writer.ToArray());
        }

        // ---- Client ----

        private void OnStart(byte from, NetReader reader)
        {
            if (_game.IsHost || _game.Service.Phase == CoopPhase.Running) return;
            _start = RunStart.Read(reader);
            // Only the host's clock moves walls; a joined world follows its word.
            WorldShifts.Enabled = false;
            if (_start.UnderWay) WorldShifts.Restore(_start.ToShiftRecord());
            _game.Service.EnterWorld(_start.Seed);
        }

        // The world is built around its first region; a late guest is then held at the host's side
        // until the ground there has been built too. True once the player stands.
        private bool Settle(float deltaTime)
        {
            if (!_game.IsHost && _start != null && _start.UnderWay)
            {
                if (_placing < 0f)
                {
                    _placing = 0f;
                    Atmosphere.RequestTime(_start.TimeOfDay);
                    Atmosphere.RequestWeather((Atmosphere.WeatherPreset)Mathf.Min(_start.Weather, (byte)Atmosphere.WeatherPreset.Storm));
                }

                _placing += deltaTime;
                Vector3 feet = _start.Place.ToScene();
                PlayerCharacter.Instance.PlaceAt(feet, Quaternion.Euler(0f, _start.Yaw, 0f));
                bool ground = Physics.Raycast(feet + Vector3.up * 1.5f, Vector3.down, 4f, GameLayers.GroundMask, QueryTriggerInteraction.Ignore);
                if (!ground && _placing < PlaceTimeout) return false;
            }

            IsInWorld = true;
            if (!_game.IsHost)
            {
                SendSum(MessageKind.WorldReady, MazeWorld.Instance.PlayerRegion);
            }

            return true;
        }

        private void OnSky(byte from, NetReader reader)
        {
            float time = Mathf.Repeat(reader.Float(), 1f);
            byte weather = reader.Byte();
            if (_game.IsHost || !IsInWorld) return;
            float difference = Mathf.Abs(Mathf.DeltaAngle(time * 360f, Atmosphere.TimeOfDay * 360f)) / 360f;
            if (difference > TimeTolerance) Atmosphere.RequestTime(time);
            if (weather != (byte)Atmosphere.Weather && weather <= (byte)Atmosphere.WeatherPreset.Storm)
            {
                Atmosphere.RequestWeather((Atmosphere.WeatherPreset)weather);
            }
        }

        // ---- Checksums ----

        private void OnRegionChanged(RegionChange change)
        {
            if (!_game.IsHost && IsInWorld) SendSum(MessageKind.RegionSum, MazeWorld.Instance.PlayerRegion);
        }

        private void SendSum(MessageKind kind, Vector2Int region)
        {
            if (!TrySum(region, out int version, out ulong sum) || !_compared.Add(region) && kind == MessageKind.RegionSum) return;
            _game.Begin(kind).Cell(region).Int(version).Long((long)sum);
            _game.Session.SendAll(_game.Writer.ToArray());
        }

        private static bool TrySum(Vector2Int region, out int version, out ulong sum)
        {
            RegionBundle bundle = MazeWorld.Instance != null ? MazeWorld.Instance.Streamer?.GetBundle(region) : null;
            version = bundle?.Version ?? 0;
            sum = bundle != null ? bundle.Region.Checksum : 0UL;
            return bundle != null;
        }

        private void OnWorldReadyMessage(byte from, NetReader reader)
        {
            if (!_game.IsHost || !Compare(from, reader)) return;
            _game.MemberReady(from);
        }

        private void OnRegionSum(byte from, NetReader reader)
        {
            if (_game.IsHost) Compare(from, reader);
            else RegionsAgreed = reader.Int();
        }

        private bool Compare(byte from, NetReader reader)
        {
            Vector2Int region = reader.Cell();
            int version = reader.Int();
            ulong sum = (ulong)reader.Long();
            // A region the host has not built has nothing to compare with yet.
            if (TrySum(region, out int mine, out ulong expected) && (mine != version || expected != sum))
            {
                Debug.LogWarning($"[Coop] Member {from}: region {region} v{version} {sum:X16} differs from v{mine} {expected:X16}.");
                (_game.Session as HostSession)?.Remove(from, Refusal.WorldDiffers);
                return false;
            }

            RegionsAgreed++;
            _game.Begin(MessageKind.RegionSum).Int(RegionsAgreed);
            _game.Session.Send(from, _game.Writer.ToArray());
            return true;
        }
    }
}
