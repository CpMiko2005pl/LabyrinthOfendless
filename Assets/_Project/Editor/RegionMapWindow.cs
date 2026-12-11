using System;
using System.Diagnostics;
using System.Globalization;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Runtime;
using UnityEditor;
using UnityEngine;

namespace LabyrinthOfEndless.Editor
{
    /// <summary>
    /// Shows the map of the region a seed generates, so a layout can be judged without
    /// entering Play Mode.
    /// </summary>
    public sealed class RegionMapWindow : EditorWindow
    {
        [SerializeField] private int _seed = MazeWorld.DefaultSeed;

        private RegionData _region;
        private Texture2D _texture;
        private string _summary = string.Empty;

        [MenuItem("Tools/Labyrinth/Region Map", priority = 20)]
        public static void Open()
        {
            var window = GetWindow<RegionMapWindow>();
            window.titleContent = new GUIContent("Region Map");
            window.minSize = new Vector2(420f, 480f);
            window.Show();
        }

        private void OnEnable()
        {
            Regenerate();
        }

        private void OnDisable()
        {
            DestroyTexture();
        }

        private void OnGUI()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                EditorGUILayout.LabelField("Seed", GUILayout.Width(34f));
                EditorGUI.BeginChangeCheck();
                _seed = EditorGUILayout.DelayedIntField(_seed, GUILayout.Width(110f));
                if (EditorGUI.EndChangeCheck())
                {
                    Regenerate();
                }

                if (GUILayout.Button("Generate", EditorStyles.toolbarButton, GUILayout.Width(70f)))
                {
                    Regenerate();
                }

                if (GUILayout.Button("Random", EditorStyles.toolbarButton, GUILayout.Width(60f)))
                {
                    _seed = unchecked((int)(DateTime.Now.Ticks * 2654435761L >> 16));
                    Regenerate();
                }

                if (GUILayout.Button("Default", EditorStyles.toolbarButton, GUILayout.Width(60f)))
                {
                    _seed = MazeWorld.DefaultSeed;
                    Regenerate();
                }

                GUILayout.FlexibleSpace();

                if (GUILayout.Button("Export PNG", EditorStyles.toolbarButton, GUILayout.Width(80f)))
                {
                    RegionMapRenderer.ExportPng(_seed);
                }
            }

            // The seed can be handed to the next Play session of this editor run.
            int? playSeed = PlaySeedOverride.Seed;
            bool usedInPlay = playSeed.HasValue && playSeed.Value == _seed;
            bool useInPlay = EditorGUILayout.ToggleLeft(
                playSeed.HasValue && !usedInPlay ? $"Play Mode uses this seed (now: {playSeed.Value})" : "Play Mode uses this seed",
                usedInPlay);
            if (useInPlay != usedInPlay)
            {
                PlaySeedOverride.Seed = useInPlay ? _seed : (int?)null;
            }

            EditorGUILayout.HelpBox(_summary, MessageType.None);
            DrawLegend();

            Rect area = GUILayoutUtility.GetRect(64f, 64f, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            if (_texture != null && Event.current.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(area, new Color(0.08f, 0.08f, 0.09f));
                GUI.DrawTexture(area, _texture, ScaleMode.ScaleToFit);
            }
        }

        private static void DrawLegend()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                foreach (ChamberKind kind in Enum.GetValues(typeof(ChamberKind)))
                {
                    LegendEntry(kind.ToString(), RegionMapRenderer.GetChamberColor(kind));
                }
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                LegendEntry("Main route", RegionMapRenderer.MainRouteColor);
                LegendEntry("Dead end", RegionMapRenderer.DeadEndColor);
                LegendEntry("Loot", RegionMapRenderer.LootColor);
                LegendEntry("Enemy", RegionMapRenderer.EnemyColor);
                LegendEntry("Start", RegionMapRenderer.StartColor);
                LegendEntry("Gate", RegionMapRenderer.GateColor);
            }
        }

        private static void LegendEntry(string label, Color32 color)
        {
            Rect swatch = GUILayoutUtility.GetRect(12f, 12f, GUILayout.Width(12f), GUILayout.Height(12f));
            swatch.y += 3f;
            EditorGUI.DrawRect(swatch, color);
            GUILayout.Label(label, EditorStyles.miniLabel, GUILayout.ExpandWidth(false));
            GUILayout.Space(6f);
        }

        private void Regenerate()
        {
            var watch = Stopwatch.StartNew();
            _region = RegionGenerator.Generate(_seed);
            double milliseconds = watch.Elapsed.TotalMilliseconds;

            DestroyTexture();
            _texture = RegionMapRenderer.Render(_region);
            _summary = string.Format(CultureInfo.InvariantCulture, "{0}. Generated in {1:F1} ms. North (the Beacon) is up.", RegionMapRenderer.Describe(_region), milliseconds);
            Repaint();
        }

        private void DestroyTexture()
        {
            if (_texture != null)
            {
                DestroyImmediate(_texture);
                _texture = null;
            }
        }
    }
}
