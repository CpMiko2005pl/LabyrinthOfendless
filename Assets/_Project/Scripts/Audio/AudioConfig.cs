using UnityEngine;

namespace LabyrinthOfEndless.Audio
{
    /// <summary>
    /// Which sounds the game plays and how loud (DESIGN.md 8). The game loads the asset at
    /// Resources/<see cref="ResourcePath"/>; while there is none it stays silent apart from the
    /// pistol and the enemies' own voices. Tools/Labyrinth/Audio/Build Audio Assets creates the asset.
    /// Footsteps and impacts are cut into single sounds and evened out when the game starts, so
    /// the volumes below compare like with like.
    /// </summary>
    [CreateAssetMenu(fileName = "AudioConfig", menuName = "Labyrinth/Audio Config")]
    public sealed class AudioConfig : ScriptableObject
    {
        /// <summary>Path of the asset under a Resources folder, without extension.</summary>
        public const string ResourcePath = "Audio/AudioConfig";

        [Header("Footsteps")]
        [SerializeField] private AudioClip[] _stoneSteps = new AudioClip[0];
        [SerializeField] private AudioClip[] _gravelSteps = new AudioClip[0];
        [SerializeField] private AudioClip[] _grassSteps = new AudioClip[0];
        [SerializeField] private AudioClip[] _leafSteps = new AudioClip[0];
        [SerializeField] private AudioClip[] _mudSteps = new AudioClip[0];
        [SerializeField, Range(0f, 1f)] private float _stoneVolume = 0.8f;
        [SerializeField, Range(0f, 1f)] private float _gravelVolume = 0.9f;
        [SerializeField, Range(0f, 1f)] private float _grassVolume = 0.7f;
        [SerializeField, Range(0f, 1f)] private float _leafVolume = 0.8f;
        [SerializeField, Range(0f, 1f)] private float _mudVolume = 0.9f;

        [Header("Player's own steps")]
        [SerializeField, Range(0f, 1f)] private float _walkVolume = 0.28f;
        [SerializeField, Range(0f, 1f)] private float _sprintVolume = 0.42f;
        [SerializeField, Range(0f, 1f)] private float _crouchVolume = 0.12f;
        [SerializeField] private AudioClip[] _landingClips = new AudioClip[0];
        [SerializeField, Range(0f, 1f)] private float _landingVolume = 0.6f;

        [Header("Enemies' steps (m)")]
        [SerializeField, Range(0f, 1f)] private float _enemyStepVolume = 0.75f;
        [SerializeField, Min(1f)] private float _enemyStepDistance = 22f;

        [Header("Bullet impacts (m)")]
        [SerializeField] private AudioClip[] _groundImpacts = new AudioClip[0];
        [SerializeField] private AudioClip[] _stoneImpacts = new AudioClip[0];
        [SerializeField] private AudioClip[] _ricochets = new AudioClip[0];
        [SerializeField] private AudioClip[] _fleshImpacts = new AudioClip[0];
        [SerializeField, Range(0f, 1f)] private float _ricochetChance = 0.3f;
        [SerializeField, Range(0f, 1f)] private float _impactVolume = 0.55f;
        [SerializeField, Min(1f)] private float _impactDistance = 45f;

        [Header("Pistol handling")]
        [Tooltip("A file with the slide racked back and released; only the release is played.")]
        [SerializeField] private AudioClip _slideRackClip;
        [SerializeField, Min(0f)] private float _slideReleaseStart;
        [SerializeField, Min(0f)] private float _slideReleaseLength;
        [SerializeField, Range(0f, 1f)] private float _slideVolume = 0.6f;

