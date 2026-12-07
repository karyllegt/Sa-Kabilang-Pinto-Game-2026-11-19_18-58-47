using Skp.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Skp.UI
{
    /// <summary>Builds the parchment spread and the title flow's difficulty controls.</summary>
    internal sealed class DifficultyJournal
    {
        const float PopupScale = 0.9f;
        static readonly Color Ink = new Color32(0x49, 0x29, 0x23, 255);
        static readonly Color Copy = new Color32(0x52, 0x2f, 0x25, 255);
        static readonly Color Accent = new Color32(0x80, 0x43, 0x35, 255);
        static readonly Vector2 TopLeft = new Vector2(0f, 1f);

        readonly RectTransform _viewport, _book, _gutter, _doorway;
        readonly DifficultyJournalArt _art;
        readonly TextMeshProUGUI _title, _endlessDescription, _endlessScore;
        readonly Image _endlessIcon;
        readonly PixelButton[] _buttons;

        internal DifficultyJournal(DifficultyScreen screen, DifficultyJournalArt art)
        {
            _art = art;
            _viewport = (RectTransform)screen.transform;
            // The existing title prefab also contains the previous menu's artwork and text.
            bool backWasNested = screen.back.transform.parent != _viewport;
            if (backWasNested)
            {
                screen.back = Object.Instantiate(screen.back, _viewport, false);
                screen.back.name = "Back";
            }
            foreach (Transform child in _viewport)
                if (child != screen.back.transform) child.gameObject.SetActive(false);

            _book = Picture(_viewport, "Parchment spread", art.parchment).rectTransform;
            _book.SetAsFirstSibling();
            _gutter = Picture(_book, "Page gutter", art.gutter).rectTransform;
            _doorway = Picture(_book, "Arched doorway", art.doorway, preserveAspect: true).rectTransform;
            _title = Text(_book, "Journal heading", "", 53f, 40f, Ink,
                FontStyles.SmallCaps | FontStyles.Bold, TextAlignmentOptions.Center);
            _title.lineSpacing = -5f;

            (screen.story, _, _, _) = AddRow(DifficultyId.Story, art.story);
            (screen.standard, _, _, _) = AddRow(DifficultyId.Standard, art.standard);
            (screen.nightmare, _, _, _) = AddRow(DifficultyId.Nightmare, art.nightmare);
            (screen.endless, _endlessDescription, _endlessScore, _endlessIcon) = AddRow(DifficultyId.Endless, art.endless);
            screen.firstSelected = screen.standard;
            _buttons = new[] { screen.story, screen.standard, screen.nightmare, screen.endless };

            var back = (RectTransform)screen.back.transform;
            UiKit.Place(back, TopLeft, TopLeft, new Vector2(14f, -7f), new Vector2(105f, 60f));
            Fit();
        }

        internal TextMeshProUGUI EndlessDescription => _endlessDescription;

        internal void ClearFocus()
        {
            foreach (var button in _buttons) button.SetHighlighted(false);
        }

        internal void SetProgress(bool storyCleared, int best)
        {
            _endlessIcon.sprite = storyCleared ? _art.endless : _art.locked;
            _endlessDescription.text = Loc.Get(storyCleared ? "diff.journal.endless.desc" : "diff.journal.endless.locked");
            _endlessScore.text = storyCleared ? Loc.Format("diff.journal.best", best) : "";
        }

        internal void Fit()
        {
            var viewport = _viewport.rect.size;
            if (viewport.x <= 0f || viewport.y <= 0f) return;

            bool compact = viewport.x < viewport.y;
            var size = compact ? new Vector2(640f, 675f) : new Vector2(1000f, 550f);
            var available = new Vector2(Mathf.Max(1f, viewport.x - 32f), Mathf.Max(1f, viewport.y - 80f));
            float scale = Mathf.Min(available.x / size.x, available.y / size.y) * PopupScale;
            Vector2 center = new Vector2(0.5f, 0.5f);
            UiKit.Place(_book, center, center, new Vector2(0f, -18f), size);
            _book.localScale = new Vector3(scale, scale, 1f);

            _title.text = Loc.Get(compact ? "diff.journal.titleCompact" : "diff.journal.title");
            _gutter.gameObject.SetActive(!compact);
            Place(_gutter, 305f, 1f, 74f, 531f);
            if (compact)
            {
                Place(_title.rectTransform, 24f, 23f, 434f, 136f);
                Place(_doorway, 470f, 16f, 115f, 144f);
            }
            else
            {
                Place(_title.rectTransform, 32f, 54f, 296f, 166f);
                Place(_doorway, 87f, 241f, 186f, 233f);
            }

            float rowTop = compact ? 172f : 38f;
            float rowLeft = compact ? 35f : 394f;
            for (int i = 0; i < _buttons.Length; i++)
                Place((RectTransform)_buttons[i].transform, rowLeft, rowTop + i * 114f, 570f, 111f);
        }

        (PixelButton row, TextMeshProUGUI description, TextMeshProUGUI facts, Image icon) AddRow(DifficultyId id, Sprite emblem)
        {
            var frame = UiKit.Fill(_book, id.ToString(), Color.clear);
            var rect = frame.rectTransform;
            frame.raycastTarget = true;
            frame.canvasRenderer.cullTransparentMesh = false;
            var row = frame.gameObject.AddComponent<PixelButton>();
            row.button = frame.GetComponent<Button>();
            row.button.transition = Selectable.Transition.None;
            row.button.targetGraphic = frame;
            row.frame = frame;

            string key = "diff.journal." + id.ToString().ToLowerInvariant();
            var clear = new Color(1f, 1f, 1f, 0f);
            var colors = new ColorBlock
            {
                normalColor = clear, selectedColor = Color.white, pressedColor = Color.white,
                disabledColor = clear, colorMultiplier = 1f,
            };
            row.UseSpriteStates(UiKit.Theme.white, _art.selected, _art.pressed, UiKit.Theme.white, colors);
            row.frame.preserveAspect = false;
            row.frame.type = Image.Type.Sliced;
            row.frame.pixelsPerUnitMultiplier = 1f;

            if (id != DifficultyId.Endless)
            {
                var rule = UiKit.Fill(rect, "Hairline divider", new Color32(0xa2, 0x76, 0x4e, 80));
                rule.rectTransform.anchorMin = Vector2.zero;
                rule.rectTransform.anchorMax = Vector2.right;
                rule.rectTransform.offsetMin = new Vector2(0f, 0f);
                rule.rectTransform.offsetMax = new Vector2(0f, 1f);
            }

            var icon = Picture(rect, "Difficulty emblem", emblem, preserveAspect: true);
            icon.color = Accent;
            Place(icon.rectTransform, 15f, 18f, 35f, 35f);

            row.label = Text(rect, "Mode name", Loc.Get(key), 32f, 26f, Ink, FontStyles.Bold);
            var description = Text(rect, "Mode description", Loc.Get(key + ".desc"), 22f, 19f, Copy, FontStyles.Italic);
            var facts = Text(rect, "Mode stats", id == DifficultyId.Endless ? "" : Stats(id), 17f, 15f, Copy, FontStyles.Normal);
            StretchText(row.label, 3f, 51f);
            StretchText(description, 55f, 27f);
            StretchText(facts, 82f, 24f);

            var right = new Vector2(1f, 0.5f);
            var outline = Picture(rect, "Focus outline", _art.diamond);
            UiKit.Place(outline.rectTransform, right, new Vector2(0.5f, 0.5f),
                new Vector2(-19f, 7f), new Vector2(15f, 15f));
            row.highlight = UiKit.Fill(rect, "Focus diamond", Accent);
            UiKit.Place(row.highlight.rectTransform, right, new Vector2(0.5f, 0.5f),
                new Vector2(-19f, 7f), new Vector2(10f, 10f));
            row.highlight.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            row.SetHighlighted(false);
            return (row, description, facts, icon);
        }

        string Stats(DifficultyId id)
        {
            var mode = _art.difficulties.Get(id);
            var lives = mode.InfiniteLives ? Loc.Get("diff.journal.infinite") : Loc.Format("diff.journal.lives", mode.lives);
            return Loc.Format("diff.journal.stats", Loc.Format("diff.journal.vitality", mode.vitality), lives);
        }

        TextMeshProUGUI Text(Transform parent, string name, string value, float size, float minimum, Color color,
            FontStyles style, TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft)
        {
            var text = UiKit.Label(parent, name, value, size, color, alignment, false);
            text.font = _art.font;
            text.fontSharedMaterial = _art.font.material;
            text.fontStyle = style;
            text.enableAutoSizing = true;
            text.fontSizeMin = minimum;
            text.fontSizeMax = size;
            text.lineSpacing = 0f;
            return text;
        }

        static Image Picture(Transform parent, string name, Sprite sprite, bool preserveAspect = false)
        {
            var image = UiKit.Fill(parent, name, Color.white);
            image.sprite = sprite;
            image.preserveAspect = preserveAspect;
            return image;
        }

        static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            UiKit.Place(rect, TopLeft, TopLeft, new Vector2(x, -y), new Vector2(width, height));
        }

        static void StretchText(TextMeshProUGUI text, float top, float height)
        {
            var rect = text.rectTransform;
            rect.anchorMin = TopLeft;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(66f, -top - height);
            rect.offsetMax = new Vector2(-38f, -top);
        }
    }
}
