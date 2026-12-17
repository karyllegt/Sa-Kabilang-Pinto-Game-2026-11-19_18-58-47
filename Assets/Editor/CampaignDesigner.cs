using System;
using System.Linq;
using Skp.Dimensions;
using Skp.Levels;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class CampaignDesigner
{
    static CampaignRoom[] rooms = Array.Empty<CampaignRoom>();
    static int current;
    static int dimension;
    static readonly string[] Dimensions = { "Ordinary", "Spirit", "Inverted", "All" };
    static string[] stages;

    static CampaignDesigner()
    {
        EditorSceneManager.sceneOpened += (scene, mode) =>
        {
            if (mode == OpenSceneMode.Single) EditorApplication.delayCall += Activate;
        };
        EditorApplication.delayCall += Activate;
        SceneView.duringSceneGui += Draw;
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredEditMode) EditorApplication.delayCall += Activate;
        };
    }

    [MenuItem("Sa Kabilang Pinto/Level Design/Open Campaign")]
    public static void Open() => OpenStage(0);

    static void OpenStage(int level)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene(CampaignScenes.PathFor(level));
        SceneView.FocusWindowIfItsOpen<SceneView>();
    }

    public static void Activate()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isBatchMode) return;
        var scene = SceneManager.GetActiveScene();
        rooms = scene.path.StartsWith(CampaignScenes.Folder + "/", StringComparison.Ordinal)
            ? CampaignScenes.Rooms(scene) : Array.Empty<CampaignRoom>();
        if (rooms.Length == 0) return;
        CampaignScenes.AlignRootPreviews(rooms);
        stages = Enumerable.Range(0, 9).Select(i => $"{i + 1}. {CampaignScenes.Config(i).LevelName}").ToArray();
        int lastRoom = rooms[0].config.Boss ? rooms.Length : rooms.Length - 1;
        current = Mathf.Clamp(SessionState.GetInt(scene.path + "/room", 0), 0, lastRoom);
        dimension = 0;
        FocusRoom();
    }

    static void FocusRoom()
    {
        var view = SceneView.lastActiveSceneView;
        if (view == null) return;
        view.in2DMode = true;
        view.sceneLighting = false;
        float height = LevelLayout.RoomTiles;
        float y = LevelWorldFactory.RoomBottom(current);
        if (rooms[0].config.Boss && current == rooms.Length) height = 19;
        float size = Mathf.Max(14f, 18f / view.camera.aspect);
        float panelShift = 125f * size * 2f / Mathf.Max(250f, view.camera.pixelHeight);
        view.LookAtDirect(new Vector3(16 - panelShift, y + height / 2, 0), Quaternion.identity, size);
        SessionState.SetInt(rooms[0].gameObject.scene.path + "/room", current);
        Filter();
    }

    static void Filter()
    {
        var visibility = SceneVisibilityManager.instance;
        foreach (var room in rooms)
        foreach (Transform group in room.transform)
        {
            var piece = group.GetComponentInChildren<CampaignPiece>(true);
            if (piece == null) continue;
            bool show = dimension == 3 || (piece.dimension & DimensionRules.Each[dimension]) != 0;
            if (show) visibility.Show(group.gameObject, true);
            else visibility.Hide(group.gameObject, true);
        }
        foreach (var piece in CampaignScenes.LooseEnemiesAndBells(rooms[0].gameObject.scene))
        {
            if (dimension == 3 || (piece.dimension & DimensionRules.Each[dimension]) != 0)
                visibility.Show(piece.gameObject, true);
            else visibility.Hide(piece.gameObject, true);
        }
        SceneView.RepaintAll();
    }

    static void Draw(SceneView view)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isBatchMode) return;
        var scene = SceneManager.GetActiveScene();
        if (rooms.Length == 0 || rooms[0] == null || rooms[0].gameObject.scene != scene)
        {
            if (scene.path.StartsWith(CampaignScenes.Folder + "/", StringComparison.Ordinal))
            {
                EditorApplication.delayCall -= Activate;
                EditorApplication.delayCall += Activate;
            }
            return;
        }
        var config = rooms[0].config;
        float bottom = LevelWorldFactory.RoomBottom(current);
        int count = rooms.Length + (config.Boss ? 1 : 0);
        float top = bottom + (current == rooms.Length ? 19 : LevelLayout.RoomTiles);
        Handles.color = new Color(1f, 0.78f, 0.35f, 0.75f);
        Handles.DrawWireCube(new Vector3(16, (bottom + top) / 2, 0), new Vector3(32, top - bottom, 0));
        Handles.BeginGUI();
        var panel = new Rect(52, 10, 218, 112);
        EditorGUI.DrawRect(panel, new Color(0.16f, 0.16f, 0.16f, 0.98f));
        GUILayout.BeginArea(panel, EditorStyles.helpBox);
        int level = EditorGUILayout.Popup(config.index, stages);
        GUILayout.BeginHorizontal();
        using (new EditorGUI.DisabledScope(current == 0))
            if (GUILayout.Button("<")) { current--; FocusRoom(); }
        GUILayout.Label(current == rooms.Length ? "Boss arena" : $"Room {current + 1} / {rooms.Length}", EditorStyles.boldLabel, GUILayout.Width(85));
        using (new EditorGUI.DisabledScope(current >= count - 1))
            if (GUILayout.Button(">")) { current++; FocusRoom(); }
        if (GUILayout.Button("Frame")) FocusRoom();
        GUILayout.EndHorizontal();
        int selected = GUILayout.SelectionGrid(dimension, Dimensions, 2, EditorStyles.miniButton);
        if (selected != dimension) { dimension = selected; Filter(); }
        if (GUILayout.Button("Save & play this room")) EditorApplication.delayCall += () => PlayRoom(config);
        GUILayout.EndArea();
        Handles.EndGUI();
        if (level != config.index)
        {
            EditorApplication.delayCall += () => OpenStage(level);
            GUIUtility.ExitGUI();
        }
    }

    public static void PlayRoom(LevelConfig config)
    {
        var scene = SceneManager.GetActiveScene();
        if (scene.path != CampaignScenes.PathFor(config.index) || EditorApplication.isPlayingOrWillChangePlaymode) return;
        rooms = CampaignScenes.Rooms(scene);
        try { CampaignScenes.Bake(rooms, config); }
        catch (Exception error) { EditorUtility.DisplayDialog("Fix room layout", error.Message, "OK"); return; }
        if (!EditorSceneManager.SaveScene(scene)) return;
        SessionState.SetInt("Skp.DesignStage", config.index);
        SessionState.SetInt("Skp.DesignRoom", current);
        SessionState.SetBool("Skp.DesignClue", !config.Boss && current > config.Rooms / 2);
        EditorApplication.EnterPlaymode();
    }
}