        [Header("Item sounds")]
        [SerializeField] private AudioClip[] _stoneThrowWhooshes = new AudioClip[0];
        [SerializeField] private AudioClip[] _thrownStoneImpacts = new AudioClip[0];
        [SerializeField] private AudioClip[] _stoneGravelImpacts = new AudioClip[0];
        [SerializeField] private AudioClip[] _stoneWaterImpacts = new AudioClip[0];
        [SerializeField] private AudioClip[] _sketchbookPageFlips = new AudioClip[0];
        [SerializeField] private AudioClip[] _sketchbookPencilWrites = new AudioClip[0];
        [SerializeField] private AudioClip _traderWallKnock;
        [SerializeField] private AudioClip _traderCoinClink;
        [SerializeField] private AudioClip _traderShutterSlide;
        [SerializeField] private AudioClip _bloodDrip;
        [SerializeField] private AudioClip _cultistChantLoop;
        [SerializeField, Range(0f, 1f)] private float _cultistChantVolume = 0.12f;
        [SerializeField, Min(1f)] private float _cultistChantDistance = 36f;
        [SerializeField, Range(0f, 1f)] private float _stoneThrowVolume = 0.25f;
        [SerializeField, Range(0f, 1f)] private float _thrownStoneImpactVolume = 0.4f;
        [SerializeField, Min(1f)] private float _thrownStoneImpactDistance = 35f;
        [SerializeField, Range(0f, 1f)] private float _sketchbookPageVolume = 0.28f;
        [SerializeField, Range(0f, 1f)] private float _sketchbookPencilVolume = 0.22f;
        [SerializeField, Range(0f, 1f)] private float _traderWallKnockVolume = 0.34f;
        [SerializeField, Range(0f, 1f)] private float _traderCoinClinkVolume = 0.3f;
        [SerializeField, Range(0f, 1f)] private float _traderShutterVolume = 0.4f;
        [SerializeField, Min(1f)] private float _traderSoundDistance = 20f;
        [SerializeField, Range(0f, 1f)] private float _bloodDripVolume = 0.12f;
        [SerializeField, Min(0.5f)] private float _bloodDripInterval = 4f;
        [SerializeField, Min(1f)] private float _bloodDripDistance = 5f;

        [Header("Player")]
        [SerializeField] private AudioClip[] _breathingClips = new AudioClip[0];
        [SerializeField] private AudioClip[] _painGrunts = new AudioClip[0];
        [SerializeField] private AudioClip _uiHover;
        [SerializeField] private AudioClip _uiClick;
        [SerializeField] private AudioClip _flashlightClick;
        [SerializeField] private AudioClip _bandageRustle;
        [SerializeField, Range(0f, 1f)] private float _breathingVolume = 0.34f;
        [SerializeField, Range(0f, 1f)] private float _painGruntVolume = 0.42f;
        [SerializeField, Range(0f, 1f)] private float _flashlightClickVolume = 0.18f;
        [SerializeField, Range(0f, 1f)] private float _bandageRustleVolume = 0.3f;

        [Header("Wind")]
        [SerializeField] private AudioClip _windLoop;
        [SerializeField, Range(0f, 1f)] private float _windCorridorVolume = 0.22f;
        [SerializeField, Range(0f, 1f)] private float _windChamberVolume = 0.5f;
        [SerializeField, Min(0.1f)] private float _windCrossfade = 4f;

        [Header("Night")]
        [SerializeField] private AudioClip _nightInsectsLoop;
        [SerializeField, Range(0f, 1f)] private float _nightInsectsVolume = 0.32f;
        [SerializeField, Min(0.1f)] private float _nightInsectsCrossfade = 6f;
        [SerializeField] private AudioClip[] _nightBirdCalls = new AudioClip[0];
        [SerializeField, Min(1f)] private float _minNightBirdInterval = 24f;
        [SerializeField, Min(1f)] private float _maxNightBirdInterval = 48f;
        [SerializeField, Min(1f)] private float _minNightBirdDistance = 14f;
        [SerializeField, Min(1f)] private float _maxNightBirdDistance = 30f;

        [Header("Land ambience")]
        [SerializeField] private AudioClip _marshWildlifeLoop;
        [SerializeField] private AudioClip _marshWaterLoop;
        [SerializeField] private AudioClip _deadForestWindLoop;
        [SerializeField] private AudioClip _deadForestBranchesLoop;
        [SerializeField] private AudioClip _deadForestLeavesLoop;
        [SerializeField, Range(0f, 1f)] private float _marshWildlifeVolume = 0.24f;
        [SerializeField, Range(0f, 1f)] private float _marshWaterVolume = 0.12f;
        [SerializeField, Range(0f, 1f)] private float _deadForestWindVolume = 0.3f;
        [SerializeField, Range(0f, 1f)] private float _deadForestBranchesVolume = 0.18f;
        [SerializeField, Range(0f, 1f)] private float _deadForestLeavesVolume = 0.14f;

        [Header("Dread")]
        [SerializeField] private AudioClip _dreadDroneLoop;
        [SerializeField] private AudioClip _heartbeatLoop;
        [SerializeField, Range(0f, 1f)] private float _dreadDroneVolume = 0.28f;
        [SerializeField, Range(0f, 1f)] private float _heartbeatVolume = 0.42f;

