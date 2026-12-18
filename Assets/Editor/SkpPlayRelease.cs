using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class SkpPlayRelease
{
    public static void Build()
    {
        var target = UnityEditor.Build.NamedBuildTarget.Android;
        PlayerSettings.productName = "Sa Kabilang Pinto";
        PlayerSettings.SetApplicationIdentifier(target, "com.pangkatparol.sakabilangpinto");
        PlayerSettings.Android.bundleVersionCode = 5;
        SkpHandoffBuild.ApplyBranding();
        var adaptive = PlayerSettings.GetSupportedIconKinds(target)
            .First(k => k.ToString().IndexOf("Adaptive", StringComparison.OrdinalIgnoreCase) >= 0);
        var adaptiveSlots = PlayerSettings.GetPlatformIcons(target, adaptive);
        if (adaptiveSlots.Length == 0 || adaptiveSlots.Any(s => s.GetTextures().Length < s.minLayerCount ||
            s.GetTextures().Any(t => t == null)))
            throw new InvalidOperationException("Android adaptive launcher icon layers are missing.");
        Debug.Log($"Release launcher icon: {adaptiveSlots.Length} adaptive sizes have custom artwork layers.");
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        EditorUserBuildSettings.buildAppBundle = true;
        EditorUserBuildSettings.development = false;
        EditorUserBuildSettings.allowDebugging = false;
        EditorUserBuildSettings.androidCreateSymbols = AndroidCreateSymbols.Public;
        var originalKeystore = PlayerSettings.Android.keystoreName;
        var originalAlias = PlayerSettings.Android.keyaliasName;
        bool originalCustomKeystore = PlayerSettings.Android.useCustomKeystore;
        try
        {
            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = Environment.GetEnvironmentVariable("SKP_RELEASE_KEYSTORE");
            PlayerSettings.Android.keystorePass = Environment.GetEnvironmentVariable("SKP_RELEASE_STORE_PASSWORD");
            PlayerSettings.Android.keyaliasName = Environment.GetEnvironmentVariable("SKP_RELEASE_KEY_ALIAS");
            PlayerSettings.Android.keyaliasPass = Environment.GetEnvironmentVariable("SKP_RELEASE_KEY_PASSWORD");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                target = BuildTarget.Android,
                locationPathName = Environment.GetEnvironmentVariable("SKP_RELEASE_OUTPUT"),
                options = BuildOptions.CompressWithLz4HC
            });
            Debug.Log($"Play release build: {report.summary.result}; errors={report.summary.totalErrors}; warnings={report.summary.totalWarnings}");
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("Release build failed.");
        }
        finally
        {
            PlayerSettings.Android.keystorePass = "";
            PlayerSettings.Android.keyaliasPass = "";
            PlayerSettings.Android.keystoreName = originalKeystore;
            PlayerSettings.Android.keyaliasName = originalAlias;
            PlayerSettings.Android.useCustomKeystore = originalCustomKeystore;
            AssetDatabase.SaveAssets();
        }
    }
}
