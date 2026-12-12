using System;
using System.IO;
using LabyrinthOfEndless.Combat;
using LabyrinthOfEndless.Maze.Runtime;
using LabyrinthOfEndless.Player;
using LabyrinthOfEndless.Save;
using UnityEngine;

namespace LabyrinthOfEndless.Map
{
    public sealed class SketchCheckpoint : MonoBehaviour
    {
        private Sketchbook _book;
        private PlayerCharacter _player;
        private bool _restored;
        private string _checkpointPath;

        private void Awake()
        {
            _player = GetComponent<PlayerCharacter>();
            _book = GetComponent<Sketchbook>();
            _player.Health.Died += OnDeath;
            SaveContinue.BarSavedDoor += Restore;
            _checkpointPath = GameSaveFile.DefaultPath;
            GameSaveFile.CheckpointWritten += Save;
        }

        private void Save()
        {
            if (_player.Health.IsDead || !File.Exists(_checkpointPath) || MazeWorld.Instance == null) return;
            try
            {
                var archive = new SketchArchive { pages = _book.Pages, seed = MazeWorld.Instance.Seed,
                    checkpointTicks = File.GetLastWriteTimeUtc(_checkpointPath).Ticks };
                archive.Write(SketchArchive.DefaultPath);
            }
            catch (Exception e) when (IsFileError(e))
            {
                Debug.LogWarning("[Sketchbook] " + e.Message);
            }
        }

        private void Restore(long hideout)
        {
            if (_restored) return;
            _restored = true;
            try
            {
                var archive = SketchArchive.Read(SketchArchive.DefaultPath, MazeWorld.Instance.Seed);
                if (archive != null && archive.checkpointTicks == File.GetLastWriteTimeUtc(_checkpointPath).Ticks)
                    _book.Restore(archive.pages);
            }
            catch (Exception e) when (IsFileError(e))
            {
                Debug.LogWarning("[Sketchbook] " + e.Message);
            }
        }

        private void OnDeath(DamageInfo damage)
        {
            try { File.Delete(SketchArchive.DefaultPath); }
            catch (Exception e) when (IsFileError(e)) { Debug.LogWarning("[Sketchbook] " + e.Message); }
        }

        private static bool IsFileError(Exception e) =>
            e is IOException || e is UnauthorizedAccessException || e is ArgumentException;

        private void OnDestroy()
        {
            SaveContinue.BarSavedDoor -= Restore;
            if (_player != null && _player.Health != null) _player.Health.Died -= OnDeath;
            GameSaveFile.CheckpointWritten -= Save;
        }
    }
}