        [Header("World events")]
        [SerializeField] private AudioClip _duskBell;
        [SerializeField, Range(0f, 1f)] private float _duskBellVolume = 0.46f;
        [SerializeField] private AudioClip _gateSlam;
        [SerializeField] private AudioClip _shiftScrape;
        [SerializeField] private AudioClip _shiftRumble;
        [SerializeField, Range(0f, 1f)] private float _gateSlamVolume = 0.68f;
        [SerializeField, Range(0f, 1f)] private float _shiftScrapeVolume = 0.54f;
        [SerializeField, Min(1f)] private float _worldEventDistance = 75f;

        [Header("Hunters")]
        [SerializeField] private AudioClip _hunterWhistle;
        [SerializeField] private AudioClip _hunterHorn;
        [SerializeField, Range(0f, 1f)] private float _hunterWhistleVolume = 0.5f;
        [SerializeField, Min(1f)] private float _hunterWhistleDistance = 110f;
        [SerializeField, Range(0f, 1f)] private float _hunterHornVolume = 0.55f;
        [SerializeField, Min(1f)] private float _hunterHornDistance = 220f;

        [Header("Crows (s, m)")]
        [SerializeField] private AudioClip[] _crowCalls = new AudioClip[0];
        [SerializeField, Min(1f)] private float _minCrowInterval = 9f;
        [SerializeField, Min(1f)] private float _maxCrowInterval = 28f;
        [SerializeField, Min(1f)] private float _minCrowDistance = 25f;
        [SerializeField, Min(1f)] private float _maxCrowDistance = 70f;
        [SerializeField, Range(0f, 1f)] private float _crowVolume = 0.5f;
        [Tooltip("Crows taking off together, after a loud noise such as a shot.")]
        [SerializeField] private AudioClip _crowFlock;
        [SerializeField, Min(1f)] private float _flockTriggerRadius = 50f;
        [SerializeField, Min(0f)] private float _flockCooldown = 30f;
        [SerializeField, Range(0f, 1f)] private float _flockVolume = 0.6f;

        [Header("Chase music")]
        [SerializeField] private AudioClip _chaseDrumLoop;
        [SerializeField] private AudioClip _chaseDrumAccentLoop;
        [SerializeField, Min(0.01f)] private float _chaseDrumCrossfade = 0.12f;
        [SerializeField, Min(0.01f)] private float _chaseMusicRiseRate = 3f;
        [SerializeField, Min(0.01f)] private float _chaseMusicFallRate = 0.12f;
        [SerializeField, Range(0f, 1f)] private float _chaseDrumVolume = 0.34f;
        [SerializeField, Range(0f, 1f)] private float _chaseDrumAccentVolume = 0.28f;

        [Header("Reverb")]
        [SerializeField] private AudioReverbPreset _corridorReverb = AudioReverbPreset.Alley;
        [SerializeField] private AudioReverbPreset _chamberReverb = AudioReverbPreset.Quarry;
        [Tooltip("Sky openness above which a place counts as a chamber, and below which it counts as a corridor again.")]
        [SerializeField] private Vector2 _chamberOpenness = new Vector2(0.35f, 0.5f);

        private AudioClip[] _expandedLeaves;

        private AudioClip[] JoinLeaves()
        {
            AudioClip[] extra = RegionalClips.Get("leaves");
            var result = new AudioClip[_leafSteps.Length + extra.Length];
            _leafSteps.CopyTo(result, 0);
            extra.CopyTo(result, _leafSteps.Length);
            return result;
        }

        public AudioClip[] Steps(GroundSurface surface)
        {
            switch (surface)
            {
                case GroundSurface.Gravel:
                    return _gravelSteps;
                case GroundSurface.Grass:
                    return _grassSteps;
                case GroundSurface.Leaves:
                    return _expandedLeaves ??= JoinLeaves();
                case GroundSurface.Water:
                    return RegionalClips.Get("water");
                case GroundSurface.Deck:
                    return RegionalClips.Get("deck");
                case GroundSurface.Ash:
                    return RegionalClips.Get("ash");
                case GroundSurface.Mud:
                    return _mudSteps;
                default:
                    return _stoneSteps;
            }
        }

