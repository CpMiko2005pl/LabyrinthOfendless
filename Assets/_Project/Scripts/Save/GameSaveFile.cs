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
    /// then swapped in, so a crash mid-write leaves the previous save whole.
    /// </summary>
    public static class GameSaveFile
    {
        public const string FileName = "labyrinth-save.txt";

        public static string DefaultPath => Path.Combine(Application.persistentDataPath, FileName);

        public static bool Exists(string path)
        {
            return !string.IsNullOrEmpty(path) && File.Exists(path);
        }

        public static event System.Action CheckpointWritten;

        public static void Write(string path, GameSave save)
        {
            WriteAtomic(path, save);
            if (path == DefaultPath)
            {
                HideoutCheckpoint.OnCheckpointWritten(save);
                CheckpointWritten?.Invoke();
            }
        }

        private static void WriteAtomic(string path, GameSave save)
        {
            string folder = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(folder))
            {
                Directory.CreateDirectory(folder);
            }

            string temporary = path + ".tmp";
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
                catch (System.Exception exception) when (exception is IOException || exception is System.PlatformNotSupportedException)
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
            if (!Exists(path))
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

        public static void Delete(string path)
        {
            if (Exists(path))
            {
                File.Delete(path);
            }
        }
    }
}
