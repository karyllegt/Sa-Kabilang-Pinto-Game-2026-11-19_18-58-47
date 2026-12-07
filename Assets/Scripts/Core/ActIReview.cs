#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Skp.Core
{
    public static class ActIReview
    {
        public const string SessionKey = "Skp.ActIUiReview";

        public static string NewSaveDirectory() =>
            Path.Combine(Application.temporaryCachePath, "ActIReview", Guid.NewGuid().ToString("N"));

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        static void IsolateEditorSave()
        {
            if (SessionState.GetBool(SessionKey, false))
                GameRoot.SaveDirectoryOverride = NewSaveDirectory();
        }
    }
}
#endif
