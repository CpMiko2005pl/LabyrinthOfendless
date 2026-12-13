using System.IO;
using UnityEngine;

namespace LabyrinthOfEndless.Save
{
    /// <summary>What lies at the save path.</summary>
    public enum SaveFileState
    {
        None,
        Readable,
        Damaged,
    }

    /// <summary>
    /// The single checkpoint file. One life: death removes it. Written to a temporary file first and
    /// then swapped in, so a crash mid-write leaves the previous save whole. Where the swap cannot
    /// replace (the fallback deletes and moves), a crash between the two leaves only the whole
    /// <c>.tmp</c>, and reading falls back to it; death removes both.
    /// </summary>
    public static class GameSaveFile
    {
        public const string FileName = "labyrinth-save.txt";

        public static string DefaultPath => Path.Combine(Application.persistentDataPath, FileName);

        public static bool Exists(string path)
        {
            return !string.IsNullOrEmpty(path) && (File.Exists(path) || File.Exists(TemporaryOf(path)));
        }

        /// <summary>The file a save is written to before it is swapped in.</summary>
        public static string TemporaryOf(string path) => path + ".tmp";

        public static event System.Action CheckpointWritten;

        public static void Write(string path, GameSave save)
        {
            if (!TryWrite(path, save))
            {
                return;
            }

            if (path == DefaultPath)
            {
                HideoutCheckpoint.OnCheckpointWritten(save);
                CheckpointWritten?.Invoke();
            }
        }

        /// <summary>
        /// Writes the checkpoint to the temporary file and swaps it in. False when the disk
        /// refused (a locked or synchronising file, a full disk): the previous save is then
        /// still the one on disk, whole, and no checkpoint is announced. Never throws for a
        /// refused write, so a failed save cannot throw into the player.
        /// </summary>
        public static bool TryWrite(string path, GameSave save)
        {
            try
            {
                WriteAtomic(path, save);
                return true;
            }
            catch (System.Exception exception) when (exception is IOException
                || exception is System.UnauthorizedAccessException
                || exception is System.PlatformNotSupportedException
                || exception is System.NotSupportedException)
            {
                Debug.LogWarning("[Save] Could not write the checkpoint to " + path + ": " + exception.Message);
                return false;
            }
        }

        private static void WriteAtomic(string path, GameSave save)
        {
            string folder = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(folder))
            {
                Directory.CreateDirectory(folder);
            }

            string temporary = TemporaryOf(path);
            using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(stream))
            {
                save.Write(writer);
                writer.Flush();
                stream.Flush(true);
            }

            if (File.Exists(path))
            {
                try
                {
                    File.Replace(temporary, path, null);
                    return;
                }
                catch (System.Exception exception) when (exception is IOException
                    || exception is System.UnauthorizedAccessException
                    || exception is System.PlatformNotSupportedException
                    || exception is System.NotSupportedException)
                {
                    File.Delete(path);
                }
            }

            File.Move(temporary, path);
        }

        /// <summary>Whether there is a save, and whether it can be read.</summary>
        public static SaveFileState Probe(string path)
        {
            if (!Exists(path))
            {
                return SaveFileState.None;
            }

            return TryRead(path, out _) ? SaveFileState.Readable : SaveFileState.Damaged;
        }

        public static bool TryRead(string path, out GameSave save)
        {
            save = null;
            if (string.IsNullOrEmpty(path))
            {
                return false;
            }

            // The main file first; a whole temporary one only when the main is gone or cut short.
            return TryReadOne(path, out save) || TryReadOne(TemporaryOf(path), out save);
        }

        private static bool TryReadOne(string path, out GameSave save)
        {
            save = null;
            if (!File.Exists(path))
            {
                return false;
            }

            try
            {
                using (var reader = new StreamReader(path))
                {
                    return GameSave.TryRead(reader, out save);
                }
            }
            catch (IOException)
            {
                return false;
            }
            catch (System.UnauthorizedAccessException)
            {
                return false;
            }
        }

        /// <summary>Removes the save and any temporary copy, so nothing can come back after a death.</summary>
        public static void Delete(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            if (File.Exists(path))
            {
                File.Delete(path);
            }

            if (File.Exists(TemporaryOf(path)))
            {
                File.Delete(TemporaryOf(path));
            }
        }
    }
}
