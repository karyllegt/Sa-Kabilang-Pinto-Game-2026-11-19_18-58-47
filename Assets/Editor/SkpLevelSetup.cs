// M4: level data assets (9 LevelConfigs, 8 SkillDefinitions, LevelArt) and the Level scene.
using Skp.Core;
using Skp.Dimensions;
using Skp.Levels;
using Skp.Player;
using Skp.Skills;
using Skp.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;

public static class SkpLevelSetup
{
    public const string LevelsDir = "Assets/Data/Levels";
    public const string SkillsDir = "Assets/Data/Skills";
    public const string LevelArtPath = "Assets/Data/LevelArt.asset";

    public static string LevelPath(int i) => $"{LevelsDir}/LevelConfig_{i + 1:00}.asset";
    public static string SkillPath(string id) => $"{SkillsDir}/Skill_{id}.asset";

    [MenuItem("Sa Kabilang Pinto/Setup/Create Level Data")]
    public static void CreateDataAssets()
    {
        SkpProjectSetup.EnsureFolder(LevelsDir);
        SkpProjectSetup.EnsureFolder(SkillsDir);

        foreach (var e in SkillCatalog.Defaults)
        {
            var path = SkillPath(e.id);
            var s = AssetDatabase.LoadAssetAtPath<SkillDefinition>(path);
            if (s != null) continue; // keep Inspector edits
            s = ScriptableObject.CreateInstance<SkillDefinition>();
            s.id = e.id; s.displayName = e.name; s.filipinoName = e.filipino; s.description = e.description;
            s.tag = e.tag; s.color = e.color; s.type = e.type;
            AssetDatabase.CreateAsset(s, path);
        }

        var specs = LevelCatalog.Defaults();
        for (int i = 0; i < specs.Length; i++)
        {
            var path = LevelPath(i);
            var c = AssetDatabase.LoadAssetAtPath<LevelConfig>(path);
            if (c != null) continue; // keep Inspector edits
            c = ScriptableObject.CreateInstance<LevelConfig>();
            c.index = i;
            c.spec = specs[i];
            if (!string.IsNullOrEmpty(specs[i].skill)) c.skill = AssetDatabase.LoadAssetAtPath<SkillDefinition>(SkillPath(specs[i].skill));
            AssetDatabase.CreateAsset(c, path);
        }

        if (AssetDatabase.LoadAssetAtPath<LevelArt>(LevelArtPath) == null)
            throw new System.IO.FileNotFoundException("Restore the authored level art asset", LevelArtPath);

        const string tuningPath = "Assets/Data/SkillObstacleTuning.asset";
        if (AssetDatabase.LoadAssetAtPath<SkillObstacleTuning>(tuningPath) == null)
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<SkillObstacleTuning>(), tuningPath);
        var curve = AssetDatabase.LoadAssetAtPath<DifficultyCurve>("Assets/Data/DifficultyCurve.asset");
        if (curve != null && curve.obstacles == null)
        {
            curve.obstacles = AssetDatabase.LoadAssetAtPath<SkillObstacleTuning>(tuningPath);
            EditorUtility.SetDirty(curve);
        }
        AssetDatabase.SaveAssets();
    }

    static Sprite S(string rel) => AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Art/{rel}.png");

    public static void BuildLevelScene(TMP_FontAsset font, GameObject touchPrefab)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var cam = SkpProjectSetup.CreatePixelCamera();
        var follow = cam.gameObject.AddComponent<CameraFollow>();
        follow.cam = cam;

        var bg = new GameObject("Backdrop").AddComponent<SpriteRenderer>();
        bg.sprite = S("Recovered/Environments/HouseWall");
        bg.sortingOrder = -100;
        bg.transform.SetParent(cam.transform, false);
        bg.transform.localPosition = new Vector3(0, 0, 10);
        var tint = new GameObject("DimensionTint").AddComponent<SpriteRenderer>();
        tint.sortingOrder = -99;
        tint.transform.SetParent(cam.transform, false);
        tint.transform.localPosition = new Vector3(0, 0, 9);
        tint.transform.localScale = new Vector3(80, 50, 1);

        var playerGo = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(SkpTestRoomBuilder.PlayerPrefabPath));
        var pc = playerGo.GetComponent<PlayerController>();
        pc.cameraFollow = follow;

        var shadow = new GameObject("Anino Shadow");
        var ssr = shadow.AddComponent<SpriteRenderer>();
        ssr.sortingOrder = 9;
        var sv = shadow.AddComponent<ShadowView>();
        sv.player = pc; sv.body = ssr;
        sv.frames = new[] { S("Enemies/spr_anino_0"), S("Enemies/spr_anino_1") };

        var director = new GameObject("Dimension Director").AddComponent<DimensionDirector>();
        director.player = pc;
        director.screenTint = tint;

        var runnerGo = new GameObject("Level");
        var view = runnerGo.AddComponent<LevelView>();
        view.art = AssetDatabase.LoadAssetAtPath<LevelArt>(LevelArtPath);
        view.catalog = AssetDatabase.LoadAssetAtPath<LevelPrefabCatalog>(SkpPrefabSetup.CatalogPath);
        var runner = runnerGo.AddComponent<LevelRunner>();
        runner.levels = new LevelConfig[9];
        for (int i = 0; i < 9; i++) runner.levels[i] = AssetDatabase.LoadAssetAtPath<LevelConfig>(LevelPath(i));
        runner.tuning = AssetDatabase.LoadAssetAtPath<PlayerTuning>(SkpTestRoomBuilder.TuningPath);
        runner.difficulties = AssetDatabase.LoadAssetAtPath<DifficultyTable>(SkpTestRoomBuilder.DifficultyPath);
        runner.curve = AssetDatabase.LoadAssetAtPath<DifficultyCurve>("Assets/Data/DifficultyCurve.asset");
        runner.player = pc;
        runner.view = view;
        runner.director = director;
        runner.backdrop = bg;

        // M5 UI: HUD, dialogs, pause, Level Clear, Game Over, Ending, touch controls.
        SkpUiSetup.BuildLevelUi(runner, touchPrefab);

        EditorSceneManager.SaveScene(scene, $"{SkpProjectSetup.ScenesDir}/{SceneNames.Level}.unity");
    }
}
