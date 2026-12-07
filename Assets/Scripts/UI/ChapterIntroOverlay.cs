using Skp.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Skp.UI
{
    /// <summary>Moonlit Subtitle layout for the opening line of a level.</summary>
    [ExecuteAlways]
    internal sealed class ChapterIntroOverlay : MonoBehaviour
    {
        internal static readonly Color TitleInk = new Color32(246, 211, 145, 255);
        static readonly Color32 StoryInk = new Color32(245, 230, 206, 255);
        const float Inset = 32f;
        const float ButtonWidth = 164f;
        const float ButtonGap = 18f;
        static Texture2D _headingFade, _storyFade;

        public RectTransform Frame { get; private set; }
        public Image Portrait { get; private set; }
        public TextMeshProUGUI Act { get; private set; }
        public TextMeshProUGUI Title { get; private set; }
        public TextMeshProUGUI Story { get; private set; }
        public PixelButton Begin { get; private set; }

        RectTransform _storyRow, _bottomShade;

        public static ChapterIntroOverlay Build(Transform parent)
        {
            var frame = UiKit.Rect(parent, "Chapter intro");
            UiKit.Stretch(frame);
            var overlay = frame.gameObject.AddComponent<ChapterIntroOverlay>();
            overlay.BuildContent(frame);
            return overlay;
        }

        void BuildContent(RectTransform frame)
        {
            Frame = frame;
            // The scene remains visible, but taps belong to the dialogue while it is open.
            var tapArea = Frame.gameObject.AddComponent<Image>();
            tapArea.color = Color.clear;

            if (_headingFade == null) _headingFade = CreateFade(heading: true);
            if (_storyFade == null) _storyFade = CreateFade(heading: false);
            AddShade("Upper subtitle shade", _headingFade, new Vector2(0, 0.61f), Vector2.one);
            _bottomShade = AddShade("Lower subtitle shade", _storyFade, new Vector2(-1, 0), new Vector2(2, 0.43f));

            var heading = UiKit.HStack(Frame, "Chapter heading", 13, align: TextAnchor.MiddleLeft);
            var headingRect = (RectTransform)heading.transform;
            headingRect.anchorMin = new Vector2(0, 1);
            headingRect.anchorMax = new Vector2(0.72f, 1);
            headingRect.pivot = new Vector2(0, 1);
            headingRect.offsetMin = new Vector2(Inset, -26);
            headingRect.offsetMax = new Vector2(0, -26);
            UiKit.Fit(heading, horizontal: false);

            const float badgeSize = 64f;
            var badge = UiKit.Picture(headingRect, "Portrait medallion", null, Vector2.one * badgeSize);
            UiKit.Size(badge, badgeSize, badgeSize);
            Portrait = UiKit.Picture(badge.transform, "Tala portrait", null, Vector2.one * (badgeSize - 8f));
            UiKit.Stretch(Portrait.rectTransform, 4, 4, 4, 4);

            var copy = UiKit.VStack(headingRect, "Chapter title block", 3, align: TextAnchor.MiddleLeft);
            copy.childForceExpandWidth = true;
            UiKit.Size(copy, flexW: 1);
            Act = UiKit.Text(copy.transform, "Act", "", 16, new Color32(227, 201, 166, 255), TextAlignmentOptions.Left);
            Act.fontStyle = FontStyles.Bold;
            Act.characterSpacing = 5;
            Title = UiKit.Text(copy.transform, "Chapter title", "", 36, TitleInk, TextAlignmentOptions.Left);
            Title.fontStyle = FontStyles.Bold;
            Title.characterSpacing = -2;

            var story = UiKit.VStack(Frame, "Chapter story", padding: new RectOffset(15, 0, 0, 0),
                align: TextAnchor.LowerLeft);
            _storyRow = (RectTransform)story.transform;
            _storyRow.anchorMin = Vector2.zero;
            _storyRow.anchorMax = Vector2.right;
            _storyRow.pivot = Vector2.zero;
            story.childForceExpandWidth = true;
            UiKit.Fit(story, horizontal: false);
            Story = UiKit.Text(story.transform, "Story", "", 22, StoryInk, TextAlignmentOptions.BottomLeft);

            var rule = UiKit.Fill(_storyRow, "Subtitle rule", new Color32(202, 157, 98, 255));
            rule.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var ruleRect = rule.rectTransform;
            ruleRect.anchorMin = Vector2.zero;
            ruleRect.anchorMax = Vector2.up;
            ruleRect.pivot = Vector2.zero;
            ruleRect.anchoredPosition = Vector2.zero;
            ruleRect.sizeDelta = new Vector2(2, 0);

            Begin = UiKit.Button(Frame, "Begin", "", new Vector2(ButtonWidth, UiKit.MinTarget), 20);
            UiKit.Place((RectTransform)Begin.transform, Vector2.right, Vector2.right,
                new Vector2(-Inset, 24), new Vector2(ButtonWidth, UiKit.MinTarget));

            var art = Resources.Load<CampaignArt>(CampaignArt.ResourcePath)?.ui;
            GameplayUiSkin.Load()?.ApplyChapterIntro(badge, Begin, art, Act, Title, Story);
            foreach (var label in new[] { Act, Title, Story, Begin.label }) label.lineSpacing = 2;
            FitFooter();
        }

        void OnEnable() => FitFooter();
        void OnRectTransformDimensionsChange() => FitFooter();

        RectTransform AddShade(string name, Texture2D texture, Vector2 min, Vector2 max)
        {
            var rect = UiKit.Rect(Frame, name);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = new Vector2(-48, -28);
            rect.offsetMax = new Vector2(48, 0);
            var image = rect.gameObject.AddComponent<RawImage>();
            image.texture = texture;
            image.raycastTarget = false;
            return rect;
        }

        static Texture2D CreateFade(bool heading)
        {
            // Keep the shade dark behind text even when a bright ledge is immediately behind it.
            const int height = 64;
            int width = heading ? 64 : 2;
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                float distance = (heading ? height - 1 - y : y) / (float)(height - 1);
                float vertical = 1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.55f, 1f, distance));
                for (int x = 0; x < width; x++)
                {
                    float across = x / (float)(width - 1);
                    float horizontal = heading ? 1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.54f, 0.92f, across)) : 1f;
                    pixels[y * width + x] = new Color32(16, 10, 24, (byte)Mathf.RoundToInt(242 * vertical * horizontal));
                }
            }
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = heading ? "Chapter heading fade" : "Chapter story fade",
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        void FitFooter()
        {
            if (_storyRow == null) return;
            bool narrow = Frame.rect.width < 660f;
            float bottom = narrow ? 24 + UiKit.MinTarget + 8 : 29;
            float right = narrow ? Inset : Mathf.Max(Inset + ButtonWidth + ButtonGap, Frame.rect.width * 0.36f);
            _storyRow.anchoredPosition = new Vector2(Inset, bottom);
            _storyRow.sizeDelta = new Vector2(-Inset - right, _storyRow.sizeDelta.y);
            if (_bottomShade != null) _bottomShade.anchorMax = new Vector2(2, narrow ? 0.6f : 0.43f);
        }
    }
}
