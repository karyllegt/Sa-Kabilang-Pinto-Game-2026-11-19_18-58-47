// M8: audio and game feel assets.
// - The active soundtrack and cue assignments come from SkpPresentationUpgrade.
// - Prototype music loops can still be regenerated when all of the original OGGs are present.
// - The Audio Mixer (Assets/Audio/SkpMixer.mixer): Master > Music, SFX > (Game, UI), with exposed MusicVolume,
//   SfxVolume, GameVolume, MusicPitch, MusicCutoff (a Lowpass Simple on Music) and a compressor on Master.
//   Unity has no public API to build mixers, so this uses the Editor's own AudioMixerController by reflection.
// - Particle sprites and material, AudioTuning and FeelTuning (Resources), Sfx bank volumes with headroom.
// Menu: Sa Kabilang Pinto > Setup > Run M8 Audio Setup. Batch: -executeMethod SkpAudioSetup.RunAll
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Skp.Audio;
using Skp.Core;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

public static class SkpAudioSetup
{
    public const string MixerPath = "Assets/Audio/SkpMixer.mixer";
    public const string LoopDir = "Assets/Audio/Music/Loops";
    public const string TuningPath = "Assets/Resources/Audio/AudioTuning.asset";
    public const string FeelPath = "Assets/Resources/Feel/FeelTuning.asset";
    public const string FxDir = "Assets/Art/Fx";
    public const string ParticleMaterialPath = FxDir + "/fx_particles.mat";
    public const float LoopCrossfadeSeconds = 2f;
    /// <summary>Peak target for effect clips after the bank volume (headroom for overlapping voices).</summary>
    public const float SfxPeak = 0.7f;
    /// <summary>Peak target for the music loops.</summary>
    public const float MusicPeak = 0.85f;

    public static readonly string[] Tracks = { "menu", "a1", "a2", "a3", "boss" };
    public static string LoopPath(string track) => $"{LoopDir}/mus_{track}_loop.wav";

    [MenuItem("Sa Kabilang Pinto/Setup/Run M8 Audio Setup")]
    public static void RunAll() => SkpProjectSetup.RunAll();

    /// <summary>Called by SkpProjectSetup.RunAll after the M6 skill assets (the bank exists).</summary>
    public static void CreateAssets()
    {
        SkpProjectSetup.EnsureFolder(LoopDir);
        SkpProjectSetup.EnsureFolder("Assets/Resources/Audio");
        SkpProjectSetup.EnsureFolder("Assets/Resources/Feel");
        SkpProjectSetup.EnsureFolder(FxDir);

        if (Tracks.All(track => File.Exists($"Assets/Audio/Music/mus_{track}.ogg"))) MakeLoops();
        AssetDatabase.Refresh();
        var groups = BuildMixer();
        SkpProjectSetup.CreateIfMissing<SfxBank>(SkpSkillSetup.BankPath);
        BuildTuning(groups);
        SkpPresentationUpgrade.ApplyRecordedAudio();
        BuildFeel();
        AssetDatabase.SaveAssets();
        Debug.Log("[SkpAudioSetup] M8 audio and feel assets ready.");
    }

    static void WriteWav(string path, float[] data, int rate)
    {
        using var ms = new MemoryStream();
        using (var w = new BinaryWriter(ms))
        {
            int bytes = data.Length * 2;
            w.Write(new[] { (byte)'R', (byte)'I', (byte)'F', (byte)'F' });
            w.Write(36 + bytes);
            w.Write(new[] { (byte)'W', (byte)'A', (byte)'V', (byte)'E', (byte)'f', (byte)'m', (byte)'t', (byte)' ' });
            w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
            w.Write(new[] { (byte)'d', (byte)'a', (byte)'t', (byte)'a' });
            w.Write(bytes);
            foreach (var s in data) w.Write((short)Mathf.RoundToInt(Mathf.Clamp(s, -1f, 1f) * 32000f));
            w.Flush();
            var b = ms.ToArray();
            if (File.Exists(path) && File.ReadAllBytes(path).SequenceEqual(b)) return;
            File.WriteAllBytes(path, b);
        }
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
    }

    // ------------------------------------------------------------------ music loops

