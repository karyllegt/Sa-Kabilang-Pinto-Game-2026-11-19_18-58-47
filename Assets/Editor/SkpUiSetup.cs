// M5 UI setup: theme, string table, wipe material, the few new pixel sprites, and the Title, Map and
// Level UI. Every screen is built by its own Build() (Assets/Scripts/UI) and saved as a prefab under
// Assets/Prefabs/UI/Screens; the scenes hold connected instances. Idempotent.
// Menu: Sa Kabilang Pinto > Setup > Run M5 UI Setup. Batch: -executeMethod SkpUiSetup.RunAll
using System.IO;
using Skp.Core;
using Skp.Levels;
using Skp.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;

public static class SkpUiSetup
{
    public const string ThemePath = "Assets/Resources/UI/UiTheme.asset";
    public const string StringsPath = "Assets/Resources/UI/Strings_en.asset";
    public const string WipeMaterialPath = "Assets/Resources/UI/CircleWipe.mat";
    public const string WhitePath = "Assets/Art/UI/ui_white.png";
    public const string BellPath = "Assets/Art/UI/map_node_bell.png";
    public const string MapBackdropPath = "Assets/Art/Recovered/Map/ThreeActs.png";
    public const string ScreensDir = "Assets/Prefabs/UI/Screens";

    [MenuItem("Sa Kabilang Pinto/Setup/Run M5 UI Setup")]
    public static void RunAll()
    {
        // The full setup rebuilds the touch prefab and the Level scene (which calls BuildLevelUi).
        SkpProjectSetup.RunAll();
    }

    // ------------------------------------------------------------------ assets

    public static void CreateUiAssets()
    {
        SkpProjectSetup.EnsureFolder("Assets/Resources/UI");
        SkpProjectSetup.EnsureFolder(ScreensDir);
        WritePng(WhitePath, 1, 1, (x, y) => Color.white);
        WriteBell();

        var shader = Shader.Find("Skp/UI/CircleWipe");
        var mat = AssetDatabase.LoadAssetAtPath<Material>(WipeMaterialPath);
        if (mat == null && shader != null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, WipeMaterialPath); }
        if (mat != null) { mat.shader = shader; mat.SetColor("_Color", SkpProjectSetup.Shadow); EditorUtility.SetDirty(mat); }

        var th = AssetDatabase.LoadAssetAtPath<UiTheme>(ThemePath);
        if (th == null) throw new FileNotFoundException("Restore the authored UI theme", ThemePath);
        th.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(SkpProjectSetup.FontAssetPath);
        th.fontOutline = OutlineMaterial(th.font);
        th.pixelBox = S(SkpProjectSetup.PixelBoxSprite);
        th.white = S(WhitePath);
        EditorUtility.SetDirty(th);

