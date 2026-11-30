using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Skp.UI
{
    /// <summary>The lower-third layout for the opening line of a level.</summary>
    internal sealed class ChapterIntroOverlay
    {
        internal static readonly Color TitleInk = new Color32(246, 211, 145, 255);
        static readonly Color32 StoryInk = new Color32(245, 230, 206, 255);

        public RectTransform Frame { get; }
        public Image Portrait { get; }
        public TextMeshProUGUI Act { get; }
        public TextMeshProUGUI Title { get; }
        public TextMeshProUGUI Story { get; }
        public PixelButton Begin { get; }

        public ChapterIntroOverlay(Transform parent)
        {
            var row = UiKit.HStack(parent, "Chapter intro", 18, UiKit.Pad(20, 14), TextAnchor.MiddleLeft);
            Frame = (RectTransform)row.transform;
            Frame.anchorMin = new Vector2(0.04f, 0);
            Frame.anchorMax = new Vector2(0.96f, 0);
            Frame.pivot = new Vector2(0.5f, 0);
            Frame.anchoredPosition = new Vector2(0, 22);
            Frame.sizeDelta = Vector2.zero;
            UiKit.Fit(row, horizontal: false);

            var panel = Frame.gameObject.AddComponent<Image>();
            panel.sprite = UiKit.Theme.white;
            panel.color = new Color32(40, 27, 49, 255);
            AddBrassRule("Top rule", 1, 2, new Color32(194, 156, 100, 255));
            AddBrassRule("Bottom rule", 0, 1, new Color32(134, 91, 60, 255));

            const float badgeSize = 88f;
            var badge = UiKit.Picture(Frame, "Portrait medallion", null, Vector2.one * badgeSize);
            UiKit.Size(badge, badgeSize, badgeSize);
            Portrait = UiKit.Picture(badge.transform, "Tala portrait", null, Vector2.one * (badgeSize - 12f));
            UiKit.Stretch(Portrait.rectTransform, 6, 6, 6, 6);

            var copy = UiKit.VStack(Frame, "Chapter text", 3, align: TextAnchor.MiddleLeft);
            copy.childForceExpandWidth = true;
            UiKit.Size(copy, flexW: 1);
            Act = UiKit.Text(copy.transform, "Act", "", 15, new Color32(208, 221, 191, 255), TextAlignmentOptions.Left);
            Act.fontStyle = FontStyles.Bold;
            Act.characterSpacing = 6;
            Title = UiKit.Text(copy.transform, "Chapter title", "", 36, TitleInk, TextAlignmentOptions.Left);
            Title.fontStyle = FontStyles.Bold;
            Title.characterSpacing = -4;
            Story = UiKit.Text(copy.transform, "Story", "", 20, StoryInk, TextAlignmentOptions.TopLeft);

            const float buttonWidth = 152f;
            var action = UiKit.VStack(Frame, "Chapter action", align: TextAnchor.LowerCenter);
            UiKit.Size(action, buttonWidth, flexH: 1);
            Begin = UiKit.Button(action.transform, "Begin", "", new Vector2(buttonWidth, UiKit.MinTarget), 19);
            Begin.label.fontStyle = FontStyles.Bold;
            Begin.label.characterSpacing = 5;
            GameplayUiSkin.Load()?.ApplyChapterIntro(badge, Begin, Act, Title, Story);
            foreach (var label in new[] { Act, Title, Story, Begin.label }) label.lineSpacing = 2;
            Begin.label.color = new Color32(255, 243, 216, 255);
        }

        void AddBrassRule(string name, float edge, float height, Color color)
        {
            var rule = UiKit.Fill(Frame, name, color);
            rule.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var rect = rule.rectTransform;
            rect.anchorMin = new Vector2(0, edge);
            rect.anchorMax = new Vector2(1, edge);
            rect.pivot = new Vector2(0.5f, edge);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(0, height);
        }
    }
}