    /// <summary>
    /// Crossfade loop: with length L and crossfade C, out[i] = head[i] * sin + tail[L - C + i] * cos for i &lt; C,
    /// then the rest of the track up to L - C. The last output sample is followed (on loop) by out[0], which
    /// continues the tail exactly, so there is no click and no gap.
    /// </summary>
    public static float[] CrossfadeLoop(float[] src, int fade)
    {
        int L = src.Length;
        fade = Mathf.Clamp(fade, 1, L / 3);
        int n = L - fade;
        var o = new float[n];
        for (int i = 0; i < n; i++) o[i] = src[i];
        for (int i = 0; i < fade; i++)
        {
            float x = (i + 0.5f) / fade;
            o[i] = src[i] * Mathf.Sin(x * Mathf.PI * 0.5f) + src[n + i] * Mathf.Cos(x * Mathf.PI * 0.5f);
        }
        return o;
    }

    static void MakeLoops()
    {
        foreach (var tr in Tracks)
        {
            string src = $"Assets/Audio/Music/mus_{tr}.ogg";
            if (!File.Exists(src)) { Debug.LogError("[SkpAudioSetup] missing " + src); continue; }
            string loop = LoopPath(tr);
            // a loop is rebuilt only when missing (decoding is slow); delete it to rebuild
            if (File.Exists(loop)) { ConfigureLoop(loop); continue; }

            // decode a temporary copy (the provided file stays streamed and untouched)
            string tmp = $"{LoopDir}/decode_{tr}.ogg";
            File.Copy(src, tmp, true);
            AssetDatabase.ImportAsset(tmp, ImportAssetOptions.ForceUpdate);
            var ai = (AudioImporter)AssetImporter.GetAtPath(tmp);
            var s = ai.defaultSampleSettings;
            s.loadType = AudioClipLoadType.DecompressOnLoad;
            s.compressionFormat = AudioCompressionFormat.PCM;
            ai.defaultSampleSettings = s;
            ai.forceToMono = true;
            ai.SaveAndReimport();
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(tmp);
            if (clip == null) { Debug.LogError("[SkpAudioSetup] could not decode " + src); continue; }
            clip.LoadAudioData();
            var data = new float[clip.samples * clip.channels];
            if (!clip.GetData(data, 0)) { Debug.LogError("[SkpAudioSetup] GetData failed for " + src); AssetDatabase.DeleteAsset(tmp); continue; }
            int rate = clip.frequency;
            AssetDatabase.DeleteAsset(tmp);

            // trim leading and trailing near-silence so the loop does not breathe
            int a = 0, b = data.Length - 1;
            while (a < b && Mathf.Abs(data[a]) < 0.003f) a++;
            while (b > a && Mathf.Abs(data[b]) < 0.003f) b--;
            var trimmed = new float[b - a + 1];
            Array.Copy(data, a, trimmed, 0, trimmed.Length);
            var outData = CrossfadeLoop(trimmed, Mathf.RoundToInt(LoopCrossfadeSeconds * rate));
            float peak = 0;
            foreach (var v in outData) peak = Mathf.Max(peak, Mathf.Abs(v));
            if (peak > 0) for (int i = 0; i < outData.Length; i++) outData[i] *= MusicPeak / peak;
            WriteWav(loop, outData, rate);
            ConfigureLoop(loop);
        }
    }

    static void ConfigureLoop(string path)
    {
        var ai = AssetImporter.GetAtPath(path) as AudioImporter;
        if (ai == null) return;
        var s = ai.defaultSampleSettings;
        bool change = s.loadType != AudioClipLoadType.Streaming || s.compressionFormat != AudioCompressionFormat.Vorbis || Math.Abs(s.quality - 0.5f) > 0.001f || !ai.forceToMono;
        if (!change) return;
        s.loadType = AudioClipLoadType.Streaming;
        s.compressionFormat = AudioCompressionFormat.Vorbis;
        s.quality = 0.5f; // same as SkpAssetImportSettings, so imports agree
        ai.defaultSampleSettings = s;
        ai.forceToMono = true;
        ai.SaveAndReimport();
    }

    // ------------------------------------------------------------------ mixer

    public class MixerGroups { public AudioMixer mixer; public AudioMixerGroup master, music, sfx, game, ui; }

    static readonly BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