        // Strings: add any missing keys; never overwrite text someone edited in the asset.
        var st = AssetDatabase.LoadAssetAtPath<StringTable>(StringsPath);
        if (st == null) { st = ScriptableObject.CreateInstance<StringTable>(); st.ResetToDefaults(); AssetDatabase.CreateAsset(st, StringsPath); }
        else
        {
            foreach (var kv in StringDefaults.En)
                if (st.Get(kv.Key) == null) st.entries.Add(new StringTable.Entry { key = kv.Key, text = kv.Value });
            EditorUtility.SetDirty(st);
        }
        AssetDatabase.SaveAssets();
        UiTheme.ClearCache();
        Loc.Table = st;
    }

    const string OutlineMaterialPath = "Assets/Resources/Fonts/PressStart2P SDF Outline.mat";

    static Material OutlineMaterial(TMP_FontAsset font)
    {
        if (font == null) return null;
        var m = AssetDatabase.LoadAssetAtPath<Material>(OutlineMaterialPath);
        if (m == null) { m = new Material(font.material); AssetDatabase.CreateAsset(m, OutlineMaterialPath); }
        m.shader = font.material.shader;
        m.SetTexture("_MainTex", font.atlasTexture);
        m.EnableKeyword("OUTLINE_ON");
        m.SetFloat("_OutlineWidth", 0.25f);
        m.SetColor("_OutlineColor", Color.black);
        EditorUtility.SetDirty(m);
        return m;
    }

    static bool Same(byte[] a, byte[] b)
    {
        if (a.Length != b.Length) return false;
        for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
        return true;
    }

    static Sprite S(string path)
    {
        var s = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (s == null) Debug.LogError("[SkpUiSetup] missing sprite " + path);
        return s;
    }

    static void WritePng(string path, int w, int h, System.Func<int, int, Color32> px)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) tex.SetPixel(x, y, px(x, y));
        tex.Apply();
        var bytes = tex.EncodeToPNG();
        Object.DestroyImmediate(tex);
        if (File.Exists(path) && Same(File.ReadAllBytes(path), bytes)) return;
        File.WriteAllBytes(path, bytes);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
    }

    /// <summary>The bell for the last map node (a known art gap), 16x20, the prototype's bell drawn as pixels.</summary>
    static void WriteBell()
    {
        // rows top to bottom; o outline, g gold, h highlight, d dark gold, . clear
        string[] rows =
        {
            ".......oo.......",
            "......oddo......",
            ".....oggggo.....",
            "....oghgggdo....",
            "...oghggggddo...",
            "...oghggggddo...",
            "..oghgggggggdo..",
            "..oghgggggggdo..",
            "..oghgggggggdo..",
            ".oghggggggggddo.",
            ".oghggggggggddo.",
            ".oggggggggggggo.",
            "oggggggggggggggo",
            "oddddddddddddddo",
            ".oooooooooooooo.",
            "......oddo......",
            "......ohho......",
            ".......oo.......",
            "................",
            "................",
        };
        var o = new Color32(0x2a, 0x1c, 0x10, 0xff);
        var g = new Color32(0xe8, 0xb8, 0x5a, 0xff);
        var hl = new Color32(0xff, 0xf3, 0xb0, 0xff);
        var d = new Color32(0xa8, 0x72, 0x2e, 0xff);
        WritePng(BellPath, 16, 20, (x, y) =>
        {
            char c = rows[19 - y][x];
            return c == 'o' ? o : c == 'g' ? g : c == 'h' ? hl : c == 'd' ? d : new Color32(0, 0, 0, 0);
        });
    }

    // ------------------------------------------------------------------ helpers

    /// <summary>A screen canvas (960x540 reference, match 0.5) with a safe-area child for content.</summary>
    public static (GameObject canvas, RectTransform safe) UiCanvas(string name, int order)
    {
        var canvas = SkpProjectSetup.NewCanvas(name, order);
        var safe = UiKit.Rect(canvas.transform, "SafeArea");
        UiKit.Stretch(safe);
        safe.gameObject.AddComponent<SafeAreaFitter>();
        return (canvas, safe);
    }

    public static void EventSystemObject(bool deselectOnBackgroundClick = true)
    {
        var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        var input = es.GetComponent<InputSystemUIInputModule>();
        input.actionsAsset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(SkpProjectSetup.ActionsPath);
        input.deselectOnBackgroundClick = deselectOnBackgroundClick;
    }

    /// <summary>Saves a built screen as a prefab and keeps the scene object connected to it.</summary>
    static T Prefab<T>(T screen) where T : Component
    {
        var go = screen.gameObject;
        bool active = go.activeSelf;
        go.SetActive(true);
        var path = $"{ScreensDir}/{go.name}.prefab";
        PrefabUtility.SaveAsPrefabAssetAndConnect(go, path, InteractionMode.AutomatedAction);
        go.SetActive(active);
        return screen;
    }

    public static void RebuildSharedScreens()
    {
        var root = new GameObject("Presentation UI rebuild", typeof(RectTransform));
        try
        {
            var parent = root.transform;
            Prefab(MapScreen.Build(parent)); Prefab(DialogBox.Build(parent)); Prefab(SkillsScreen.Build(parent));
            Prefab(HudView.Build(parent)); Prefab(Toast.Build(parent)); Prefab(PauseScreen.Build(parent));
            Prefab(SettingsScreen.Build(parent)); Prefab(LevelClearScreen.Build(parent));
            Prefab(GameOverScreen.Build(parent)); Prefab(EndingScreen.Build(parent));
        }
        finally { Object.DestroyImmediate(root); }
    }

    static SpriteRenderer Backdrop(string spritePath, Vector3 pos)
    {
        var bg = new GameObject("Background").AddComponent<SpriteRenderer>();
        bg.sprite = S(spritePath);
        bg.sortingOrder = -100;
        bg.transform.position = pos;
        return bg;
    }

    // ------------------------------------------------------------------ scenes

    public static void BuildTitleScene()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var cam = SkpProjectSetup.CreatePixelCamera();
        // dimmed so text placed straight on the backdrop (headings, descriptions, footer) keeps its contrast
        var menuBackground = Backdrop("Assets/Art/Recovered/Environments/HouseWall.png", Vector3.zero);
        var theme = UiTheme.Load();
        if (theme.menuBackdrop != null)
        {
            menuBackground.sprite = theme.menuBackdrop;
            menuBackground.drawMode = SpriteDrawMode.Tiled;
            menuBackground.size = new Vector2(60, 34);
        }
        menuBackground.color = new Color(0.24f, 0.24f, 0.3f, 1);
        var (canvas, safe) = UiCanvas("MenuCanvas", 0);
        var flow = canvas.AddComponent<TitleFlow>();
        flow.title = Prefab(SkpTitleArtwork.Build(safe));
        var characterPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{ScreensDir}/CharacterScreen.prefab");
        if (characterPrefab != null)
        {
            var characterScreen = (GameObject)PrefabUtility.InstantiatePrefab(characterPrefab, safe);
            flow.characters = characterScreen.GetComponent<CharacterScreen>();
            characterScreen.SetActive(false);
        }
        else
        {
            flow.characters = Prefab(CharacterScreen.Build(safe));
        }
        flow.difficulty = Prefab(DifficultyScreen.Build(safe));
        flow.settings = Prefab(SettingsScreen.Build(safe));
        flow.howTo = Prefab(HowToScreen.Build(safe));
        flow.credits = Prefab(CreditsScreen.Build(safe));
        EventSystemObject(deselectOnBackgroundClick: false);
        EditorSceneManager.SaveScene(scene, $"{SkpProjectSetup.ScenesDir}/{SceneNames.Title}.unity");
    }

    public static void BuildMapScene()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var cam = SkpProjectSetup.CreatePixelCamera();
        // map pixels (0..1440, 0..270) map to world (0..90, 0..16.875); the sprite pivot is its center
        var bg = Backdrop(MapBackdropPath, new Vector3(1440f / 32f, 270f / 32f, 0));
        var (canvas, safe) = UiCanvas("MapCanvas", 0);
        var mc = new GameObject("Map").AddComponent<MapController>();
        mc.cam = cam;
        mc.background = bg;
        mc.screen = Prefab(MapScreen.Build(safe));
        mc.dialog = Prefab(DialogBox.Build(safe));
        mc.skillsScreen = Prefab(SkillsScreen.Build(safe));
        mc.catalog = AssetDatabase.LoadAssetAtPath<Skp.Levels.LevelPrefabCatalog>(SkpPrefabSetup.CatalogPath);
        mc.white = S(WhitePath);
        mc.star = S("Assets/Art/Items/spr_star.png");
        mc.bell = S(BellPath);
        mc.lola = S("Assets/Art/Recovered/Lola/Lola0.asset");
        for (int i = 0; i < 4; i++)
        {
            mc.boyFrames[i] = S($"Assets/Art/Characters/spr_pl_boy_{i}.png");
            mc.girlFrames[i] = S($"Assets/Art/Characters/spr_pl_girl_{i}.png");
        }
        mc.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(SkpProjectSetup.FontAssetPath);
        for (int i = 0; i < 9; i++) mc.levels[i] = AssetDatabase.LoadAssetAtPath<LevelConfig>(SkpLevelSetup.LevelPath(i));
        EventSystemObject();
        EditorSceneManager.SaveScene(scene, $"{SkpProjectSetup.ScenesDir}/{SceneNames.Map}.unity");
    }

    /// <summary>Called by SkpLevelSetup.BuildLevelScene with the scene open.</summary>
    public static void BuildLevelUi(LevelRunner runner, GameObject touchPrefab)
    {
        var (canvas, safe) = UiCanvas("LevelCanvas", 10);
        var ui = canvas.AddComponent<LevelUi>();
        ui.hud = Prefab(HudView.Build(safe));
        ui.toast = Prefab(Toast.Build(safe));
        ui.dialog = Prefab(DialogBox.Build(safe));
        ui.pause = Prefab(PauseScreen.Build(safe));
        ui.settings = Prefab(SettingsScreen.Build(safe));
        ui.clear = Prefab(LevelClearScreen.Build(safe));
        ui.gameOver = Prefab(GameOverScreen.Build(safe));
        ui.ending = Prefab(EndingScreen.Build(safe));
        runner.ui = ui;
        EventSystemObject();
        if (touchPrefab != null)
        {
            var t = (GameObject)PrefabUtility.InstantiatePrefab(touchPrefab);
            ui.touch = t.GetComponent<TouchControls>();
        }
    }
}
