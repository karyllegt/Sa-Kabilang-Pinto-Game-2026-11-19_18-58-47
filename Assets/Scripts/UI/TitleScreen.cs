using UnityEngine;
using DeviceScreen = UnityEngine.Device.Screen;

namespace Skp.UI
{
    [ExecuteAlways]
    public class TitleScreen : UiScreen
    {
        const float TapTargetDp = 48f;
        const float ReferenceDpi = 160f;

        MenuRect[] _menuRows, _rowArt;
        float _topDividerBottom, _bottomDividerTop;

        readonly struct MenuRect
        {
            readonly RectTransform _rect;
            internal readonly float Bottom, Top;
            internal float Center => (Bottom + Top) * 0.5f;
            internal float Height => Top - Bottom;

            internal MenuRect(RectTransform rect)
            {
                _rect = rect;
                Bottom = rect.anchorMin.y;
                Top = rect.anchorMax.y;
            }

            internal void Place(float bottom, float top)
            {
                _rect.anchorMin = new Vector2(_rect.anchorMin.x, bottom);
                _rect.anchorMax = new Vector2(_rect.anchorMax.x, top);
            }

            internal void CenterAt(float center, float height) =>
                Place(center - height * 0.5f, center + height * 0.5f);
        }

        public PixelButton newJourney, continueButton, levelMap, settings, howToPlay, credits;
        public RectTransform stage;
        public Vector2 referenceSize;
        public MainMenuSelectionController selection;

        public PixelButton[] Rows => new[] { newJourney, continueButton, levelMap, settings, howToPlay, credits };

        void OnEnable() => FitArtwork();
        void OnRectTransformDimensionsChange() => FitArtwork();

        void FitArtwork()
        {
            if (stage == null || referenceSize.x <= 0 || referenceSize.y <= 0) return;
            var bounds = ((RectTransform)transform).rect;
            if (bounds.width <= 0 || bounds.height <= 0) return;
            float height = Mathf.Min(bounds.height, bounds.width * referenceSize.y / referenceSize.x);
            float width = height * referenceSize.x / referenceSize.y;
            stage.sizeDelta = new Vector2(width, height);
            if (Application.isPlaying || SafeAreaFitter.SimulatedDpi.HasValue)
                FitTapRows(height / bounds.height);
        }

        void FitTapRows(float stageHeightFraction)
        {
            if (_menuRows == null)
            {
                var buttons = Rows;
                _menuRows = new MenuRect[buttons.Length];
                _rowArt = new MenuRect[buttons.Length];
                for (int i = 0; i < buttons.Length; i++)
                {
                    _menuRows[i] = new MenuRect((RectTransform)buttons[i].transform);
                    _rowArt[i] = new MenuRect(buttons[i].titleArtwork.image.rectTransform);
                }
                _topDividerBottom = ((RectTransform)stage.Find("Divider_Top")).anchorMin.y;
                _bottomDividerTop = ((RectTransform)stage.Find("Divider_Bottom")).anchorMax.y;
            }

            float dpi = SafeAreaFitter.SimulatedDpi ?? DeviceScreen.dpi;
            float screenHeight = SafeAreaFitter.SimulatedScreenHeight ?? DeviceScreen.height;
            float stagePixels = screenHeight * SafeAreaFitter.NormalizedSafeArea().height * stageHeightFraction;
            if (stagePixels <= 0) return;
            float desired = TapTargetDp * (dpi > 0 ? dpi : ReferenceDpi) / ReferenceDpi / stagePixels;
            const float gutter = 0.002f;
            for (int i = 0; i < _menuRows.Length; i++)
            {
                var row = _menuRows[i];
                float upper = i == 0 ? _topDividerBottom : (_menuRows[i - 1].Center + row.Center) * 0.5f;
                float lower = i == _menuRows.Length - 1
                    ? _bottomDividerTop : (row.Center + _menuRows[i + 1].Center) * 0.5f;
                float available = 2f * Mathf.Min(upper - row.Center, row.Center - lower) - gutter;
                float hitHeight = Mathf.Clamp(desired, row.Height, Mathf.Max(row.Height, available));
                row.CenterAt(row.Center, hitHeight);

                // Keep the artwork in the same place when its parent hit area grows.
                float scale = row.Height / hitHeight;
                var art = _rowArt[i];
                art.Place(0.5f + (art.Bottom - 0.5f) * scale, 0.5f + (art.Top - 0.5f) * scale);
            }
        }

        public void Bind(bool canContinue)
        {
            firstSelected = newJourney;
            selection.Configure(Rows, canContinue);
        }
    }
}
