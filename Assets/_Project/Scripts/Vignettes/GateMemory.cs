using System;
using System.IO;
using UnityEngine;

namespace LabyrinthOfEndless.Vignettes
{
    /// <summary>
    /// The <see cref="GateLedger"/> of this machine, in its own small file (<c>gates.json</c> in
    /// <see cref="Application.persistentDataPath"/>), not in the game save: a new game does not
    /// wipe what the gates remember.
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
                File.WriteAllText(temporary, JsonUtility.ToJson(s_ledger));
                if (File.Exists(path))
                {
                    File.Delete(path);
                }

                File.Move(temporary, path);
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
            try
            {
                if (File.Exists(path))
                {
                    s_ledger = JsonUtility.FromJson<GateLedger>(File.ReadAllText(path));
                }
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException || exception is ArgumentException)
            {
                Debug.LogWarning("[Vignettes] Could not read " + path + ": " + exception.Message);
            }

            s_ledger ??= new GateLedger();
        }
    }
}
