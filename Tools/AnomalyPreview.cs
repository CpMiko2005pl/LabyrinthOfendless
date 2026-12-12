using System.Linq;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Runtime;
using LabyrinthOfEndless.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

// In your own Play session run this file with Tools/unity.py run. First call reloads
// in walk mode, subsequent calls visit each room. Stop Play to discard the preview.
public static class AnomalyPreview
{
    public static string Next()
    {
        if (!Application.isPlaying) return "Play Labyrinth first";
        var world = MazeWorld.Instance;
        if (!world || !world.IsReady) return "Not ready";
        var region = world.Streamer.GetBundle(Vector2Int.zero)?.Region;
        if (region == null || !region.Chambers.Any(c => c.Kind == ChamberKind.Anomaly)) return Begin();
        Vector2Int tile = region.WorldToTile(world.ViewerPosition);
        int i = region.GetChamberIndexAtTile(tile.x, tile.y);
        AnomalyKind here = i < 0 ? AnomalyKind.None : region.Chambers[i].Anomaly;
        if (here == AnomalyKind.Twin) return Untouched();
        if (here == AnomalyKind.Untouched) return Mirrored();
        return Twin();
    }

    public static string Begin()
    {
        if (!Application.isPlaying || !GameScenes.IsLabyrinthActive) return "Play Labyrinth first";
        RunMode.StartWalk();
        MazeWorld.SeedOverride = 42;
        LandMap.HomeOverride = null;
        MazeWorld.SettingsOverride = new RegionSettings { PreviewAnomalies = true };
        SceneManager.LoadSceneAsync(GameScenes.Labyrinth);
        return "Requested preview";
    }

    public static string Twin() => Visit(AnomalyKind.Twin);
    public static string Untouched() => Visit(AnomalyKind.Untouched);
    public static string Mirrored() => Visit(AnomalyKind.Mirrored);

    private static string Visit(AnomalyKind kind)
    {
        var world = MazeWorld.Instance;
        var player = PlayerCharacter.Instance;
        if (!world || !world.IsReady || !player) return "Not ready";
        MazeWorld.SettingsOverride = null;
        var region = world.Streamer.GetBundle(Vector2Int.zero).Region;
        var room = region.Chambers.FirstOrDefault(c => c.Anomaly == kind);
        if (room == null) return "No preview room";
        for (int y = room.Y / MazeMetrics.FragmentNodes; y <= room.YMax / MazeMetrics.FragmentNodes; y++)
            for (int x = room.X / MazeMetrics.FragmentNodes; x <= room.XMax / MazeMetrics.FragmentNodes; x++)
                world.Streamer.LoadNow(new FragmentKey(Vector2Int.zero, new Vector2Int(x, y)));

        var eye = region.GetNodeCenter(room.Doors[0].InsideNode) + Vector3.forward * 1.35f;
        player.PlaceAt(region.RegionToWorld(eye) + Vector3.up * 0.05f, Quaternion.LookRotation(room.WorldCenter - eye));
        player.Look.SetPitch(kind == AnomalyKind.Twin ? -16f : -7f);
        GameObject.Find("PistolViewModel")?.SetActive(false);
        Atmosphere.RequestTime(Atmosphere.TimePreset.Day);
        // Walk mode normally has no sanity director. Enable it only in this test scene.
        if (!LabyrinthOfEndless.Sanity.SanityDirector.Instance)
            LabyrinthOfEndless.Sanity.SanityDirector.Create(world.Seed);
        LabyrinthOfEndless.Environment.WeatherSystem.Instance.SetNow(kind == AnomalyKind.Untouched
            ? Atmosphere.WeatherPreset.Rain : Atmosphere.WeatherPreset.Clearing);
        Atmosphere.RequestClockPaused(true);
        return kind + " at " + room.WorldCenter;
    }

    public static string Read()
    {
        var w = MazeWorld.Instance;
        bool navigable = UnityEngine.AI.NavMesh.SamplePosition(PlayerCharacter.Instance.transform.position,
            out var hit, 0.25f, UnityEngine.AI.NavMesh.AllAreas);
        return $"inside={AnomalyPresence.Inside}, ambience={AnomalyPresence.AmbienceGain}, dread={Dread.Value}, sanity={Sanity.Value}, rain={Atmosphere.Rain}, nav={navigable}, pos={w.ViewerPosition}";
    }
}

AnomalyPreview.Next()
