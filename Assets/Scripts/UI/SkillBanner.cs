using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Skp.UI
{
    /// <summary>Centered illustrated instructions for realm doors and skill pickups.</summary>
    internal sealed class SkillBanner
    {
        static readonly Color32 Brass = new Color32(156, 119, 83, 255);
        static readonly Color32 Gold = new Color32(250, 218, 158, 255);
        static Sprite _roundedFace;

        public RectTransform Frame { get; }
        public Image Icon { get; }
        public TextMeshProUGUI Status { get; }
        public TextMeshProUGUI Title { get; }
        public TextMeshProUGUI Description { get; }
        public PixelButton Continue { get; }

        readonly RectTransform _shade;
        readonly GuidePractice _practice;
        static readonly Vector2 Center = Vector2.one * 0.5f;

        public SkillBanner(Transform parent)
        {
            var shade = UiKit.Fill(parent, "Guide shade", new Color32(9, 4, 20, 184));
            shade.raycastTarget = true;
            _shade = UiKit.Stretch(shade.rectTransform);
            Frame = Face(_shade, "Illustrated guide", Brass).rectTransform;
            UiKit.Place(Frame, Center, Center, Vector2.zero, new Vector2(790, 408));
            var backing = Face(Frame, "Backing", new Color32(35, 17, 36, 255));
            UiKit.Stretch(backing.rectTransform, 1.5f, 1.5f, 1.5f, 1.5f);
            var badge = Face(Frame, "Icon frame", Brass);
            Place(badge.rectTransform, 58, 52, 68, 68);
            var well = Face(badge.transform, "Icon well", new Color32(23, 10, 32, 255));
            UiKit.Stretch(well.rectTransform, 1, 1, 1, 1);
            Icon = UiKit.Picture(well.transform, "Guide icon", null, Vector2.zero);
            UiKit.Stretch(Icon.rectTransform, 5, 5, 5, 5);

            Status = UiKit.Label(Frame, "Progress", "", 16, new Color32(165, 232, 207, 255), TextAlignmentOptions.Left, false);
            Place(Status.rectTransform, 438, 31, 656, 24);
            Status.fontStyle = FontStyles.Bold;
            Status.characterSpacing = 6;
            Title = UiKit.Label(Frame, "Title", "", 35, Gold, TextAlignmentOptions.Left, false);
            Place(Title.rectTransform, 438, 62, 656, 47);
            Title.enableAutoSizing = true;
            Title.fontSizeMin = 22;
            Title.fontSizeMax = 35;
            _practice = GuidePractice.Build(Frame);
            Place(_practice.Strip, 395, 195, 742, 192);
            Description = UiKit.Label(Frame, "Instructions", "", 22,
                new Color32(250, 238, 220, 255), TextAlignmentOptions.Left);
            Place(Description.rectTransform, 314, 347, 578, 100);
            Description.enableAutoSizing = true;
            Description.fontSizeMin = 16;
            Description.fontSizeMax = 22;
            Continue = UiKit.Button(Frame, "Continue", "", new Vector2(144, UiKit.MinTarget), 22);
            Place(Continue.frame.rectTransform, 693, 347, 144, UiKit.MinTarget);
            var colors = ColorBlock.defaultColorBlock;
            colors.normalColor = new Color32(241, 191, 120, 255);
            colors.selectedColor = new Color32(255, 208, 143, 255);
            colors.pressedColor = new Color32(223, 162, 94, 255);
            colors.disabledColor = new Color32(181, 145, 107, 255);
            Continue.UseSpriteStates(RoundedFace, RoundedFace, RoundedFace, RoundedFace, colors);
            Continue.frame.type = Image.Type.Sliced;
            Continue.frame.preserveAspect = false;
            Continue.label.fontStyle = FontStyles.Bold;
            Continue.label.color = new Color32(37, 29, 34, 255);

            var font = Resources.Load<TMP_FontAsset>("Fonts/Alegreya SDF");
            foreach (var label in new[] { Status, Title, Description, Continue.label })
            {
                if (font != null) label.font = font;
                label.lineSpacing = 2;
            }
        }

        static void Place(RectTransform rect, float x, float y, float w, float h) =>
            UiKit.Place(rect, Vector2.up, Center, new Vector2(x, -y), new Vector2(w, h));

        public void SetActive(bool active) => _shade.gameObject.SetActive(active);

        public void Fit()
        {
            var size = _shade.rect.size;
            float scale = Mathf.Min(1f, size.x / 820f, size.y / 438f);
            if (scale > 0) Frame.localScale = Vector3.one * scale;
        }

        public void Show(DialogLine line, bool boy)
        {
            var name = line.Name;
            if (line.Who == Speaker.Skill)
                name = CultureInfo.InvariantCulture.TextInfo.ToTitleCase(name.ToLowerInvariant());
            Title.text = string.IsNullOrEmpty(line.SkillAlias) ? name : $"{name}  <size=55%><i>{line.SkillAlias}</i></size>";
            _practice.Show(line.Illustration, line.StepNumber, boy);
            Fit();
        }

        static Image Face(Transform parent, string name, Color color)
        {
            var face = UiKit.Fill(parent, name, color);
            face.sprite = RoundedFace;
            face.type = Image.Type.Sliced;
            return face;
        }

        static Sprite RoundedFace
        {
            get
            {
                if (_roundedFace != null) return _roundedFace;
                const int size = 20;
                const int radius = 7;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
                {
                    name = "Skill banner rounded corner mask",
                    wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.HideAndDontSave
                };
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0, Mathf.Abs(x + 0.5f - size / 2f) - (size / 2f - radius));
                    float dy = Mathf.Max(0, Mathf.Abs(y + 0.5f - size / 2f) - (size / 2f - radius));
                    float alpha = Mathf.Clamp01(radius + 0.5f - Mathf.Sqrt(dx * dx + dy * dy));
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255));
                }
                texture.SetPixels32(pixels);
                texture.Apply(false, true);
                _roundedFace = Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * 0.5f, 100, 0,
                    SpriteMeshType.FullRect, Vector4.one * radius);
                _roundedFace.hideFlags = HideFlags.HideAndDontSave;
                return _roundedFace;
            }
        }
    }
}
