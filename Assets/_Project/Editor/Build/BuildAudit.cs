using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;
using UnityEngine.Rendering;

namespace LabyrinthOfEndless.Build.Editor
{
    /// <summary>
    /// Reads the game's own scripts (what a player build compiles, no editor or test code) for
    /// what only a build would catch: editor API outside <c>#if UNITY_EDITOR</c>, shaders found
    /// by name that nothing in the build brings along, and <c>Resources.Load</c> paths that do
    /// not exist. Text checks on the source: literals and string constants, not values worked
    /// out at run time.
    /// </summary>
    public static class BuildAudit
    {
        /// <summary>A name or path as the code gives it, with where.</summary>
        public struct Use
        {
            public string File;
            public int Line;
            public string Value;

            public override string ToString() => File + ":" + Line + " \"" + Value + "\"";
        }

        private static readonly Regex s_const = new Regex(@"const\s+string\s+(\w+)\s*=\s*([^;]+);");
        private static readonly Regex s_type = new Regex(@"\b(?:class|struct)\s+(\w+)");
        private static readonly Regex s_shaderFind = new Regex(@"Shader\.Find\(\s*(""[^""]*""|[\w\.]+)\s*\)");
        private static readonly Regex s_resourcesLoad = new Regex(@"Resources\.(Load|LoadAll|LoadAsync)\s*(?:<[\w\.\[\]]+>)?\s*\(\s*(""[^""]*""|[\w\.]+)\s*[,\)]");
        private static readonly Regex s_editorApi = new Regex(@"^\s*using\s+(static\s+)?UnityEditor\b|\bUnityEditor\.\w");

        /// <summary>The game's script files (Assets/...), as a Windows build compiles them.</summary>
        public static List<string> PlayerSources()
        {
            var files = new SortedSet<string>();
            foreach (Assembly assembly in CompilationPipeline.GetAssemblies(AssembliesType.PlayerWithoutTestAssemblies))
            {
                foreach (string file in assembly.sourceFiles)
                {
                    if (file.StartsWith("Assets/"))
                    {
                        files.Add(file);
                    }
                }
            }

            return files.ToList();
        }

        /// <summary>Lines of game code that use the editor API where a build would see it.</summary>
        public static List<Use> EditorApiOutsideEditor(IEnumerable<string> files)
        {
            var found = new List<Use>();
            foreach (string file in files)
            {
                string[] lines = File.ReadAllLines(file);
                // One entry per open #if: true while its branch is editor-only.
                var stack = new Stack<bool>();
                bool inComment = false;
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].Trim();
                    if (line.StartsWith("#if "))
                    {
                        stack.Push(IsEditorOnly(line.Substring(4)));
                        continue;
                    }

                    if (line.StartsWith("#elif "))
                    {
                        if (stack.Count > 0)
                        {
                            stack.Pop();
                        }

                        stack.Push(IsEditorOnly(line.Substring(6)));
                        continue;
                    }

                    if (line.StartsWith("#else"))
                    {
                        // The other side of "#if UNITY_EDITOR" is the build; of "#if !UNITY_EDITOR", the editor.
                        bool editorOnly = stack.Count > 0 && stack.Pop();
                        stack.Push(!editorOnly && WasNegatedEditor(lines, i));
                        continue;
                    }

                    if (line.StartsWith("#endif"))
                    {
                        if (stack.Count > 0)
                        {
                            stack.Pop();
                        }

                        continue;
                    }

                    string code = StripComments(lines[i], ref inComment);
                    if (stack.Contains(true) || !s_editorApi.IsMatch(code))
                    {
                        continue;
                    }

                    found.Add(new Use { File = file, Line = i + 1, Value = lines[i].Trim() });
                }
            }

