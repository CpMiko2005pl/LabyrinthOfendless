using System.IO;
using UnityEngine;

namespace LabyrinthOfEndless.Save
{
    /// <summary>The single checkpoint file. One life: death removes it.</summary>
    public static class GameSaveFile
    {
        public const string FileName = "labyrinth-save.txt";

        public static string DefaultPath => Path.Combine(Application.persistentDataPath, FileName);

        public static bool Exists(string path)
        {
            return !string.IsNullOrEmpty(path) && File.Exists(path);
        }

        public static void Write(string path, GameSave save)
        {
            string folder = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(folder))
            {
                Directory.CreateDirectory(folder);
            }

            using (var writer = new StreamWriter(path))
            {
                save.Write(writer);
            }
        }

        public static bool TryRead(string path, out GameSave save)
        {
            save = null;
            if (!Exists(path))
            {
                return false;
            }

            using (var reader = new StreamReader(path))
            {
                return GameSave.TryRead(reader, out save);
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