        public float StepVolume(GroundSurface surface)
        {
            switch (surface)
            {
                case GroundSurface.Gravel:
                    return _gravelVolume;
                case GroundSurface.Grass:
                    return _grassVolume;
                case GroundSurface.Leaves:
                    return _leafVolume;
                case GroundSurface.Water:
                    return 1f;
                case GroundSurface.Mud:
                    return _mudVolume;
                case GroundSurface.Ash:
                    // Ash muffles a step to about half of stone (Popielisko sheet §5).
                    return _stoneVolume * 0.5f;
                default:
                    return _stoneVolume;
            }
        }

        public float WalkVolume => _walkVolume;
        public float SprintVolume => _sprintVolume;
        public float CrouchVolume => _crouchVolume;
        public AudioClip[] LandingClips => _landingClips;
        public float LandingVolume => _landingVolume;

        public float EnemyStepVolume => _enemyStepVolume;

        /// <summary>Distance at which an enemy's steps fade out.</summary>
        public float EnemyStepDistance => _enemyStepDistance;

        public AudioClip[] GroundImpacts => _groundImpacts;
        public AudioClip[] StoneImpacts => _stoneImpacts;
        public AudioClip[] Ricochets => _ricochets;
        public AudioClip[] FleshImpacts => _fleshImpacts;
        public float RicochetChance => _ricochetChance;
        public float ImpactVolume => _impactVolume;
        public float ImpactDistance => _impactDistance;

        public AudioClip SlideRackClip => _slideRackClip;
        public float SlideReleaseStart => _slideReleaseStart;
        public float SlideReleaseLength => _slideReleaseLength;
        public float SlideVolume => _slideVolume;

        public AudioClip[] StoneThrowWhooshes => _stoneThrowWhooshes;

        public AudioClip[] ThrownStoneImpacts(GroundSurface surface)
        {
            switch (surface)
            {
                case GroundSurface.Gravel:
                    return _stoneGravelImpacts;
                case GroundSurface.Leaves:
                    return Steps(GroundSurface.Leaves);
                case GroundSurface.Water:
                    return _stoneWaterImpacts;
                case GroundSurface.Grass:
                    return _grassSteps;
                case GroundSurface.Mud:
                    return _mudSteps;
                default:
                    return _thrownStoneImpacts;
            }
        }

        public AudioClip[] SketchbookPageFlips => _sketchbookPageFlips;
        public AudioClip[] SketchbookPencilWrites => _sketchbookPencilWrites;
        public AudioClip TraderWallKnock => _traderWallKnock;
        public AudioClip TraderCoinClink => _traderCoinClink;
        public AudioClip TraderShutterSlide => _traderShutterSlide;
        public AudioClip BloodDrip => _bloodDrip;
        public AudioClip CultistChantLoop => _cultistChantLoop;
        public float CultistChantVolume => _cultistChantVolume;
        public float CultistChantDistance => _cultistChantDistance;
        public float StoneThrowVolume => _stoneThrowVolume;
        public float ThrownStoneImpactVolume => _thrownStoneImpactVolume;
        public float ThrownStoneImpactDistance => _thrownStoneImpactDistance;
        public float SketchbookPageVolume => _sketchbookPageVolume;
        public float SketchbookPencilVolume => _sketchbookPencilVolume;
        public float TraderWallKnockVolume => _traderWallKnockVolume;
        public float TraderCoinClinkVolume => _traderCoinClinkVolume;
        public float TraderShutterVolume => _traderShutterVolume;
        public float TraderSoundDistance => _traderSoundDistance;
        public float BloodDripVolume => _bloodDripVolume;
        public float BloodDripInterval => _bloodDripInterval;
        public float BloodDripDistance => _bloodDripDistance;
        public AudioClip[] BreathingClips => _breathingClips;
        public AudioClip[] PainGrunts => _painGrunts;
        public AudioClip UiHover => _uiHover;
        public AudioClip UiClick => _uiClick;
        public AudioClip FlashlightClick => _flashlightClick;
        public AudioClip BandageRustle => _bandageRustle;
        public float BreathingVolume => _breathingVolume;
        public float PainGruntVolume => _painGruntVolume;
        public float FlashlightClickVolume => _flashlightClickVolume;
        public float BandageRustleVolume => _bandageRustleVolume;

        public AudioClip WindLoop => _windLoop;
        public float WindCorridorVolume => _windCorridorVolume;
        public float WindChamberVolume => _windChamberVolume;
        public float WindCrossfade => _windCrossfade;

