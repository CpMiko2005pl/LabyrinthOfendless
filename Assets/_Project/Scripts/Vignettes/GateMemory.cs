using System;
using System.IO;
using UnityEngine;

namespace LabyrinthOfEndless.Vignettes
{
    /// <summary>
    /// The <see cref="GateLedger"/> of this machine, in its own small file (<c>gates.json</c> in
    /// <see cref="Application.persistentDataPath"/>), not in the game save: a new game does not
    /// wipe what the gates remember. Written to <c>gates.json.tmp</c> and swapped in with
    /// <see cref="File.Replace(string, string, string)"/>; a whole <c>.tmp</c> is read when the main
    /// file is missing or cut short, so a crash between the two never loses the ledger.
    /// </summary>
    public static class GateMemory
    {
        public const string FileName = "gates.json";

        private static GateLedger s_ledger;
        private static string s_path;

        /// <summary>Where the file lies; tests point it elsewhere.</summary>
        public static string Path
        {
            get => s_path ??= System.IO.Path.Combine(Application.persistentDataPath, FileName);
            set
            {
                s_path = value;
                s_ledger = null;
            }
        }

        public static GateLedger Ledger
        {
            get
            {
                Load();
                return s_ledger;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_ledger = null;
            s_path = null;
        }

        public static void Save()
        {
            if (s_ledger == null)
            {
                return;
            }

            string path = Path;
            string temporary = path + ".tmp";
            try
            {
                using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
                using (var writer = new StreamWriter(stream))
                {
                    writer.Write(JsonUtility.ToJson(s_ledger));
                    writer.Flush();
                    stream.Flush(true);
                }

                if (File.Exists(path))
                {
                    File.Replace(temporary, path, null);
                }
                else
                {
                    File.Move(temporary, path);
                }
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                Debug.LogWarning("[Vignettes] Could not write " + path + ": " + exception.Message);
            }
        }

        private static void Load()
        {
            if (s_ledger != null)
            {
                return;
            }

            string path = Path;
            s_ledger = Read(path) ?? Read(path + ".tmp") ?? new GateLedger();
        }

        private static GateLedger Read(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    string text = File.ReadAllText(path);
                    return string.IsNullOrWhiteSpace(text) ? null : JsonUtility.FromJson<GateLedger>(text);
                }
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException || exception is ArgumentException)
            {
                Debug.LogWarning("[Vignettes] Could not read " + path + ": " + exception.Message);
            }

            return null;
        }
    }
}
