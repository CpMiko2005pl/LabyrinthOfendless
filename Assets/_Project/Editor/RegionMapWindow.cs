using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Runtime;
using UnityEditor;
using UnityEngine;

namespace LabyrinthOfEndless.Editor
{
    /// <summary>
    /// Shows the map of the regions a world seed generates, so a layout can be judged without
    /// entering Play Mode: the home region alone or a block of adjoining regions with their
    /// gates, main routes, chambers and landmarks.
    /// </summary>
    public sealed class RegionMapWindow : EditorWindow
    {
        [SerializeField] private int _seed = MazeWorld.DefaultSeed;
        [SerializeField] private int _columns = 1;
        [SerializeField] private int _rows = 1;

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

        /// <summary>Saves the map of the default world, three regions across and four toward the Beacon, to the Screenshots folder.</summary>
        [MenuItem("Tools/Labyrinth/Export World Map (3 x 4 regions)", priority = 21)]
        public static void ExportWorldMap()
        {
            RegionMapRenderer.ExportWorldPng(PlaySeedOverride.Seed ?? MazeWorld.DefaultSeed);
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
                    string exported = IsWorld ? RegionMapRenderer.ExportWorldPng(_seed, _columns, _rows) : RegionMapRenderer.ExportPng(_seed);
                    ShowNotification(new GUIContent("Saved to " + exported.Substring(0, exported.IndexOf(" | ", StringComparison.Ordinal))));
                }
            }

            // One region shows the home region; more show a block with the home region in
            // the middle of the bottom row, so the way toward the Beacon runs up the map.
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUI.BeginChangeCheck();
                EditorGUILayout.LabelField("Regions across", GUILayout.Width(96f));
                _columns = EditorGUILayout.IntSlider(_columns, 1, 5);
                EditorGUILayout.LabelField("toward the Beacon", GUILayout.Width(112f));
                _rows = EditorGUILayout.IntSlider(_rows, 1, 6);
                if (EditorGUI.EndChangeCheck())
                {
                    Regenerate();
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
                LegendEntry("Tower", RegionMapRenderer.TowerColor);
                LegendEntry("Great tree", RegionMapRenderer.GreatTreeColor);
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                foreach (LandKind land in Enum.GetValues(typeof(LandKind)))
                {
                    LegendEntry(LandMap.DisplayName(land), RegionMapRenderer.GetLandColor(land));
                }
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

        private bool IsWorld => _columns > 1 || _rows > 1;

        private void Regenerate()
        {
            var watch = Stopwatch.StartNew();
            DestroyTexture();
            if (IsWorld)
            {
                var regions = new List<RegionData>();
                _texture = RegionMapRenderer.RenderWorld(_seed, new Vector2Int(-(_columns / 2), 0), _columns, _rows, 1, regions);
                _region = regions[_columns / 2];
                _summary = string.Format(CultureInfo.InvariantCulture, "{0}. Generated and drawn in {1:F0} ms. North (the Beacon) is up; the home region is in the middle of the bottom row.",
                    RegionMapRenderer.DescribeWorld(_seed, regions), watch.Elapsed.TotalMilliseconds);
            }
            else
            {
                _region = RegionGenerator.Generate(_seed);
                double milliseconds = watch.Elapsed.TotalMilliseconds;
                _texture = RegionMapRenderer.Render(_region);
                _summary = string.Format(CultureInfo.InvariantCulture, "{0}. Generated in {1:F1} ms. North (the Beacon) is up.", RegionMapRenderer.Describe(_region), milliseconds);
            }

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
