using System;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Generation
{
    /// <summary>
    /// Everything that shapes a region apart from its seed. The defaults describe the
    /// stage 1 region; later each land supplies its own copy.
    /// </summary>
    [Serializable]
    public sealed class RegionSettings
    {
#if UNITY_EDITOR
        public bool PreviewAnomalies { get; set; }
#endif
        [Header("Region")]
        [SerializeField, Min(8)] private int _nodesX = 64;
        [SerializeField, Min(8)] private int _nodesY = 64;

        [Header("Chambers")]
        [SerializeField, Min(0)] private int _minChambers = 18;
        [SerializeField, Min(0)] private int _maxChambers = 26;
        [SerializeField, Min(2)] private int _minChamberSize = 3;
        [SerializeField, Min(2)] private int _maxChamberSize = 6;
        [SerializeField, Min(2)] private int _greatCourtyardMinSize = 7;
        [SerializeField, Min(2)] private int _greatCourtyardMaxSize = 9;
        [SerializeField, Range(1, 4)] private int _maxDoorsPerChamber = 4;

        [Header("Corridors")]
        [Tooltip("Share of growing-tree steps that continue from the newest cell. The rest pick a random cell, which starts a side branch.")]
        [SerializeField, Range(0f, 1f)] private float _newestPickRatio = 0.85f;
        [Tooltip("Chance to keep going straight when that is possible. Higher values give longer sight lines.")]
        [SerializeField, Range(0f, 1f)] private float _straightBias = 0.3f;

        [Header("Loops")]
        [Tooltip("Share of dead ends that get one more opening.")]
        [SerializeField, Range(0f, 1f)] private float _deadEndRemovalRatio = 0.35f;
        [Tooltip("Shortest loop, in nodes, that an opening may create on the first pass.")]
        [SerializeField, Min(6)] private int _minLoopLength = 8;

        [Header("Population")]
        [SerializeField, Min(0)] private int _enemySpawnCount = 16;
        [Tooltip("Shortest walk from the start to an enemy spawn, in metres.")]
        [SerializeField, Min(0f)] private float _minEnemyPathDistance = 60f;
        [SerializeField, Range(0f, 1f)] private float _lootDeadEndRatio = 0.6f;

        [Header("Walls")]
        [SerializeField, Min(1f)] private float _minWallHeight = 7f;
        [SerializeField, Min(1f)] private float _maxWallHeight = 12f;
        [SerializeField, Min(0.1f)] private float _wallHeightStep = 0.5f;
        [Tooltip("Size of one noise cell of the wall height, in metres.")]
        [SerializeField, Min(1f)] private float _wallHeightNoiseScale = 30f;
        [SerializeField, Min(1f)] private float _boundaryWallHeight = 18f;
        [SerializeField, Min(1f)] private float _gateWallHeight = 6f;
        [Tooltip("How far, in metres, a floor tile looks for walls when its sky openness is measured.")]
        [SerializeField, Min(4f)] private float _skyOpennessRange = 24f;

        /// <summary>Region width in nodes.</summary>
        public int NodesX { get => _nodesX; set => _nodesX = value; }

        /// <summary>Region depth in nodes (toward the Beacon).</summary>
        public int NodesY { get => _nodesY; set => _nodesY = value; }

        /// <summary>Fewest ordinary chambers to aim for; the start chamber and the great courtyard come on top.</summary>
        public int MinChambers { get => _minChambers; set => _minChambers = value; }

        public int MaxChambers { get => _maxChambers; set => _maxChambers = value; }

        /// <summary>Smallest side of an ordinary chamber, in nodes.</summary>
        public int MinChamberSize { get => _minChamberSize; set => _minChamberSize = value; }

        public int MaxChamberSize { get => _maxChamberSize; set => _maxChamberSize = value; }

        public int GreatCourtyardMinSize { get => _greatCourtyardMinSize; set => _greatCourtyardMinSize = value; }

        public int GreatCourtyardMaxSize { get => _greatCourtyardMaxSize; set => _greatCourtyardMaxSize = value; }

        public int MaxDoorsPerChamber { get => _maxDoorsPerChamber; set => _maxDoorsPerChamber = value; }

        public float NewestPickRatio { get => _newestPickRatio; set => _newestPickRatio = value; }

        public float StraightBias { get => _straightBias; set => _straightBias = value; }

        public float DeadEndRemovalRatio { get => _deadEndRemovalRatio; set => _deadEndRemovalRatio = value; }

        public int MinLoopLength { get => _minLoopLength; set => _minLoopLength = value; }

        public int EnemySpawnCount { get => _enemySpawnCount; set => _enemySpawnCount = value; }

        public float MinEnemyPathDistance { get => _minEnemyPathDistance; set => _minEnemyPathDistance = value; }

        public float LootDeadEndRatio { get => _lootDeadEndRatio; set => _lootDeadEndRatio = value; }

        public float MinWallHeight { get => _minWallHeight; set => _minWallHeight = value; }

        public float MaxWallHeight { get => _maxWallHeight; set => _maxWallHeight = value; }

        public float WallHeightStep { get => _wallHeightStep; set => _wallHeightStep = value; }

        public float WallHeightNoiseScale { get => _wallHeightNoiseScale; set => _wallHeightNoiseScale = value; }

        public float BoundaryWallHeight { get => _boundaryWallHeight; set => _boundaryWallHeight = value; }

        public float GateWallHeight { get => _gateWallHeight; set => _gateWallHeight = value; }

        public float SkyOpennessRange { get => _skyOpennessRange; set => _skyOpennessRange = value; }

        public RegionSettings Clone()
        {
            return (RegionSettings)MemberwiseClone();
        }

        /// <summary>Clamps every value into the range the generator can work with.</summary>
        public void Sanitize()
        {
            _nodesX = Mathf.Clamp(_nodesX, 8, 256);
            _nodesY = Mathf.Clamp(_nodesY, 8, 256);
            _minChamberSize = Mathf.Max(2, _minChamberSize);
            _maxChamberSize = Mathf.Max(_minChamberSize, _maxChamberSize);
            _greatCourtyardMinSize = Mathf.Max(2, _greatCourtyardMinSize);
            _greatCourtyardMaxSize = Mathf.Max(_greatCourtyardMinSize, _greatCourtyardMaxSize);
            _minChambers = Mathf.Max(0, _minChambers);
            _maxChambers = Mathf.Max(_minChambers, _maxChambers);
            _maxDoorsPerChamber = Mathf.Clamp(_maxDoorsPerChamber, 1, 4);
            _newestPickRatio = Mathf.Clamp01(_newestPickRatio);
            _straightBias = Mathf.Clamp01(_straightBias);
            _deadEndRemovalRatio = Mathf.Clamp01(_deadEndRemovalRatio);
            _minLoopLength = Mathf.Max(6, _minLoopLength);
            _enemySpawnCount = Mathf.Max(0, _enemySpawnCount);
            _minEnemyPathDistance = Mathf.Max(0f, _minEnemyPathDistance);
            _lootDeadEndRatio = Mathf.Clamp01(_lootDeadEndRatio);
            _minWallHeight = Mathf.Max(1f, _minWallHeight);
            _maxWallHeight = Mathf.Max(_minWallHeight, _maxWallHeight);
            _wallHeightStep = Mathf.Max(0.1f, _wallHeightStep);
            _wallHeightNoiseScale = Mathf.Max(1f, _wallHeightNoiseScale);
            _boundaryWallHeight = Mathf.Max(1f, _boundaryWallHeight);
            _gateWallHeight = Mathf.Max(1f, _gateWallHeight);
            _skyOpennessRange = Mathf.Max(4f, _skyOpennessRange);
        }
    }
}
