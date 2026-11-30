using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Skp.UI
{
    /// <summary>The lower banner shared by all new and previously learned skill pages.</summary>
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

        public SkillBanner(Transform parent)
        {
            var border = Face(parent, "Lantern skill banner", Brass);
            border.raycastTarget = true;
            Frame = border.rectTransform;
            Frame.anchorMin = new Vector2(0.028f, 0);
            Frame.anchorMax = new Vector2(0.972f, 0);
            Frame.pivot = new Vector2(0.5f, 0);
            Frame.anchoredPosition = new Vector2(0, 24);
            Frame.sizeDelta = Vector2.zero;

            var backing = Face(Frame, "Backing", new Color32(21, 25, 31, 255));
            UiKit.Stretch(backing.rectTransform, 1, 1, 1, 1);
            var rule = UiKit.Fill(backing.transform, "Brass rule", new Color32(103, 78, 69, 255)).rectTransform;
            rule.anchorMin = new Vector2(0, 1);
            rule.anchorMax = Vector2.one;
            rule.offsetMin = new Vector2(8, -10);
            rule.offsetMax = new Vector2(-8, -9);

            var row = Frame.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.spacing = 19;
            row.padding = new RectOffset(18, 26, 20, 18);
            row.childAlignment = TextAnchor.MiddleLeft;
            row.childControlWidth = row.childControlHeight = true;
            row.childForceExpandWidth = row.childForceExpandHeight = false;
            backing.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            UiKit.Fit(row, horizontal: false);

            var badge = Face(row.transform, "Icon frame", new Color32(119, 86, 64, 255));
            UiKit.Size(badge, 128, 106);
            var well = Face(badge.transform, "Icon well", new Color32(45, 37, 43, 255));
            UiKit.Stretch(well.rectTransform, 1, 1, 1, 1);
            Icon = UiKit.Picture(well.transform, "Skill icon", null, new Vector2(104, 92));
            UiKit.Stretch(Icon.rectTransform, 12, 7, 12, 7);

            var copy = UiKit.VStack(row.transform, "Skill information", 0, align: TextAnchor.MiddleLeft);
            copy.childForceExpandWidth = true;
            UiKit.Size(copy, flexW: 1);
            Status = UiKit.Text(copy.transform, "Skill status", "", 16, new Color32(169, 218, 202, 255), TextAlignmentOptions.Left);
            Status.fontStyle = FontStyles.Bold;
            Status.characterSpacing = 6;
            Title = UiKit.Text(copy.transform, "Skill name", "", 42, Gold, TextAlignmentOptions.Left);
            Description = UiKit.Text(copy.transform, "Skill description", "", 25,
                new Color32(247, 234, 215, 255), TextAlignmentOptions.Left);

            Continue = UiKit.Button(row.transform, "Continue", "", new Vector2(150, UiKit.MinTarget), 22);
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

        public void SetTitle(string title, string alias)
        {
            var name = CultureInfo.InvariantCulture.TextInfo.ToTitleCase((title ?? "").ToLowerInvariant());
            Title.text = string.IsNullOrEmpty(alias) ? name : $"{name}  <size=55%><i>{alias}</i></size>";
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
