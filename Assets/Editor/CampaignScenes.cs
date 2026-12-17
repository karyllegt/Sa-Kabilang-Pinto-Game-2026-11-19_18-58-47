using System;
using System.Collections.Generic;
using System.Linq;
using Skp.Dimensions;
using Skp.Levels;
using Skp.Skills;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using static Skp.Levels.CampaignPiece;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class CampaignScenes
{
    public const string Folder = "Assets/Scenes/Campaign";
    public static string PathFor(int level) => $"{Folder}/Stage_{level + 1:00}.unity";
    public static LevelConfig Config(int level) =>
        AssetDatabase.LoadAssetAtPath<LevelConfig>($"Assets/Data/Levels/LevelConfig_{level + 1:00}.asset");

    static CampaignScenes()
    {
        EditorSceneManager.sceneSaved += OnSaved;
    }

    public static CampaignRoom[] Rooms(Scene scene) => scene.GetRootGameObjects()
        .Select(go => go.GetComponent<CampaignRoom>()).Where(room => room != null)
        .OrderBy(room => room.index).ToArray();

    // Earlier stage previews copied the root sprite but lost its child transform.
    // Shift the reference point with the art so baking does not move the damage area.
    public static int AlignRootPreviews(CampaignRoom[] rooms)
    {
        if (rooms.Length == 0) return 0;
        var config = rooms[0].config;
        var roots = rooms.SelectMany(r => r.GetComponentsInChildren<CampaignPiece>(true))
            .Where(p => p.category == Category.Hazard && JsonUtility.FromJson<LHaz>(p.source).kind == "root").ToArray();
        if (roots.Length == 0) return 0;
        var layout = SkpObstacleReport.Layout(config.index, "standard", SkillIds.All.Take(config.index).ToArray());
        var body = Catalog(config).root.main.transform;
        int changed = 0;
        foreach (var marker in roots)
        {
            var h = JsonUtility.FromJson<LHaz>(marker.source);
            var center = LevelWorldFactory.R(layout, h.x, h.y, h.w, h.h).center;
            if (marker.origin != center) continue;
            var origin = center + (Vector2)body.localPosition;
            var offset = marker.Offset;
            // A hand-lowered preview may already be at the foot of the original hitbox.
            if (Mathf.Abs(marker.transform.position.y - origin.y) < 0.1f) offset.y = 0;
            Undo.RecordObjects(new Object[] { marker, marker.transform }, "Align root preview");
            marker.origin = origin;
            marker.transform.position = origin + offset;
            marker.transform.localScale = body.lossyScale;
            changed++;
        }
        return changed;
    }

    static LevelPrefabCatalog Catalog(LevelConfig config)
    {
        string catalog = new[] { "House", "Well", "Belfry" }[config.Act - 1];
        return AssetDatabase.LoadAssetAtPath<LevelPrefabCatalog>($"Assets/Art/Smooth/Interactions/{catalog}Catalog.asset");
    }

    static void OnSaved(Scene scene)
    {
        if (!scene.path.StartsWith(Folder + "/", StringComparison.Ordinal)) return;
        var rooms = Rooms(scene);
        if (rooms.Length == 0 || rooms[0].config == null || scene.path != PathFor(rooms[0].config.index)) return;
        var config = rooms[0].config;
        try
        {
            var edited = Bake(rooms, config);
            string before = EditorJsonUtility.ToJson(config);
            config.spec.editedRooms = edited;
            if (before == EditorJsonUtility.ToJson(config)) return;
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssetIfDirty(config);
        }
        catch (Exception error)
        {
            Debug.LogError($"Stage edits could not be applied. {error.Message} Correct the scene and save again.");
        }
    }

    // Unity pastes copied objects at the scene root when no parent is selected.
    public static IEnumerable<CampaignPiece> LooseEnemiesAndBells(Scene scene) => scene.GetRootGameObjects()
        .Where(root => root.GetComponent<CampaignRoom>() == null)
        .SelectMany(root => root.GetComponentsInChildren<CampaignPiece>(true))
        .Where(piece => piece.category == Category.Enemy || piece.category == Category.Bell);

    public static RoomLayout[] Bake(CampaignRoom[] rooms, LevelConfig config)
    {
        if (rooms.Length != config.Rooms) throw new InvalidOperationException("The room count differs from the level config.");
        var pasted = LooseEnemiesAndBells(rooms[0].gameObject.scene)
            .Where(piece => piece.gameObject.activeInHierarchy)
            .ToLookup(piece => Mathf.Clamp(Mathf.FloorToInt(piece.transform.position.y / LevelLayout.RoomTiles), 0, rooms.Length - 1));
        var edited = new List<RoomLayout>();
        for (int i = 0; i < rooms.Length; i++)
        {
            var room = rooms[i];
            if (room.index != i || room.config != config) throw new InvalidOperationException("Room order or stage reference is invalid.");
            var pieces = room.GetComponentsInChildren<CampaignPiece>(true)
                .Concat(pasted[i])
                .Where(piece => piece.gameObject.activeInHierarchy).OrderBy(piece => piece.order).ToArray();
            if (!pasted.Contains(i) && pieces.Length == room.initialCount &&
                pieces.Select((piece, n) => piece.order == n && piece.Offset == Vector2.zero &&
                    !piece.HasResizedThorns).All(same => same)) continue;
            var data = new RoomLayout { index = i };
            foreach (var piece in pieces) piece.AddTo(data, config.spec);
            if (data.lanterns.Count != (i == 0 ? 2 : 1) || data.lanterns.Last().room != i)
                throw new InvalidOperationException($"Restore the original checkpoints in {room.name}.");
            if (!config.Boss && i == config.Rooms - 1 && data.doors.Count(door => door.kind == "exit") != 1)
                throw new InvalidOperationException("The last room needs one exit.");
            if (!config.Boss && i == config.Rooms / 2 && !data.items.Any(item => item.kind == "clue"))
                throw new InvalidOperationException("Keep at least one letter in the clue room.");
            edited.Add(data);
        }
        return edited.ToArray();
    }

    [MenuItem("Sa Kabilang Pinto/Level Design/Create Missing Stage Scenes")]
    public static void CreateMissing()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Scenes", "Campaign");
        for (int level = 0; level < 9; level++)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(PathFor(level)) != null) continue;
            var config = Config(level);
            if (config.spec.editedRooms?.Length > 0) throw new InvalidOperationException("Restore the matching stage scene before editing.");
            var previous = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene);
                Populate(config);
                if (!EditorSceneManager.SaveScene(scene, PathFor(level))) throw new InvalidOperationException("Could not save " + PathFor(level));
            }
            finally
            {
                SceneManager.SetActiveScene(previous);
                EditorSceneManager.CloseScene(scene, true);
            }
        }
    }

    static void Populate(LevelConfig config)
    {
        var layout = SkpObstacleReport.Layout(config.index, "standard", SkillIds.All.Take(config.index).ToArray());
        var rooms = new CampaignRoom[layout.Rooms];
        for (int i = 0; i < rooms.Length; i++)
        {
            var room = new GameObject($"Room {i + 1:00}").AddComponent<CampaignRoom>();
            room.config = config;
            room.index = i;
            room.transform.position = Vector3.up * LevelWorldFactory.RoomBottom(i);
            rooms[i] = room;
        }

        // Build once with the same art, pivots, tiling and flip rules as gameplay.
        var view = new GameObject("Preview source").AddComponent<LevelView>();
        view.act = config.Act;
        view.catalog = Catalog(config);
        view.Build(LevelWorldFactory.Build(layout), null);
        int child = 0;
        void Add<T>(List<T> entries, Category category, Func<RoomLayout.Boundary, int> end, Func<T, int> mask)
        {
            int roomIndex = 0;
            for (int i = 0; i < entries.Count; i++)
            {
                while (i >= end(layout.Boundaries[roomIndex + 1])) roomIndex++;
                var room = rooms[roomIndex];
                var piece = view.Root.GetChild(child++).GetComponent<LevelPiece>();
                if (category == Category.Bell) child++; // Warning line follows the bell in gameplay.
                var dimension = (Dim)mask(entries[i]);
                string groupName = dimension == Dim.All ? "Shared" : dimension.ToString();
                var group = room.transform.Find(groupName);
                if (group == null)
                {
                    group = new GameObject(groupName).transform;
                    group.SetParent(room.transform, false);
                }
                var marker = new GameObject(piece.name.Replace("(Clone)", "") + $" {i + 1:00}").AddComponent<CampaignPiece>();
                marker.transform.SetParent(group, false);
                var visual = category == Category.Hazard ? piece.main.transform : piece.transform;
                marker.transform.position = visual.position;
                marker.transform.localScale = visual.lossyScale;
                marker.origin = marker.transform.position;
                marker.order = room.initialCount++;
                marker.dimension = dimension;
                marker.category = category;
                marker.source = JsonUtility.ToJson(entries[i]);
                var sprite = marker.gameObject.AddComponent<SpriteRenderer>();
                EditorUtility.CopySerialized(piece.main, sprite);
                sprite.enabled = true;
            }
        }
        Add(layout.Plats, Category.Platform, b => b.platforms, p => p.m);
        Add(layout.Haz, Category.Hazard, b => b.hazards, h => h.m);
        Add(layout.Doors, Category.Door, b => b.doors, d => d.m);
        Add(layout.Items, Category.Pickup, b => b.items, item => item.m);
        Add(layout.Enemies, Category.Enemy, b => b.enemies, e => e.m);
        Add(layout.Lanterns, Category.Lantern, b => b.lanterns, _ => (int)Dim.All);
        Add(layout.Bells, Category.Bell, b => b.bells, _ => (int)Dim.Ordinary);
        Object.DestroyImmediate(view.gameObject);
    }
}
