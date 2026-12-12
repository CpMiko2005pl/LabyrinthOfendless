using System;
using System.IO;
using System.Threading;
using LabyrinthOfEndless.Combat;
using LabyrinthOfEndless.Maze.Runtime;
using LabyrinthOfEndless.Player;
using LabyrinthOfEndless.Save;
using UnityEngine;

namespace LabyrinthOfEndless.Map
{
    // Observe the checkpoint's atomic rename. File notifications run on a worker;
    // all access to Unity and the live sketch stays on the main thread.
    public sealed class SketchCheckpoint : MonoBehaviour
    {
        private FileSystemWatcher _watch;
        private Sketchbook _book;
        private PlayerCharacter _player;
        private int _changed;
        private bool _restored;
        private string _checkpointPath;

        private void Awake()
        {
            _player = GetComponent<PlayerCharacter>();
            _book = GetComponent<Sketchbook>();
            _player.Health.Died += OnDeath;
            SaveContinue.BarSavedDoor += Restore;
            _checkpointPath = GameSaveFile.DefaultPath;
            string folder = Path.GetDirectoryName(_checkpointPath);
            try
            {
                Directory.CreateDirectory(folder);
                _watch = new FileSystemWatcher(folder, Path.GetFileName(_checkpointPath));
                _watch.NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite;
                _watch.Changed += OnWrite;
                _watch.Created += OnWrite;
                _watch.Renamed += OnRename;
                _watch.EnableRaisingEvents = true;
            }
            catch (Exception e) when (IsFileError(e))
            {
                Debug.LogWarning("[Sketchbook] " + e.Message);
            }
        }

        private void OnWrite(object sender, FileSystemEventArgs e) => Interlocked.Exchange(ref _changed, 1);
        private void OnRename(object sender, RenamedEventArgs e) => Interlocked.Exchange(ref _changed, 1);

        private void LateUpdate()
        {
            if (Interlocked.Exchange(ref _changed, 0) == 1) Save();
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
            _watch?.Dispose();
        }
    }
}
