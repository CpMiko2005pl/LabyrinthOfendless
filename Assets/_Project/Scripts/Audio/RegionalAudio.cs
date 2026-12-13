using LabyrinthOfEndless.Captives;
using LabyrinthOfEndless.Catwalks;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Maze.Decoration.Props;
using LabyrinthOfEndless.Maze.Runtime;
using UnityEngine;

namespace LabyrinthOfEndless.Audio
{
    // One subscription per world. Event positions belong to the actor or object that made the sound.
    internal sealed class RegionalAudio : MonoBehaviour
    {
        private AudioSource _detail;
        private Vector3 _point;
        private string _loop;
        private float _nextProbe;
        private float _level;
        private float _nextFall;

        private void OnEnable()
        {
            CaptiveEvents.PrisonerCalled += Call;
            CaptiveEvents.HelperShouted += Shout;
            CaptiveEvents.LockGrind += Grind;
            CaptiveEvents.CageOpened += Open;
            CaptiveEvents.PadlockDropped += Drop;
            CaptiveEvents.HelperThrewStone += Throw;
            CaptiveEvents.ItemStolen += Rustle;
            CaptiveEvents.Stepped += Step;
            CatwalkEvents.LadderRung += Rung;
            CatwalkEvents.LookoutCalled += Shout;
            CatwalkEvents.BoardCreak += Creak;
            WorldEvents.OriginShifted += Shift;
        }

        private void OnDisable()
        {
            CaptiveEvents.PrisonerCalled -= Call;
            CaptiveEvents.HelperShouted -= Shout;
            CaptiveEvents.LockGrind -= Grind;
            CaptiveEvents.CageOpened -= Open;
            CaptiveEvents.PadlockDropped -= Drop;
            CaptiveEvents.HelperThrewStone -= Throw;
            CaptiveEvents.ItemStolen -= Rustle;
            CaptiveEvents.Stepped -= Step;
            CatwalkEvents.LadderRung -= Rung;
            CatwalkEvents.LookoutCalled -= Shout;
            CatwalkEvents.BoardCreak -= Creak;
            WorldEvents.OriginShifted -= Shift;
        }

        private void Shift(Vector3 offset) => _point += offset;

        private static void Play(string key, Vector3 at, float volume, float reach) =>
            OneShotAudio.PlayAt(RegionalClips.Pick(key), at, volume * RegionalClips.WallGain(at), 1f, reach);

        private static void Rung(Vector3 at) => Play("deck", at, .31f, 19f);

        private static void Step(Vector3 at, float speed)
        {
            var config = AudioBootstrap.LoadConfig();
            var surface = GroundSurfaces.Probe(at);
            float gain = EnemyFootsteps.Gain(config, surface, Mathf.InverseLerp(1f, 4.5f, speed));
            OneShotAudio.PlayAt(AudioBootstrap.Bank(config).Pick(surface), at,
                gain * RegionalClips.WallGain(at), 1f, config.EnemyStepDistance);
        }

        private static void Call(Vector3 at) => Play("call", at, .32f, 20f);
        private static void Shout(Vector3 at) => Play("call", at, .58f, 34f);
        private static void Grind(Vector3 at) => Play("lock", at, .26f, 14f);
        private static void Open(Vector3 at) => Play("bars", at, .36f, 19f);
        private static void Drop(Vector3 at) => Play("drop", at, .3f, 13f);
        private static void Creak(Vector3 at) => Play("creak", at, .65f, 32f);

        private static void Throw(Vector3 at, Vector3 target)
        {
            var clips = AudioBootstrap.LoadConfig().StoneThrowWhooshes;
            if (clips.Length > 0)
                OneShotAudio.PlayAt(clips[Random.Range(0, clips.Length)], at, .25f * RegionalClips.WallGain(at), 1f, 15f);
        }

        private static void Rustle(Vector3 at) =>
            OneShotAudio.PlayAt(AudioBootstrap.LoadConfig().BandageRustle, at, .15f * RegionalClips.WallGain(at), 1f, 5f);

        private void LateUpdate()
        {
            if (Time.deltaTime <= 0f) return;
            if (Time.time >= _nextProbe)
            {
                _nextProbe = Time.time + .2f;
                Probe(transform.position);
            }
            if (_detail == null) return;
            _detail.transform.position = _point;
            _detail.volume = Mathf.MoveTowards(_detail.volume, _level * AmbienceMix.Gain, .25f * Time.deltaTime);
            if (_detail.volume == 0f && _level == 0f && _detail.isPlaying) _detail.Stop();
        }

        private void Probe(Vector3 ear)
        {
            _level = 0f;
            MazeWorld world = MazeWorld.Instance;
            if (world == null) return;
            RegionBundle bundle = world.Streamer?.GetBundle(world.RegionAt(ear));
            if (bundle == null) return;
            bool deep = bundle.Region.Land == LandKind.Glebia;
            bool ash = bundle.Region.Land == LandKind.Popielisko;
            bool falling = Time.time >= _nextFall && WorldTremor.Strength > .1f;
            if (!deep && !ash && !falling) return;

            Vector3 wall = default;
            float best = 10f;
            if (deep || falling)
            {
                for (int i = 0; i < 8; i++)
                {
                    Vector3 dir = Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward;
                    if (!Physics.Raycast(ear, dir, out RaycastHit hit, best, GameLayers.WallMask, QueryTriggerInteraction.Ignore)) continue;
                    best = hit.distance;
                    wall = hit.point + hit.normal * .08f;
                }
                if (best < 10f && falling)
                {
                    Vector2Int tile = bundle.Region.WorldToTile(wall + (wall - ear).normalized * .16f);
                    if (bundle.Region.ContainsTile(tile.x, tile.y) && bundle.Region.IsWallTile(tile.x, tile.y))
                    {
                        Vector3 crown = wall;
                        crown.y = bundle.Region.WorldOrigin.y + bundle.Region.GetWallHeight(tile.x, tile.y);
                        Play("chips", crown, .24f, 32f);
                        _nextFall = Time.time + Random.Range(3f, 6f);
                    }
                }
            }
            if (!deep && !ash) return;

            Vector3 point = wall;
            bool propFound = false;
            float nearest = 64f;
            var props = bundle.Dressing.Props;
            for (int i = 0; i < props.Count; i++)
            {
                PropKind k = props[i].Kind;
                if (deep ? k != PropKind.GlebiaMonolith && k != PropKind.GlebiaMonolithLean && k != PropKind.GlebiaMonolithSplit
                    : k != PropKind.AshEmberStrip && k != PropKind.AshEmberPile && k != PropKind.AshEmberFissure) continue;
                Vector3 p = bundle.Region.RegionToWorld(props[i].Position) + Vector3.up * (deep ? 1.4f : .15f);
                float distance = (p - ear).sqrMagnitude;
                if (distance >= nearest) continue;
                point = p;
                nearest = distance;
                propFound = true;
            }
            if (!propFound && (!deep || best >= 5f)) return;
            string key = deep ? "vein_loop" : "embers_loop";
            if (_detail == null)
            {
                _detail = new GameObject("Regional detail").AddComponent<AudioSource>();
                _detail.transform.SetParent(transform, false);
                _detail.playOnAwake = false;
                _detail.loop = true;
                _detail.volume = 0f;
                RegionalClips.Spatial(_detail, 8f);
            }
            if (_loop != key || !_detail.isPlaying)
            {
                _loop = key;
                _detail.clip = RegionalClips.Pick(key);
                _detail.Play();
            }
            _point = point;
            _level = (deep ? propFound ? .055f : .021f : .12f) * RegionalClips.WallGain(point);
        }
    }
}