    static MixerGroups BuildMixer()
    {
        var existing = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
        if (existing != null && MixerComplete(existing)) return Groups(existing);
        if (existing != null) AssetDatabase.DeleteAsset(MixerPath);

        var asm = typeof(Editor).Assembly;
        Type tCtrl = asm.GetType("UnityEditor.Audio.AudioMixerController");
        Type tGroup = asm.GetType("UnityEditor.Audio.AudioMixerGroupController");
        Type tEffect = asm.GetType("UnityEditor.Audio.AudioMixerEffectController");
        Type tGroupPath = asm.GetType("UnityEditor.Audio.AudioGroupParameterPath");
        Type tEffectPath = asm.GetType("UnityEditor.Audio.AudioEffectParameterPath");
        if (tCtrl == null || tGroup == null || tEffect == null || tGroupPath == null || tEffectPath == null)
        {
            Debug.LogError("[SkpAudioSetup] the Editor's mixer types were not found; mixer not built");
            return null;
        }

        var ctrl = tCtrl.GetMethod("CreateMixerControllerAtPath", Any).Invoke(null, new object[] { MixerPath });
        object master = tCtrl.GetProperty("masterGroup", Any).GetValue(ctrl);
        object NewGroup(string name, object parent)
        {
            var g = tCtrl.GetMethod("CreateNewGroup", Any).Invoke(ctrl, new object[] { name, false });
            tCtrl.GetMethod("AddChildToParent", Any).Invoke(ctrl, new[] { g, parent });
            // views are only for the mixer window; a new mixer has none, so the call is skipped
            return g;
        }
        var music = NewGroup("Music", master);
        var sfx = NewGroup("SFX", master);
        var game = NewGroup("Game", sfx);
        var ui = NewGroup("UI", sfx);

        object NewEffect(object group, string effectName, int index)
        {
            var e = Activator.CreateInstance(tEffect, Any, null, new object[] { effectName }, null);
            var addSub = tCtrl.GetMethod("AddNewSubAsset", Any);
            if (addSub != null) addSub.Invoke(ctrl, new[] { e, (object)false });
            else AssetDatabase.AddObjectToAsset((UnityEngine.Object)e, (UnityEngine.Object)ctrl);
            tEffect.GetMethod("PreallocateGUIDs", Any).Invoke(e, null);
            tGroup.GetMethod("InsertEffect", Any).Invoke(group, new[] { e, (object)index });
            return e;
        }
        var lowpass = NewEffect(music, "Lowpass Simple", 0);
        var comp = NewEffect(master, "Compressor", 1);

        GUID G(object o, string method) => (GUID)tGroup.GetMethod(method, Any).Invoke(o, null);
        GUID EG(object e, string param) => (GUID)tEffect.GetMethod("GetGUIDForParameter", Any).Invoke(e, new object[] { param });

        void ExposeGroup(object group, GUID guid, string name) => Expose(ctrl, tCtrl, Activator.CreateInstance(tGroupPath, Any, null, new[] { group, (object)guid }, null), guid, name);
        void ExposeEffect(object group, object effect, GUID guid, string name) => Expose(ctrl, tCtrl, Activator.CreateInstance(tEffectPath, Any, null, new[] { group, effect, (object)guid }, null), guid, name);

        ExposeGroup(music, G(music, "GetGUIDForVolume"), AudioTuning.MusicVolume);
        ExposeGroup(music, G(music, "GetGUIDForPitch"), AudioTuning.MusicPitch);
        ExposeGroup(sfx, G(sfx, "GetGUIDForVolume"), AudioTuning.SfxVolume);
        ExposeGroup(game, G(game, "GetGUIDForVolume"), AudioTuning.GameVolume);
        var cutoffGuid = EG(lowpass, "Cutoff freq");
        ExposeEffect(music, lowpass, cutoffGuid, AudioTuning.MusicCutoff);

        // start values: open filter, music under the effects, a gentle master compressor against overlaps
        var snap = tCtrl.GetProperty("TargetSnapshot", Any)?.GetValue(ctrl) ?? tCtrl.GetProperty("startSnapshot", Any)?.GetValue(ctrl);
        if (snap != null)
        {
            var setValue = snap.GetType().GetMethod("SetValue", Any, null, new[] { typeof(GUID), typeof(float) }, null);
            void Set(GUID g, float v) { if (setValue != null) setValue.Invoke(snap, new object[] { g, v }); }
            Set(cutoffGuid, 22000f);
            Set(G(music, "GetGUIDForVolume"), -9f);
            Set(G(sfx, "GetGUIDForVolume"), -3f);
            Set(EG(comp, "Threshold"), -10f);
            Set(EG(comp, "Attack"), 5f);
            Set(EG(comp, "Release"), 80f);
        }
        EditorUtility.SetDirty((UnityEngine.Object)ctrl);
        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(MixerPath, ImportAssetOptions.ForceUpdate);
        var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
        if (mixer == null || !MixerComplete(mixer)) Debug.LogError("[SkpAudioSetup] mixer built but incomplete: " + MixerPath);
        return Groups(mixer);
    }