        public AudioClip NightInsectsLoop => _nightInsectsLoop;
        public float NightInsectsVolume => _nightInsectsVolume;
        public float NightInsectsCrossfade => _nightInsectsCrossfade;
        public AudioClip[] NightBirdCalls => _nightBirdCalls;
        public float MinNightBirdInterval => _minNightBirdInterval;
        public float MaxNightBirdInterval => Mathf.Max(_minNightBirdInterval, _maxNightBirdInterval);
        public float MinNightBirdDistance => _minNightBirdDistance > 0f ? _minNightBirdDistance : 14f;
        public float MaxNightBirdDistance => Mathf.Max(MinNightBirdDistance, _maxNightBirdDistance > 0f ? _maxNightBirdDistance : 30f);

        public AudioClip MarshWildlifeLoop => _marshWildlifeLoop;
        public AudioClip MarshWaterLoop => _marshWaterLoop;
        public AudioClip DeadForestWindLoop => _deadForestWindLoop;
        public AudioClip DeadForestBranchesLoop => _deadForestBranchesLoop;
        public AudioClip DeadForestLeavesLoop => _deadForestLeavesLoop;
        public float MarshWildlifeVolume => _marshWildlifeVolume;
        public float MarshWaterVolume => _marshWaterVolume;
        public float DeadForestWindVolume => _deadForestWindVolume;
        public float DeadForestBranchesVolume => _deadForestBranchesVolume;
        public float DeadForestLeavesVolume => _deadForestLeavesVolume;

        public AudioClip DreadDroneLoop => _dreadDroneLoop;
        public AudioClip HeartbeatLoop => _heartbeatLoop;
        public float DreadDroneVolume => _dreadDroneVolume;
        public float HeartbeatVolume => _heartbeatVolume;
        public AudioClip DuskBell => _duskBell;
        public float DuskBellVolume => _duskBellVolume;
        public AudioClip GateSlam => _gateSlam;
        public AudioClip ShiftScrape => _shiftScrape;
        public AudioClip ShiftRumble => _shiftRumble;
        public float GateSlamVolume => _gateSlamVolume;
        public float ShiftScrapeVolume => _shiftScrapeVolume;
        public float WorldEventDistance => _worldEventDistance;
        public AudioClip HunterWhistle => _hunterWhistle;
        public AudioClip HunterHorn => _hunterHorn;
        public float HunterWhistleVolume => _hunterWhistleVolume;
        public float HunterWhistleDistance => _hunterWhistleDistance;
        public float HunterHornVolume => _hunterHornVolume;
        public float HunterHornDistance => _hunterHornDistance;

        public AudioClip[] CrowCalls => _crowCalls;
        public float MinCrowInterval => _minCrowInterval;
        public float MaxCrowInterval => Mathf.Max(_minCrowInterval, _maxCrowInterval);
        public float MinCrowDistance => _minCrowDistance;
        public float MaxCrowDistance => Mathf.Max(_minCrowDistance, _maxCrowDistance);
        public float CrowVolume => _crowVolume;
        public AudioClip CrowFlock => _crowFlock;

        /// <summary>Noises that carry at least this far scare the crows up.</summary>
        public float FlockTriggerRadius => _flockTriggerRadius;

        public float FlockCooldown => _flockCooldown;
        public float FlockVolume => _flockVolume;

        public AudioClip ChaseDrumLoop => _chaseDrumLoop;
        public AudioClip ChaseDrumAccentLoop => _chaseDrumAccentLoop;
        public float ChaseDrumCrossfade => _chaseDrumCrossfade;
        public float ChaseMusicRiseRate => _chaseMusicRiseRate;
        public float ChaseMusicFallRate => _chaseMusicFallRate;
        public float ChaseDrumVolume => _chaseDrumVolume;
        public float ChaseDrumAccentVolume => _chaseDrumAccentVolume;

        public AudioReverbPreset CorridorReverb => _corridorReverb;
        public AudioReverbPreset ChamberReverb => _chamberReverb;

