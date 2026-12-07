using Skp.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class SkpEditorPlayMode
{
    const string PlayOpenSceneMenu = "Sa Kabilang Pinto/Play Open Scene Once";
    const string ReviewActIMenu = "Sa Kabilang Pinto/Play Act I UI Review";
    static bool _playOpenScene;
    static bool _reviewActI;

    [InitializeOnLoadMethod]
    static void ConfigurePlayMode()
    {
        // Batch PlayMode tests set up their own scenes and saves.
        if (Application.isBatchMode) return;
        EditorApplication.delayCall += () =>
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode) SetCampaignStartScene();
        };
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    static void SetCampaignStartScene()
    {
        string path = $"{SkpProjectSetup.ScenesDir}/{SceneNames.Boot}.unity";
        var boot = AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
        if (boot != null) EditorSceneManager.playModeStartScene = boot;
    }

    static void OnPlayModeChanged(PlayModeStateChange change)
    {
        if (change == PlayModeStateChange.ExitingEditMode)
        {
            bool playOpenScene = _playOpenScene;
            _playOpenScene = false;
            bool reviewActI = _reviewActI;
            _reviewActI = false;
            if (!playOpenScene) SetCampaignStartScene();

            SessionState.SetBool(ActIReview.SessionKey, reviewActI);
            if (reviewActI) GameRoot.SaveDirectoryOverride = ActIReview.NewSaveDirectory();
        }
        else if (change == PlayModeStateChange.EnteredEditMode)
        {
            if (SessionState.GetBool(ActIReview.SessionKey, false))
                GameRoot.SaveDirectoryOverride = null;
            SessionState.EraseBool(ActIReview.SessionKey);
            SetCampaignStartScene();
        }
    }

    [MenuItem(PlayOpenSceneMenu, true)]
    static bool CanPlayOpenScene() => !EditorApplication.isPlayingOrWillChangePlaymode;

    [MenuItem(ReviewActIMenu, true)]
    static bool CanReviewActI() => !EditorApplication.isPlayingOrWillChangePlaymode;

    [MenuItem(ReviewActIMenu)]
    static void PlayActIReview()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        _reviewActI = true;
        SetCampaignStartScene();
        EditorApplication.EnterPlaymode();
    }

    [MenuItem(PlayOpenSceneMenu)]
    static void PlayOpenScene()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        _playOpenScene = true;
        EditorSceneManager.playModeStartScene = null;
        EditorApplication.EnterPlaymode();
    }
}