    static void Expose(object ctrl, Type tCtrl, object path, GUID guid, string name)
    {
        tCtrl.GetMethod("AddExposedParameter", Any).Invoke(ctrl, new[] { path });
        var prop = tCtrl.GetProperty("exposedParameters", Any);
        var arr = (Array)prop.GetValue(ctrl);
        for (int i = 0; i < arr.Length; i++)
        {
            var el = arr.GetValue(i);
            var gField = el.GetType().GetField("guid", Any);
            if (gField == null || !gField.GetValue(el).Equals(guid)) continue;
            el.GetType().GetField("name", Any).SetValue(el, name);
            arr.SetValue(el, i);
        }
        prop.SetValue(ctrl, arr);
        tCtrl.GetMethod("OnChangedExposedParameter", Any)?.Invoke(ctrl, null);
    }

    public static readonly string[] Exposed = { AudioTuning.MusicVolume, AudioTuning.SfxVolume, AudioTuning.GameVolume, AudioTuning.MusicPitch, AudioTuning.MusicCutoff };

    static bool MixerComplete(AudioMixer m)
    {
        if (m == null) return false;
        foreach (var n in new[] { "Music", "SFX", "Game", "UI" }) if (m.FindMatchingGroups("Master/" + (n == "Game" || n == "UI" ? "SFX/" : "") + n).Length == 0) return false;
        var prop = m.GetType().GetProperty("exposedParameters", Any);
        if (prop == null) return false;
        var names = new HashSet<string>();
        foreach (var el in (Array)prop.GetValue(m)) names.Add((string)el.GetType().GetField("name", Any).GetValue(el));
        return Exposed.All(names.Contains);
    }

    static MixerGroups Groups(AudioMixer m)
    {
        if (m == null) return null;
        AudioMixerGroup One(string p) { var g = m.FindMatchingGroups(p); return g.Length > 0 ? g[0] : null; }
        return new MixerGroups { mixer = m, master = One("Master"), music = One("Master/Music"), sfx = One("Master/SFX"), game = One("Master/SFX/Game"), ui = One("Master/SFX/UI") };
    }

    // ------------------------------------------------------------------ bank, tuning, feel

    public static float Peak(AudioClip clip)
    {
        if (clip == null) return 0;
        clip.LoadAudioData();
        var d = new float[clip.samples * clip.channels];
        if (!clip.GetData(d, 0)) return 1f;
        float p = 0;
        foreach (var v in d) p = Mathf.Max(p, Mathf.Abs(v));
        return p;
    }

    static void BuildTuning(MixerGroups g)
    {
        var t = AssetDatabase.LoadAssetAtPath<AudioTuning>(TuningPath);
        if (t == null) { t = ScriptableObject.CreateInstance<AudioTuning>(); AssetDatabase.CreateAsset(t, TuningPath); }
        if (g != null)
        {
            t.mixer = g.mixer; t.musicGroup = g.music; t.sfxGroup = g.sfx; t.gameGroup = g.game; t.uiGroup = g.ui;
        }
        EditorUtility.SetDirty(t);
    }

    static void BuildFeel()
    {
        var t = AssetDatabase.LoadAssetAtPath<FeelTuning>(FeelPath);
        if (t == null) { t = ScriptableObject.CreateInstance<FeelTuning>(); AssetDatabase.CreateAsset(t, FeelPath); }

        const string effects = "Assets/Art/Recovered/Effects/";
        var flame = AssetDatabase.LoadAssetAtPath<Sprite>(effects + "Effect11.asset");
        var core = AssetDatabase.LoadAssetAtPath<Sprite>(effects + "MoteCore.asset");

        var mat = AssetDatabase.LoadAssetAtPath<Material>(ParticleMaterialPath);
        if (mat == null)
        {
            var sh = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default") ?? Shader.Find("Sprites/Default");
            mat = new Material(sh) { name = "fx_particles" };
            AssetDatabase.CreateAsset(mat, ParticleMaterialPath);
        }
        t.particleMaterial = mat;
        t.flame.sprite = t.ember.sprite = flame;
        t.fragment.sprite = t.veil.sprite = t.bolt.sprite = t.burnt.sprite = t.letterGlow.sprite = core;
        EditorUtility.SetDirty(t);
    }
}
