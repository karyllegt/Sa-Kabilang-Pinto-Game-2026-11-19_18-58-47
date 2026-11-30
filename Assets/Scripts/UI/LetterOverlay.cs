using System;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Skp.UI
{
    /// <summary>The parchment clue and the envelope animation that reveals it.</summary>
    internal sealed class LetterOverlay
    {
        const float OpeningSeconds = 1.18f;
        static readonly Color32 TitleInk = new Color32(62, 35, 48, 255);
        static readonly Color32 NoteInk = new Color32(65, 34, 37, 255);
        static readonly Vector2 Center = Vector2.one * 0.5f;

        readonly RectTransform _root;
        readonly CanvasGroup _paper;
        readonly CanvasGroup _envelope;
        readonly GameObject _opening;
        readonly Image _sealed, _pocket, _flap, _seal, _folded;
        readonly TextMeshProUGUI _preface;
        float _elapsed;

        public RectTransform Frame { get; }
        public Image Portrait { get; }
        public TextMeshProUGUI Location { get; }
        public TextMeshProUGUI Title { get; }
        public TextMeshProUGUI Clue { get; }
        public PixelButton Next { get; }

        public LetterOverlay(Transform parent, TMP_FontAsset font, Sprite paper, Sprite sealedEnvelope,
            Sprite pocket, Sprite flap, Sprite seal, Sprite divider, Sprite action, Sprite arrow)
        {
            _root = ScreenParts.FullScreen(parent, "Unfolded letter");
            var shade = UiKit.Scrim(_root);
            shade.color = new Color(0.11f, 0.053f, 0.16f, 0.65f);
            var shadeRect = shade.rectTransform;
            shadeRect.anchorMin = -Vector2.one;
            shadeRect.anchorMax = 2 * Vector2.one;
            shadeRect.offsetMin = shadeRect.offsetMax = Vector2.zero;
            shade.gameObject.AddComponent<EventTrigger>(); // The scrim consumes taps behind the letter.

            var sheet = Picture(_root, "Parchment", paper, Vector2.zero, new Vector2(584, 348));
            sheet.raycastTarget = true;
            Frame = sheet.rectTransform;
            _paper = Frame.gameObject.AddComponent<CanvasGroup>();
            Portrait = Picture(Frame, "Envelope illustration", sealedEnvelope, new Vector2(0, 121), new Vector2(88, 64));
            Location = Label(Frame, font, "Letter location", new Vector2(0, 66), new Vector2(498, 24), 15, NoteInk, true);
            Location.characterSpacing = 5;
            Title = Label(Frame, font, "Letter title", new Vector2(0, 32), new Vector2(513, 51), 33, TitleInk, true);
            _preface = Label(Frame, font, "Letter preface", new Vector2(0, -28), new Vector2(502, 36), 18, NoteInk);
            Clue = Label(Frame, font, "Handwritten clue", new Vector2(0, -78), new Vector2(500, 60), 25, TitleInk, true);
            Picture(Frame, "Letter divider", divider, new Vector2(0, -112), new Vector2(276, 18));

            Next = UiKit.Button(Frame, "Next", "", new Vector2(149, UiKit.MinTarget), 18);
            UiKit.Place((RectTransform)Next.transform, Center, Center, new Vector2(0, -145), new Vector2(149, UiKit.MinTarget));
            Next.frame.color = Color.clear;
            Next.frame.transform.Find("BrassInlay")?.gameObject.SetActive(false);
            Next.frame = Picture(Next.transform, "Amber button face", action, Vector2.zero, new Vector2(149, 44));
            Next.frame.transform.SetAsFirstSibling();
            Next.UseSpriteStates(action, action, action, action, new ColorBlock
            {
                normalColor = new Color32(203, 158, 147, 255),
                selectedColor = new Color32(223, 172, 160, 255),
                pressedColor = new Color32(182, 134, 130, 255),
                disabledColor = new Color32(166, 147, 151, 255)
            });
            Next.frame.preserveAspect = false;
            SetFont(Next.label, font);
            Next.label.color = new Color32(255, 240, 214, 255);
            Next.label.fontStyle = FontStyles.Bold;
            Next.label.characterSpacing = 3;
            Next.label.enableAutoSizing = true;
            Next.label.fontSizeMin = 15;
            Next.label.fontSizeMax = 18;
            UiKit.Stretch(Next.label.rectTransform, 22, 3, 38, 3);
            Picture(Next.transform, "Next arrow", arrow, new Vector2(48, 0), new Vector2(17, 17));

            var opening = UiKit.Fill(_root, "Envelope opening", Color.clear);
            UiKit.Stretch(opening.rectTransform);
            opening.raycastTarget = true; // A tap during the animation goes to DialogBox.Advance.
            _opening = opening.gameObject;
            var rig = UiKit.Rect(opening.transform, "Envelope animation layers");
            UiKit.Place(rig, Center, Center, new Vector2(0, -29), new Vector2(220, 163));
            _envelope = rig.gameObject.AddComponent<CanvasGroup>();
            _flap = Picture(rig, "Hinged flap", flap, new Vector2(0, 78), new Vector2(220, 94));
            _flap.rectTransform.pivot = new Vector2(0.5f, 1);
            _folded = Picture(rig, "Emerging letter", paper, new Vector2(0, 0), new Vector2(166, 99));
            _pocket = Picture(rig, "Envelope pocket", pocket, Vector2.zero, new Vector2(220, 163));
            _sealed = Picture(rig, "Sealed envelope", sealedEnvelope, Vector2.zero, new Vector2(220, 163));
            _seal = Picture(rig, "Lifting wax seal", seal, new Vector2(-3, -10), new Vector2(65, 69));
        }

        public void SetActive(bool visible)
        {
            Frame.gameObject.SetActive(visible);
            _root.gameObject.SetActive(visible);
        }

        public void SetClue(string title, string copy)
        {
            Title.text = CultureInfo.InvariantCulture.TextInfo.ToTitleCase((title ?? "").ToLowerInvariant());
            copy ??= "";
            int quote = copy.IndexOf(": \"", StringComparison.Ordinal);
            if (quote < 0) quote = copy.IndexOf(": “", StringComparison.Ordinal);
            _preface.text = quote < 0 ? "" : copy.Substring(0, quote + 1);
            Clue.text = quote < 0 ? copy : copy.Substring(quote + 2);
            Clue.rectTransform.anchoredPosition = new Vector2(0, quote < 0 ? -59 : -78);
        }

        public void BeginOpening()
        {
            _elapsed = 0;
            _opening.SetActive(true);
            _paper.blocksRaycasts = false;
            SetTextVisible(false);
            DrawOpening(0);
        }

        public bool StepOpening(float unscaledDeltaTime)
        {
            _elapsed += unscaledDeltaTime;
            DrawOpening(Mathf.Clamp01(_elapsed / OpeningSeconds));
            return _elapsed >= OpeningSeconds;
        }

        public void FinishOpening()
        {
            _opening.SetActive(false);
            _paper.alpha = 1;
            _paper.blocksRaycasts = true;
            Frame.localScale = Vector3.one;
            SetTextVisible(true);
        }

        void SetTextVisible(bool visible)
        {
            Location.enabled = visible;
            Title.enabled = visible;
            _preface.enabled = visible;
            Clue.enabled = visible;
            Next.label.enabled = visible;
        }

        void DrawOpening(float t)
        {
            float settle = Ease(0, 0.23f, t);
            float unseal = Ease(0.25f, 0.49f, t);
            float open = Ease(0.29f, 0.62f, t);
            float slide = Ease(0.45f, 0.83f, t);
            float unfold = Ease(0.71f, 1, t);
            float swap = Ease(0.19f, 0.31f, t);
            var rig = (RectTransform)_envelope.transform;
            rig.localScale = Vector3.one * Mathf.Lerp(0.72f, 1, settle);
            rig.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(-9f, 0, settle));
            _envelope.alpha = settle * (1 - unfold);
            SetAlpha(_sealed, 1 - swap);
            SetAlpha(_pocket, swap);
            SetAlpha(_flap, swap);
            _flap.rectTransform.localScale = new Vector3(1, Mathf.Cos(Mathf.PI * open), 1);
            _folded.rectTransform.anchoredPosition = new Vector2(0, Mathf.Lerp(-23, 110, slide));
            _folded.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.87f, 1.31f, slide);
            SetAlpha(_folded, Ease(0.43f, 0.61f, t));
            _seal.rectTransform.anchoredPosition = new Vector2(-3 + 34 * unseal, -10 + 30 * unseal);
            _seal.rectTransform.localRotation = Quaternion.Euler(0, 0, 24 * unseal);
            SetAlpha(_seal, swap * (1 - Ease(0.38f, 0.52f, t)));
            _paper.alpha = unfold;
            Frame.localScale = Vector3.one * Mathf.Lerp(0.88f, 1, unfold);
        }

        static float Ease(float start, float end, float value) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(start, end, value));

        static void SetAlpha(Image image, float alpha) => image.color = new Color(1, 1, 1, alpha);

        static Image Picture(Transform parent, string name, Sprite sprite, Vector2 offset, Vector2 size)
        {
            var image = UiKit.Picture(parent, name, sprite, size);
            UiKit.Place(image.rectTransform, Center, Center, offset, size);
            return image;
        }

        static TextMeshProUGUI Label(Transform parent, TMP_FontAsset font, string name, Vector2 offset,
            Vector2 size, float points, Color color, bool bold = false)
        {
            var text = UiKit.Label(parent, name, "", points, color);
            UiKit.Place(text.rectTransform, Center, Center, offset, size);
            SetFont(text, font);
            text.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            text.enableAutoSizing = true;
            text.fontSizeMin = Mathf.Max(15, points - 5);
            text.fontSizeMax = points;
            text.lineSpacing = 1;
            return text;
        }

        static void SetFont(TextMeshProUGUI text, TMP_FontAsset font)
        {
            if (font == null) return;
            text.font = font;
            text.fontSharedMaterial = font.material;
        }
    }
}
