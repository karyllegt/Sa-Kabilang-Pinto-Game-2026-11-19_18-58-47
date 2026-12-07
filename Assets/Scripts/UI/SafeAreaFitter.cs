using UnityEngine;
using DeviceScreen = UnityEngine.Device.Screen;

namespace Skp.UI
{
    /// <summary>
    /// Fits its RectTransform to the device safe area (notches, rounded corners, gesture bars). Every
    /// screen's content lives under one of these; backgrounds and scrims stay full screen.
    /// Tests and the screenshot audit simulate a notch through <see cref="Simulated"/> (normalized 0..1).
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(RectTransform))]
    public class SafeAreaFitter : MonoBehaviour
    {
        /// <summary>When set, used instead of Screen.safeArea: the safe rect as fractions of the screen.</summary>
        public static Rect? Simulated;
        public static float? SimulatedDpi;
        public static int? SimulatedScreenHeight;

        Rect _applied = new Rect(-1, -1, -1, -1);

        public static Rect NormalizedSafeArea()
        {
            if (Simulated.HasValue) return Simulated.Value;
            if (DeviceScreen.width <= 0 || DeviceScreen.height <= 0) return new Rect(0, 0, 1, 1);
            var sa = DeviceScreen.safeArea;
            return new Rect(sa.x / DeviceScreen.width, sa.y / DeviceScreen.height,
                sa.width / DeviceScreen.width, sa.height / DeviceScreen.height);
        }

        void OnEnable() => Apply();
        void Update() => Apply();

        public void Apply()
        {
            var n = NormalizedSafeArea();
            if (n == _applied) return;
            _applied = n;
            var rt = (RectTransform)transform;
            rt.anchorMin = n.min;
            rt.anchorMax = n.max;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }
}