            return found;
        }

        /// <summary>Every <c>Shader.Find</c> in game code whose name is a literal or a string constant.</summary>
        public static List<Use> ShaderNames(IEnumerable<string> files, List<Use> unresolved = null)
        {
            return Find(files, s_shaderFind, 1, unresolved);
        }

        /// <summary>Every <c>Resources.Load</c>/<c>LoadAll</c> path in game code that is a literal or a string constant.</summary>
        public static List<Use> ResourcePaths(IEnumerable<string> files, List<Use> unresolved = null)
        {
            return Find(files, s_resourcesLoad, 2, unresolved);
        }

        /// <summary>True when a Resources folder holds an asset at <paramref name="path"/> (or, for LoadAll, a folder or asset).</summary>
        public static bool ResourceExists(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return true;
            }

            foreach (string folder in ResourcesFolders())
            {
                string full = folder + "/" + path;
                if (AssetDatabase.IsValidFolder(full))
                {
                    return true;
                }

                string directory = Path.GetDirectoryName(full)?.Replace('\\', '/');
                string name = Path.GetFileName(full);
                if (directory == null || !Directory.Exists(directory))
                {
                    continue;
                }

                foreach (string candidate in Directory.GetFiles(directory, name + ".*"))
                {
                    if (!candidate.EndsWith(".meta") && Path.GetFileNameWithoutExtension(candidate) == name)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>Every folder named Resources under Assets/.</summary>
        public static List<string> ResourcesFolders()
        {
            return Directory.GetDirectories("Assets", "Resources", SearchOption.AllDirectories)
                .Select(d => d.Replace('\\', '/')).ToList();
        }

        /// <summary>
        /// Shaders a player build takes along: always included ones, shaders and the
        /// dependencies of everything in Resources folders, of the scenes in the build and of
        /// the render pipeline assets, and preloaded variant collections.
        /// </summary>
        public static HashSet<Shader> ShadersInBuild()
        {
            var roots = new List<string>();
            foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
            {
                if (scene.enabled)
                {
                    roots.Add(scene.path);
                }
            }

            foreach (string folder in ResourcesFolders())
            {
                foreach (string guid in AssetDatabase.FindAssets("", new[] { folder }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (!AssetDatabase.IsValidFolder(path))
                    {
                        roots.Add(path);
                    }
                }
            }

            AddAsset(roots, GraphicsSettings.defaultRenderPipeline);
            for (int level = 0; level < QualitySettings.names.Length; level++)
            {
                AddAsset(roots, QualitySettings.GetRenderPipelineAssetAt(level));
            }

            foreach (Object preloaded in PlayerSettings.GetPreloadedAssets())
            {
                AddAsset(roots, preloaded);
            }

            var shaders = new HashSet<Shader>();
            foreach (string path in AssetDatabase.GetDependencies(roots.Distinct().ToArray(), true))
            {
                if (AssetDatabase.GetMainAssetTypeAtPath(path) == typeof(Shader))
                {
                    shaders.Add(AssetDatabase.LoadAssetAtPath<Shader>(path));
                }
                else if (AssetDatabase.GetMainAssetTypeAtPath(path) == typeof(ShaderVariantCollection))
                {
                    AddCollection(shaders, AssetDatabase.LoadAssetAtPath<ShaderVariantCollection>(path));
                }
            }

            var graphics = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0]);
            SerializedProperty always = graphics.FindProperty("m_AlwaysIncludedShaders");
            for (int i = 0; always != null && i < always.arraySize; i++)
            {
                if (always.GetArrayElementAtIndex(i).objectReferenceValue is Shader shader)
                {
                    shaders.Add(shader);
                }
            }

            SerializedProperty preloadedShaders = graphics.FindProperty("m_PreloadedShaders");
            for (int i = 0; preloadedShaders != null && i < preloadedShaders.arraySize; i++)
            {
                if (preloadedShaders.GetArrayElementAtIndex(i).objectReferenceValue is ShaderVariantCollection collection)
                {
                    AddCollection(shaders, collection);
                }
            }

            shaders.Remove(null);
            return shaders;
        }

        private static void AddCollection(HashSet<Shader> shaders, ShaderVariantCollection collection)
        {
            if (collection == null)
            {
                return;
            }

            var serialized = new SerializedObject(collection);
            SerializedProperty entries = serialized.FindProperty("m_Shaders");
            for (int i = 0; entries != null && i < entries.arraySize; i++)
            {
                if (entries.GetArrayElementAtIndex(i).FindPropertyRelative("first").objectReferenceValue is Shader shader)
                {
                    shaders.Add(shader);
                }
            }
        }

        private static void AddAsset(List<string> roots, Object asset)
        {
            string path = asset != null ? AssetDatabase.GetAssetPath(asset) : null;
            if (!string.IsNullOrEmpty(path))
            {
                roots.Add(path);
            }
        }

        // A string constant: where it is declared and the expression it is made of.
        private struct Constant
        {
            public string File;
            public string Type;
            public string Name;
            public string Expression;
        }

        private static List<Use> Find(IEnumerable<string> files, Regex pattern, int group, List<Use> unresolved)
        {
            List<string> list = files.ToList();
            var constants = new List<Constant>();
            foreach (string file in list)
            {
                string text = File.ReadAllText(file);
                MatchCollection types = s_type.Matches(text);
                foreach (Match match in s_const.Matches(text))
                {
                    string type = null;
                    foreach (Match declared in types)
                    {
                        if (declared.Index < match.Index)
                        {
                            type = declared.Groups[1].Value;
                        }
                    }

                    constants.Add(new Constant { File = file, Type = type, Name = match.Groups[1].Value, Expression = match.Groups[2].Value });
                }
            }

            var found = new List<Use>();
            foreach (string file in list)
            {
                string[] lines = File.ReadAllLines(file);
                bool inComment = false;
                for (int i = 0; i < lines.Length; i++)
                {
                    string code = StripComments(lines[i], ref inComment);
                    foreach (Match match in pattern.Matches(code))
                    {
                        string argument = match.Groups[group].Value;
                        var use = new Use { File = file, Line = i + 1, Value = Evaluate(argument, file, constants, 0) };
                        if (use.Value != null)
                        {
                            found.Add(use);
                        }
                        else
                        {
                            use.Value = argument;
                            unresolved?.Add(use);
                        }
                    }
                }
            }

            return found;
        }

        // The value of a literal, a constant ("Name" or "Type.Name") or a sum of them; null if it is not known before run time.
        private static string Evaluate(string expression, string file, List<Constant> constants, int depth)
        {
            if (depth > 8)
            {
                return null;
            }

            var text = new System.Text.StringBuilder();
            foreach (string raw in expression.Split('+'))
            {
                string part = raw.Trim();
                if (part.Length >= 2 && part[0] == '"' && part[part.Length - 1] == '"')
                {
                    text.Append(part, 1, part.Length - 2);
                    continue;
                }

                if (!Regex.IsMatch(part, @"^[\w\.]+$"))
                {
                    return null;
                }

                int dot = part.LastIndexOf('.');
                string name = part.Substring(dot + 1);
                string type = dot > 0 ? part.Substring(part.LastIndexOf('.', dot - 1) + 1, dot - part.LastIndexOf('.', dot - 1) - 1) : null;
                List<Constant> matches = constants.Where(c => c.Name == name && (type != null ? c.Type == type : c.File == file)).ToList();
                List<string> values = matches.Select(c => Evaluate(c.Expression, c.File, constants, depth + 1)).Distinct().ToList();
                if (values.Count != 1 || values[0] == null)
                {
                    return null;
                }

                text.Append(values[0]);
            }

            return text.ToString();
        }

        private static bool IsEditorOnly(string condition)
        {
            condition = condition.Replace(" ", "");
            return condition == "UNITY_EDITOR" || condition.StartsWith("UNITY_EDITOR&&") || condition.Contains("&&UNITY_EDITOR");
        }

        private static bool WasNegatedEditor(string[] lines, int elseLine)
        {
            int depth = 0;
            for (int i = elseLine - 1; i >= 0; i--)
            {
                string line = lines[i].Trim();
                if (line.StartsWith("#endif"))
                {
                    depth++;
                }
                else if (line.StartsWith("#if "))
                {
                    if (depth == 0)
                    {
                        return line.Substring(4).Replace(" ", "") == "!UNITY_EDITOR";
                    }

                    depth--;
                }
            }

            return false;
        }

        private static string StripComments(string line, ref bool inComment)
        {
            var text = new System.Text.StringBuilder(line.Length);
            bool inString = false;
            for (int i = 0; i < line.Length; i++)
            {
                if (inComment)
                {
                    if (line[i] == '*' && i + 1 < line.Length && line[i + 1] == '/')
                    {
                        inComment = false;
                        i++;
                    }

                    continue;
                }

                if (!inString && line[i] == '/' && i + 1 < line.Length && line[i + 1] == '/')
                {
                    break;
                }

                if (!inString && line[i] == '/' && i + 1 < line.Length && line[i + 1] == '*')
                {
                    inComment = true;
                    i++;
                    continue;
                }

                if (line[i] == '"' && (i == 0 || line[i - 1] != '\\'))
                {
                    inString = !inString;
                }

                text.Append(line[i]);
            }

            return text.ToString();
        }
    }
}
