using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace LabyrinthOfEndless.Map
{
    [Serializable]
    public sealed class SketchArchive
    {
        public int version = 1;
        public int seed;
        public long checkpointTicks;
        public List<SketchPage> pages;

        public static string DefaultPath => Path.Combine(Application.persistentDataPath, "sketchbook.json");

        public void Write(string path)
        {
            string temporary = path + ".tmp";
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(stream))
            {
                writer.Write(JsonUtility.ToJson(this));
                writer.Flush();
                stream.Flush(true);
            }
            if (File.Exists(path)) File.Replace(temporary, path, null);
            else File.Move(temporary, path);
        }

        public static SketchArchive Read(string path, int seed)
        {
            if (!File.Exists(path)) return null;
            var archive = JsonUtility.FromJson<SketchArchive>(File.ReadAllText(path));
            if (archive == null || archive.version != 1 || archive.seed != seed ||
                archive.pages == null || archive.pages.Count > Sketchbook.PageLimit) return null;
            foreach (var page in archive.pages)
                if (page == null || page.columns < 1 || page.visits == null || page.links == null ||
                    page.chambers == null || page.marks == null) return null;
            return archive;
        }
    }
}
