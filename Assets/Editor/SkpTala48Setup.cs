using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

public static class SkpTala48Setup
{
    public const string PalettePath = "Assets/Art/Source/palette_tala48.txt";

    /// <summary>The Tala 48 palette (symbol hex name per line), the only colours the 48 px frames may use.</summary>
    public static List<Color32> PaletteColours()
    {
        var list = new List<Color32>();
        foreach (var raw in File.ReadAllLines(PalettePath))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith("#")) continue;
            var parts = line.Split(' ');
            if (parts.Length < 2 || !ColorUtility.TryParseHtmlString(parts[1], out var c)) continue;
            list.Add((Color32)c);
        }
        return list;
    }

    [MenuItem("Sa Kabilang Pinto/Setup/Set Up 3x Cameras")]
    public static void Run()
    {
        AssetDatabase.Refresh();
        foreach (var path in Directory.GetFiles("Assets/Scenes", "*.unity", SearchOption.AllDirectories).Select(p => p.Replace('\\', '/')))
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            bool changed = false;
            foreach (var ppc in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<PixelPerfectCamera>(true)))
            {
                ppc.assetsPPU = SkpProjectSetup.CameraPPU;
                ppc.refResolutionX = SkpProjectSetup.CameraRefWidth;
                ppc.refResolutionY = SkpProjectSetup.CameraRefHeight;
                var cam = ppc.GetComponent<Camera>();
                if (cam != null) cam.orthographicSize = SkpProjectSetup.CameraRefHeight / 2f / SkpProjectSetup.CameraPPU;
                EditorUtility.SetDirty(ppc);
                changed = true;
            }
            if (changed) EditorSceneManager.SaveScene(scene);
        }
        Debug.Log("[SkpTala48Setup] cameras at 1440x810 / 48 PPU");
    }

    public static void RunBatch()
    {
        Run();
        EditorApplication.Exit(0);
    }
}
