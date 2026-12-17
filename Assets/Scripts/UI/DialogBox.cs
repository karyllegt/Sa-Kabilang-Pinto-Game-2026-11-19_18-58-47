using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace Skp.UI
{
    public enum Speaker { Player, Lola, Clue, Anino, Boss, Skill, SkillGuide, RealmGuide }

    /// <summary>One page of a dialog.</summary>
    public struct DialogLine
    {
        public Speaker Who;
        public string Sub, Name, Text;
        public string SkillAlias;
        public string Illustration;
        public int StepNumber;
        /// <summary>Label of the button on the last line (BEGIN, CONTINUE); NEXT is used before that.</summary>
        public string Button;
        /// <summary>Overrides the speaker portrait (the skill card shows the skill icon).</summary>
        public Sprite Portrait;
        /// <summary>Once the whole line is visible, taps are ignored for this long so a fast tapper cannot skip it.</summary>
        public float HoldSeconds;
        /// <summary>Color of the speaker name (default gold).</summary>
        public Color? NameColor;
    }

    /// <summary>
    /// Controls both portrait dialogue and the chapter intro overlay. Tap the box, Submit or Back
    /// to complete the typewriter line first, then advance.
    /// </summary>
    public class DialogBox : UiScreen, IPointerClickHandler
    {
        public const float Height = 196f;
        public const float CharSeconds = 0.022f;

        [SerializeField, FormerlySerializedAs("portrait")] Image standardPortrait;
        [SerializeField, FormerlySerializedAs("sub")] TextMeshProUGUI standardSub;
        [SerializeField, FormerlySerializedAs("speaker")] TextMeshProUGUI standardSpeaker;
        [SerializeField, FormerlySerializedAs("body")] TextMeshProUGUI standardBody;
        [SerializeField, FormerlySerializedAs("next")] PixelButton standardNext;
        [SerializeField, FormerlySerializedAs("box")] RectTransform standardBox;
        internal GameObject coveredCard;
        internal Color? standardSpeakerInk;
        internal Sprite lolaPortraitOverride;

        public Image portrait => _showChapterIntro ? _chapterIntro.Portrait : _showSkillBanner ? _skillBanner.Icon :
            _showLetter ? _letter.Portrait : standardPortrait;
        public TextMeshProUGUI sub => _showChapterIntro ? _chapterIntro.Act : _showSkillBanner ? _skillBanner.Status :
            _showLetter ? _letter.Location : standardSub;
        public TextMeshProUGUI speaker => _showChapterIntro ? _chapterIntro.Title : _showSkillBanner ? _skillBanner.Title :
            _showLetter ? _letter.Title : standardSpeaker;
        public TextMeshProUGUI body => _showChapterIntro ? _chapterIntro.Story : _showSkillBanner ? _skillBanner.Description :
            _showLetter ? _letter.Clue : standardBody;
        public PixelButton next => _showChapterIntro ? _chapterIntro.Begin : _showSkillBanner ? _skillBanner.Continue :
            _showLetter ? _letter.Next : standardNext;
        public RectTransform box => _showChapterIntro ? _chapterIntro.Frame : _showSkillBanner ? _skillBanner.Frame :
            _showLetter ? _letter.Frame : standardBox;

        public bool IsTyping { get; private set; }
        public int LineIndex { get; private set; }
        public int LineCount => _lines.Count;
        public DialogLine CurrentLine => _lines.Count > 0 ? _lines[LineIndex] : default;

        readonly List<DialogLine> _lines = new List<DialogLine>();
        Action _done;
        float _typeT, _completedAt;
        bool _wired;
        bool _isPlayerBoy;
        bool _showChapterIntro;
        bool _showSkillBanner;
        bool _showLetter;
        ChapterIntroOverlay _chapterIntro;
        SkillBanner _skillBanner;
        GameplayUiSkin _letterSkin;
        LetterOverlay _letter;

        /// <summary>Raised when the last line is dismissed (after the completion callback).</summary>
        public event Action Finished;
        /// <summary>Raised when a line starts showing (its index).</summary>
        public event Action<int> LineShown;

        public static DialogBox Build(Transform parent)
        {
            var th = UiKit.Theme;
            var root = UiKit.Rect(parent, "DialogBox");
            UiKit.Stretch(root);
            var d = root.gameObject.AddComponent<DialogBox>();

            var frame = UiKit.Box(root, "Box");
            d.standardBox = frame.rectTransform;
            d.box.anchorMin = new Vector2(0, 0);
            d.box.anchorMax = new Vector2(1, 0);
            d.box.pivot = new Vector2(0.5f, 0);
            d.box.offsetMin = new Vector2(12, 10);
            d.box.offsetMax = new Vector2(-12, 10 + Height);
            frame.raycastTarget = true;

            var row = UiKit.HStack(frame.transform, "Row", 18, UiKit.Pad(18, 16), TextAnchor.UpperLeft);
            UiKit.Stretch((RectTransform)row.transform);
            row.childForceExpandHeight = false;

            var left = UiKit.VStack(row.transform, "Left", 8, null, TextAnchor.UpperCenter);
            UiKit.Size(left, 112, -1, 0);
            var pf = UiKit.Box(left.transform, "PortraitFrame", th.buttonBoxScale);
            UiKit.Size(pf, 112, 104);
            d.standardPortrait = UiKit.Picture(pf.transform, "Portrait", th.portraitLola, new Vector2(88, 88));
            UiKit.Stretch(d.portrait.rectTransform, 8, 8, 8, 8);
            d.portrait.preserveAspect = true;
            d.standardNext = UiKit.Button(left.transform, "Next", Loc.Get("common.next"), new Vector2(112, UiKit.MinTarget), th.smallSize);

            var col = UiKit.VStack(row.transform, "Text", 6, null, TextAnchor.UpperLeft);
            UiKit.Size(col, -1, -1, 1, 1);
            d.standardSub = UiKit.Text(col.transform, "Sub", "THE LANTERN PATH", th.tinySize, th.teal, TextAlignmentOptions.Left);
            d.standardSpeaker = UiKit.Text(col.transform, "Speaker", "LOLA", th.headingSize - 4, th.gold, TextAlignmentOptions.Left);
            d.standardBody = UiKit.Text(col.transform, "Body", "", th.bodySize, th.text, TextAlignmentOptions.TopLeft);
            UiKit.Size(d.body, -1, -1, 1, 1);

            d.firstSelected = d.next;
            root.gameObject.SetActive(false);
            return d;
        }

        public override void Open()
        {
            if (coveredCard != null) coveredCard.SetActive(false);
            base.Open();
        }

        public override void Close()
        {
            base.Close();
            if (_showChapterIntro || _showSkillBanner || _showLetter) SelectLayout(false, null);
            if (coveredCard != null) coveredCard.SetActive(true);
        }

        void Wire()
        {
            if (_wired || standardNext == null) return;
            _wired = true;
            standardNext.Clicked += Advance;
        }

        internal void UseLetterSkin(GameplayUiSkin skin) => _letterSkin = skin;

        void SelectLayout(bool chapterIntro, Speaker? who)
        {
            bool skillBanner = !chapterIntro && (who == Speaker.Skill || who == Speaker.SkillGuide || who == Speaker.RealmGuide);
            bool letter = !chapterIntro && who == Speaker.Clue && _letterSkin != null;
            if (chapterIntro && _chapterIntro == null)
            {
                _chapterIntro = ChapterIntroOverlay.Build(transform);
                _chapterIntro.Begin.Clicked += Advance;
            }
            if (skillBanner && _skillBanner == null)
            {
                _skillBanner = new SkillBanner(transform);
                _skillBanner.Continue.Clicked += Advance;
            }
            if (letter && _letter == null)
            {
                _letter = _letterSkin.CreateLetter(transform);
                _letter.Next.Clicked += Advance;
            }

            _showChapterIntro = chapterIntro;
            _showSkillBanner = skillBanner;
            _showLetter = letter;
            standardBox.gameObject.SetActive(!chapterIntro && !skillBanner && !letter);
            if (_chapterIntro != null) _chapterIntro.Frame.gameObject.SetActive(chapterIntro);
            if (_skillBanner != null) _skillBanner.SetActive(skillBanner);
            _letter?.SetActive(letter);
            var oldSelection = firstSelected;
            firstSelected = next;
            if (IsOpen && firstSelected != oldSelection) SelectDefault();
        }

        /// <summary>Shows the lines; <paramref name="done"/> runs when the last one is dismissed.</summary>
        public void Show(IList<DialogLine> lines, Action done, bool playerIsBoy = false)
            => Present(lines, done, playerIsBoy, false);

        public void ShowChapterIntro(DialogLine line, Action done, bool playerIsBoy)
            => Present(new[] { line }, done, playerIsBoy, true);

        void Present(IList<DialogLine> lines, Action done, bool playerIsBoy, bool chapterIntro)
        {
            Wire();
            _lines.Clear();
            _lines.AddRange(lines);
            _done = done;
            _isPlayerBoy = playerIsBoy;
            LineIndex = 0;
            SelectLayout(chapterIntro, CurrentLine.Who);
            Open();
            Paint();
        }

        void Paint()
        {
            var l = _lines[LineIndex];
            var th = UiKit.Theme;
            sub.text = l.Sub ?? "";
            if (_showLetter)
            {
                _letter.SetClue(l.Name, l.Text);
                _letter.BeginOpening();
            }
            else
            {
                portrait.sprite = l.Portrait != null ? l.Portrait : PortraitFor(l.Who, th);
                if (_showSkillBanner) _skillBanner.Show(l, _isPlayerBoy);
                else
                {
                    speaker.text = l.Name ?? "";
                    speaker.color = l.NameColor ?? (_showChapterIntro ? ChapterIntroOverlay.TitleInk : standardSpeakerInk ?? th.gold);
                }
                body.text = _showSkillBanner ? GuidePractice.Highlight(l.Text, l.Illustration, l.StepNumber) : l.Text ?? "";
            }
            body.maxVisibleCharacters = 0;
            next.Text = LineIndex < _lines.Count - 1 ? Loc.Get("common.next") : (string.IsNullOrEmpty(l.Button) ? Loc.Get("common.close") : l.Button);
            _typeT = 0;
            IsTyping = true;
            // A guide step is immediately readable. One press always advances one step.
            if (_showSkillBanner) CompleteLine();
            LineShown?.Invoke(LineIndex);
        }

        Sprite PortraitFor(Speaker who, UiTheme th)
        {
            switch (who)
            {
                case Speaker.Player: return _isPlayerBoy ? th.portraitBoy : th.portraitGirl;
                case Speaker.Lola: return lolaPortraitOverride != null ? lolaPortraitOverride : th.portraitLola;
                case Speaker.Clue: return th.portraitClue;
                case Speaker.Anino: return th.portraitAnino;
                case Speaker.Boss: return th.portraitBoss;
                default: return th.portraitLola;
            }
        }

        void Update()
        {
            if (_showSkillBanner) _skillBanner.Fit();
            if (!IsTyping) return;
            if (_showLetter)
            {
                if (_letter.StepOpening(Time.unscaledDeltaTime)) CompleteLine();
                return;
            }
            _typeT += Time.unscaledDeltaTime;
            int n = Mathf.FloorToInt(_typeT / CharSeconds);
            int len = body.text.Length;
            if (n >= len) CompleteLine();
            else body.maxVisibleCharacters = n;
        }

        /// <summary>Shows the whole current line at once.</summary>
        public void CompleteLine()
        {
            if (IsTyping) _completedAt = Time.unscaledTime;
            IsTyping = false;
            if (_showLetter) _letter.FinishOpening();
            if (body != null) body.maxVisibleCharacters = 99999;
        }

        /// <summary>Tap, Submit or Back: finish the typewriter first, then go to the next line or close.</summary>
        public void Advance()
        {
            if (!IsOpen || UiGate.Blocked) return;
            if (IsTyping) { CompleteLine(); return; }
            if (_lines.Count > 0 && Time.unscaledTime - _completedAt < _lines[LineIndex].HoldSeconds) return; // still holding this line
            if (LineIndex < _lines.Count - 1)
            {
                LineIndex++;
                SelectLayout(_showChapterIntro, CurrentLine.Who);
                Paint();
                return;
            }
            var done = _done;
            _done = null;
            Close();
            done?.Invoke();
            Finished?.Invoke();
        }

        public override bool OnBack() { Advance(); return true; }

        public void OnPointerClick(PointerEventData e) => Advance();
    }
}
