using UnityEngine;
using DeviceScreen = UnityEngine.Device.Screen;

namespace Skp.UI
{
    [ExecuteAlways]
    public class TitleScreen : UiScreen
    {
        const float WidePhoneAspect = 13f / 6f;
        const float TapTargetDp = 48f;
        const float ReferenceDpi = 160f;

        MenuRect[] _menuRows, _rowArt, _separators;
        MenuRect _logo, _topDivider, _bottomDivider;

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
            // On unusually wide displays give the logo and rows room to breathe inside the safe area.
            float extraWidth = Mathf.Max(0, bounds.width - height * WidePhoneAspect);
            float width = height * referenceSize.x / referenceSize.y + extraWidth * 0.42f;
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
                _separators = new MenuRect[buttons.Length - 1];
                for (int i = 0; i < buttons.Length; i++)
                {
                    _menuRows[i] = new MenuRect((RectTransform)buttons[i].transform);
                    _rowArt[i] = new MenuRect(buttons[i].titleArtwork.image.rectTransform);
                    if (i < _separators.Length)
                        _separators[i] = new MenuRect((RectTransform)stage.Find($"Menu_Separator_{i + 1}"));
                }
                _logo = new MenuRect((RectTransform)stage.Find("Title_Logo"));
                _topDivider = new MenuRect((RectTransform)stage.Find("Divider_Top"));
                _bottomDivider = new MenuRect((RectTransform)stage.Find("Divider_Bottom"));
            }

            float dpi = SafeAreaFitter.SimulatedDpi ?? DeviceScreen.dpi;
            float screenHeight = SafeAreaFitter.SimulatedScreenHeight ?? DeviceScreen.height;
            float stagePixels = screenHeight * SafeAreaFitter.NormalizedSafeArea().height * stageHeightFraction;
            if (stagePixels <= 0) return;
            float desired = TapTargetDp * (dpi > 0 ? dpi : ReferenceDpi) / ReferenceDpi / stagePixels;
            float authoredHeight = _menuRows[0].Height;
            float authoredPitch = _menuRows[0].Center - _menuRows[1].Center;
            int count = _menuRows.Length;
            // Reserve room for the logo and a small gutter between adjacent hit areas.
            const float gutter = 0.002f;
            float hitHeight = Mathf.Clamp(desired, authoredHeight, 0.82f / count - gutter);
            float pitch = Mathf.Max(authoredPitch, hitHeight + gutter);
            float last = Mathf.Max(_menuRows[count - 1].Center - (count - 1) * (pitch - authoredPitch) * 0.5f,
                hitHeight * 0.5f + 0.018f);
            float first = last + (count - 1) * pitch;

            for (int i = 0; i < count; i++)
            {
                float center = first - i * pitch;
                _menuRows[i].CenterAt(center, hitHeight);
                _rowArt[i].CenterAt(_rowArt[i].Center, _rowArt[i].Height * authoredHeight / hitHeight);
                if (i < _separators.Length)
                    _separators[i].CenterAt(center - pitch * 0.5f, _separators[i].Height);
            }

            float headerRoom = Mathf.Clamp01((1f - first - hitHeight * 0.5f - 0.012f) /
                (1f - _topDivider.Bottom));
            _logo.Place(1f - (1f - _logo.Bottom) * headerRoom, 1f - (1f - _logo.Top) * headerRoom);
            _topDivider.Place(1f - (1f - _topDivider.Bottom) * headerRoom,
                1f - (1f - _topDivider.Top) * headerRoom);

            float footerRoom = Mathf.Clamp01((last - hitHeight * 0.5f - gutter) / _bottomDivider.Top);
            _bottomDivider.Place(_bottomDivider.Bottom * footerRoom, _bottomDivider.Top * footerRoom);
        }

        public void Bind(bool canContinue)
        {
            firstSelected = newJourney;
            selection.Configure(Rows, canContinue);
        }
    }
}
