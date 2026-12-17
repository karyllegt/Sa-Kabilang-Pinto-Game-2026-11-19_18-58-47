using Skp.Core;
using Skp.Skills;
using TMPro;
using UnityEngine.UI;
using UnityEngine;

namespace Skp.UI
{
    public class HowToScreen : UiScreen
    {
        static readonly string[] Lessons =
        {
            "left", "right", "down", "jump", "spirit", "inverted", "dash", "ward",
            SkillIds.Veil, SkillIds.Bolt, "pause"
        };
        public static int Pages => 4 + Lessons.Length;
        GuidePractice _practice;
        RectTransform _lesson;
        TextMeshProUGUI _caption;
        public PixelButton back, prev, next;
        public TextMeshProUGUI body, counter;
        [SerializeField] RectTransform illustratedPage;
        [SerializeField] TextMeshProUGUI[] illustratedParagraphs;

        public int Page { get; private set; }
        bool _wired;

        public static HowToScreen Build(Transform parent)
        {
            var th = UiKit.Theme;
            var root = ScreenParts.FullScreen(parent, "HowToScreen");
            var s = root.gameObject.AddComponent<HowToScreen>();
            s.back = ScreenParts.BackButton(root);
            ScreenParts.Heading(root, Loc.Get("how.title"));

            var col = ScreenParts.Column(root, 12, 80);
            var card = UiKit.Box(col.transform, "Card");
            var v = card.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            v.padding = UiKit.Pad(22, 18);
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandHeight = false;
            UiKit.Size(card, 760, 276);
            s.body = UiKit.Text(card.transform, "Body", Loc.Get("how.1"), th.bodySize, th.text, TextAlignmentOptions.TopLeft);
            UiKit.Size(s.body, -1, -1, 1, 1);

            var nav = UiKit.HStack(col.transform, "Pager", 24);
            s.prev = UiKit.Button(nav.transform, "Prev", Loc.Get("common.prev"), new Vector2(120, UiKit.MinTarget), th.smallSize);
            s.counter = UiKit.Text(nav.transform, "Counter", "1 / 3", th.smallSize, th.textDim, TextAlignmentOptions.Center, 80);
            s.next = UiKit.Button(nav.transform, "Next", Loc.Get("common.next"), new Vector2(120, UiKit.MinTarget), th.smallSize);
            s.firstSelected = s.next;
            root.gameObject.SetActive(false);
            return s;
        }

        public void ShowPage(int page)
        {
            if (!_wired)
            {
                _wired = true;
                prev.Clicked += () => ShowPage(Page - 1);
                next.Clicked += () => ShowPage(Page + 1);
            }
            Page = Mathf.Clamp(page, 0, Pages - 1);
            bool practice = Page > 0 && Page <= Lessons.Length;
            if (_lesson != null) _lesson.gameObject.SetActive(practice);
            if (practice)
            {
                // The skinned screen anchors Body inside a full-screen parent. Keep its
                // layout active so the demo fits the same inner bounds as the text.
                body.gameObject.SetActive(true);
                body.text = "";
                if (illustratedPage != null) illustratedPage.gameObject.SetActive(false);
                ShowLesson(Lessons[Page - 1]);
            }
            else
            {
                body.text = Loc.Get("how." + (Page == 0 ? 1 : Page + 1 - Lessons.Length));
                var paragraphs = Page == 0 ? body.text.Split(new[] { "\n\n" }, System.StringSplitOptions.None) : null;
                bool illustrated = illustratedPage != null && paragraphs != null && paragraphs.Length == illustratedParagraphs.Length;
                if (illustratedPage != null) illustratedPage.gameObject.SetActive(illustrated);
                body.gameObject.SetActive(!illustrated);
                if (illustrated)
                    for (int i = 0; i < paragraphs.Length; i++) illustratedParagraphs[i].text = paragraphs[i];
            }
            counter.text = Loc.Format("how.page", Page + 1, Pages);
            prev.Interactable = Page > 0;
            next.Interactable = Page < Pages - 1;
        }

        void ShowLesson(string id)
        {
            if (_lesson == null)
            {
                var center = Vector2.one * .5f;
                _lesson = UiKit.Rect(body.transform, "Touch lesson");
                _lesson.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                UiKit.Place(_lesson, center, center, Vector2.zero, new Vector2(742, 270));
                _practice = GuidePractice.Build(_lesson);
                UiKit.Place(_practice.Strip, center, center, Vector2.up * 39, new Vector2(742, 192));
                _caption = UiKit.Label(_lesson, "Instructions", "", 22, new Color32(250, 238, 220, 255));
                UiKit.Place(_caption.rectTransform, center, center, Vector2.down * 96, new Vector2(730, 70));
                _caption.font = Resources.Load<TMP_FontAsset>("Fonts/Alegreya SDF");
                _caption.lineSpacing = 2;
                _caption.enableAutoSizing = true;
                _caption.fontSizeMin = 16;
                _caption.fontSizeMax = 22;
            }
            _practice.Show(id, 1, GameRoot.Instance?.Save?.Data?.@char == "boy");
            string description = id switch
            {
                "spirit" or "inverted" => Loc.Get($"realm.{id}.enter.text"),
                SkillIds.Veil or SkillIds.Bolt => Loc.Get($"guide.{id}.1"),
                _ => Loc.Get("how." + id)
            };
            _caption.text = GuidePractice.Highlight(description, id, 1);
            FitLesson();
        }

        void LateUpdate()
        {
            if (_lesson != null && _lesson.gameObject.activeSelf) FitLesson();
        }

        void FitLesson()
        {
            var size = body.rectTransform.rect.size;
            float scale = Mathf.Min(1, size.x / 742, size.y / 270);
            if (scale > 0) _lesson.localScale = Vector3.one * scale;
        }

        public override void Open()
        {
            base.Open();
            ShowPage(0);
        }

        public override bool OnBack() { back.Press(); return true; }
    }
}
