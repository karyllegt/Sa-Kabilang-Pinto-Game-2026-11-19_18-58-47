// Populate the skill library without overwriting authored icons or labels.
using System.Collections.Generic;
using Skp.Skills;
using UnityEditor;
using UnityEngine;

public static class SkpSkillSetup
{
    public const string TuningPath = "Assets/Data/SkillTuning.asset";
    public const string LibraryPath = "Assets/Resources/Skills/SkillLibrary.asset";
    public const string BankPath = "Assets/Resources/Audio/SfxBank.asset";
    const string Effects = "Assets/Art/Recovered/Effects";
    public const string BoltSprite = Effects + "/Effect2.asset";
    public const string VeilRingSprite = Effects + "/Effect7.asset";
    public const string GlideWingsSprite = Effects + "/Effect8.asset";

    [MenuItem("Sa Kabilang Pinto/Setup/Run M6 Skills Setup")]
    public static void RunAll() => SkpProjectSetup.RunAll(); // rebuilds everything, this step included

    /// <summary>Called by SkpProjectSetup.RunAll before the prefabs and scenes are built.</summary>
    public static void CreateAssets()
    {
        SkpLevelSetup.CreateDataAssets(); // the SkillDefinitions exist first
        SkpProjectSetup.EnsureFolder("Assets/Resources/Skills");

        var tuning = AssetDatabase.LoadAssetAtPath<SkillTuning>(TuningPath);
        if (tuning == null) { tuning = ScriptableObject.CreateInstance<SkillTuning>(); AssetDatabase.CreateAsset(tuning, TuningPath); }

        var defs = new List<SkillDefinition>();
        foreach (var e in SkillCatalog.Defaults)
        {
            var d = AssetDatabase.LoadAssetAtPath<SkillDefinition>(SkpLevelSetup.SkillPath(e.id));
            if (d == null) { Debug.LogError("[SkpSkillSetup] missing skill " + e.id); continue; }
            if (string.IsNullOrEmpty(d.shortLabel)) d.shortLabel = e.shortLabel;
            if (string.IsNullOrEmpty(d.keyHint)) d.keyHint = e.keyHint;
            if (string.IsNullOrEmpty(d.cue)) d.cue = e.cue;
            d.level = SkillIds.LevelOf(e.id);
            if (d.icon == null) d.icon = AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Art/Recovered/Skills/{e.id}.asset");
            EditorUtility.SetDirty(d);
            defs.Add(d);
        }

        var lib = AssetDatabase.LoadAssetAtPath<SkillLibrary>(LibraryPath);
        if (lib == null) { lib = ScriptableObject.CreateInstance<SkillLibrary>(); AssetDatabase.CreateAsset(lib, LibraryPath); }
        lib.skills = defs.ToArray();
        lib.tuning = tuning;
        EditorUtility.SetDirty(lib);
        AssetDatabase.SaveAssets();
        SkillLibrary.ClearCache();
    }
}