        /// <summary>x: back to corridor below this openness; y: chamber above it.</summary>
        public Vector2 ChamberOpenness => _chamberOpenness;

#if UNITY_EDITOR
        /// <summary>Fills in the clips the asset builder finds. Volumes and timings are left alone.</summary>
        public void SetGeneratedContent(
            AudioClip[] stone, AudioClip[] gravel, AudioClip[] grass, AudioClip[] leaves, AudioClip[] mud, AudioClip[] landing,
            AudioClip[] groundImpacts, AudioClip[] stoneImpacts, AudioClip[] ricochets, AudioClip[] fleshImpacts,
            AudioClip slideRack, float slideReleaseStart, float slideReleaseLength,
            AudioClip windLoop, AudioClip nightInsectsLoop, AudioClip[] nightBirdCalls,
            AudioClip[] crowCalls, AudioClip crowFlock, AudioClip chaseDrumLoop, AudioClip chaseDrumAccentLoop)
        {
            _stoneSteps = stone;
            _gravelSteps = gravel;
            _grassSteps = grass;
            _leafSteps = leaves;
            _expandedLeaves = null;
            _mudSteps = mud;
            _landingClips = landing;
            _groundImpacts = groundImpacts;
            _stoneImpacts = stoneImpacts;
            _ricochets = ricochets;
            _fleshImpacts = fleshImpacts;
            _slideRackClip = slideRack;
            _slideReleaseStart = slideReleaseStart;
            _slideReleaseLength = slideReleaseLength;
            _windLoop = windLoop;
            _nightInsectsLoop = nightInsectsLoop;
            _nightBirdCalls = nightBirdCalls;
            _crowCalls = crowCalls;
            _crowFlock = crowFlock;
            _chaseDrumLoop = chaseDrumLoop;
            _chaseDrumAccentLoop = chaseDrumAccentLoop;
            if (_minNightBirdDistance <= 0f)
            {
                _minNightBirdDistance = 14f;
            }

            if (_maxNightBirdDistance < _minNightBirdDistance)
            {
                _maxNightBirdDistance = 30f;
            }
        }

        /// <summary>Assigns the land-specific loops found by the audio asset builder.</summary>
        public void SetLandAmbienceContent(
            AudioClip marshWildlife, AudioClip marshWater, AudioClip deadForestWind,
            AudioClip deadForestBranches, AudioClip deadForestLeaves)
        {
            _marshWildlifeLoop = marshWildlife;
            _marshWaterLoop = marshWater;
            _deadForestWindLoop = deadForestWind;
            _deadForestBranchesLoop = deadForestBranches;
            _deadForestLeavesLoop = deadForestLeaves;
        }

        /// <summary>Assigns the dread layers found by the audio asset builder.</summary>
        public void SetDreadAudioContent(AudioClip drone, AudioClip heartbeat)
        {
            _dreadDroneLoop = drone;
            _heartbeatLoop = heartbeat;
        }

        public void SetWorldEventContent(AudioClip duskBell, AudioClip gateSlam, AudioClip shiftScrape, AudioClip rumble)
        {
            _duskBell = duskBell;
            _gateSlam = gateSlam;
            _shiftScrape = shiftScrape;
            _shiftRumble = rumble;
        }

        public void SetHunterSignalContent(AudioClip whistle, AudioClip horn)
        {
            _hunterWhistle = whistle;
            _hunterHorn = horn;
        }

        public void SetInteractionAudioContent(
            AudioClip[] stoneThrowWhooshes, AudioClip[] thrownStoneImpacts, AudioClip[] stoneGravelImpacts,
            AudioClip[] stoneWaterImpacts, AudioClip[] sketchbookPageFlips, AudioClip[] sketchbookPencilWrites,
            AudioClip traderWallKnock, AudioClip traderCoinClink, AudioClip traderShutterSlide, AudioClip bloodDrip)
        {
            _stoneThrowWhooshes = stoneThrowWhooshes;
            _thrownStoneImpacts = thrownStoneImpacts;
            _stoneGravelImpacts = stoneGravelImpacts;
            _stoneWaterImpacts = stoneWaterImpacts;
            _sketchbookPageFlips = sketchbookPageFlips;
            _sketchbookPencilWrites = sketchbookPencilWrites;
            _traderWallKnock = traderWallKnock;
            _traderCoinClink = traderCoinClink;
            _traderShutterSlide = traderShutterSlide;
            _bloodDrip = bloodDrip;
        }

        public void SetMenuAudioContent(AudioClip hover, AudioClip click)
        {
            _uiHover = hover;
            _uiClick = click;
        }

        public void SetPlayerAudioContent(
            AudioClip[] breathing, AudioClip[] painGrunts, AudioClip flashlightClick, AudioClip bandageRustle)
        {
            _breathingClips = breathing;
            _painGrunts = painGrunts;
            _flashlightClick = flashlightClick;
            _bandageRustle = bandageRustle;
        }

        public void SetCultistAudioContent(AudioClip chantLoop)
        {
            _cultistChantLoop = chantLoop;
        }
#endif
    }
}
