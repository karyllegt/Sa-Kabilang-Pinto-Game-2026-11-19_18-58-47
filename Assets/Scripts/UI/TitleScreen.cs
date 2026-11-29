using UnityEngine;

namespace Skp.UI
{
    [ExecuteAlways]
    public class TitleScreen : UiScreen
    {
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
            float scale = Mathf.Min(bounds.width / referenceSize.x, bounds.height / referenceSize.y);
            stage.sizeDelta = referenceSize * scale;
        }

        public void Bind(bool canContinue)
        {
            firstSelected = newJourney;
            selection.Configure(Rows, canContinue);
        }
    }
}
