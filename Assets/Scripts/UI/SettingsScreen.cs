using System;
using Skp.Core;
using Skp.Save;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Skp.UI
{
    /// <summary>
    /// Settings shared by the title and pause menus, with a separate editor for touch button placements.
    /// </summary>
    [ExecuteAlways]
    public class SettingsScreen : UiScreen
    {
        const float HudEditorButtonWidth = 164;
        public PixelButton back;
        public PixelButton music, sfx, vibration, shake, flash, contrast, dashButton, touch;
        [SerializeField] PixelButton editHud;
        RectTransform _artPanel, _footer, _footerCaption, _bottomDivider;
        AspectRatioFitter _artFit;
        bool _portrait;
        float _footerExtension;
        public PixelButton EditHud => editHud;
        internal Sprite HudPreviewBackdrop { get; set; }

        SettingsStore _store;
        Action _onBack;
        bool _wired;
        TouchHudEditor _editor;

        public static SettingsScreen Build(Transform parent)
        {
            var th = UiKit.Theme;
            var root = ScreenParts.FullScreen(parent, "SettingsScreen");
            UiKit.Scrim(root).color = new Color(th.shadow.r, th.shadow.g, th.shadow.b, 0.94f); // reads cleanly over gameplay when opened from pause
            var s = root.gameObject.AddComponent<SettingsScreen>();
            s.back = ScreenParts.BackButton(root);
            ScreenParts.Heading(root, Loc.Get("settings.title"));

            var col = ScreenParts.Column(root, 14, 84);
            var cols = UiKit.HStack(col.transform, "Columns", 36, null, TextAnchor.UpperCenter);
            var a = UiKit.VStack(cols.transform, "A", 10);
            var b = UiKit.VStack(cols.transform, "B", 10);
            PixelButton Row(Transform p, string key)
            {
                var r = UiKit.HStack(p, key, 12, null, TextAnchor.MiddleLeft);
                UiKit.Text(r.transform, "Label", Loc.Get(key), th.bodySize, th.text, TextAlignmentOptions.Left, 258);
                return UiKit.Button(r.transform, "Toggle", Loc.Get("common.on"), new Vector2(104, UiKit.MinTarget), th.smallSize);
            }
            s.music = Row(a.transform, "settings.music");
            s.sfx = Row(a.transform, "settings.sfx");
            s.vibration = Row(a.transform, "settings.vibration");
            s.shake = Row(a.transform, "settings.shake");
            s.flash = Row(b.transform, "settings.flash");
            s.contrast = Row(b.transform, "settings.contrast");
            s.dashButton = Row(b.transform, "settings.dashButton");
            s.touch = Row(b.transform, "settings.touch");
            UiKit.Text(col.transform, "Note", Loc.Get("settings.note"), th.tinySize, th.textDim, TextAlignmentOptions.Center, 720);
            s.firstSelected = s.music;
            s.AddHudEditorButton();
            root.gameObject.SetActive(false);
            return s;
        }

        public void Bind(SettingsStore store, Action onBack)
        {
            _store = store;
            _onBack = onBack;
            if (editHud == null) AddHudEditorButton();
            if (!_wired)
            {
                _wired = true;
                back.Clicked += () => _onBack?.Invoke();
                music.Clicked += () => Flip(d => d.music = !d.music);
                sfx.Clicked += () => Flip(d => d.sfx = !d.sfx);
                vibration.Clicked += () => Flip(d => d.vibration = !d.vibration);
                shake.Clicked += () => Flip(d => d.shake = !d.shake);
                flash.Clicked += () => Flip(d => d.reducedFlash = !d.reducedFlash);
                contrast.Clicked += () => Flip(d => d.highContrast = !d.highContrast);
                dashButton.Clicked += () => Flip(d => d.dashButton = !d.dashButton);
                touch.Clicked += () => Flip(d => d.touch = (TouchMode)(((int)d.touch + 1) % 3));
                editHud.Clicked += OpenHudEditor;
            }
            Refresh();
        }

        public override void Open()
        {
            if (editHud == null)
            {
                AddHudEditorButton();
                Refresh();
            }
            base.Open();
            FitHudEditorRow();
        }

        void AddHudEditorButton()
        {
            var panel = transform.Find("Refresh Layout/Panel_9Slice") as RectTransform;
            var skin = GameplayUiSkin.Load();
            RectTransform row;
            if (panel != null)
            {
                _artPanel = panel;
                _artFit = panel.parent.GetComponent<AspectRatioFitter>();
                _bottomDivider = panel.parent.Find("Divider_Bottom") as RectTransform;
                row = UiKit.Rect(panel, "Touch layout");
                row.anchorMin = Vector2.zero;
                row.anchorMax = Vector2.right;
                row.pivot = new Vector2(0.5f, 0);
                row.offsetMin = new Vector2(18, 4);
                row.offsetMax = new Vector2(-18, 60);
            }
            else
            {
                var insetPanel = UiKit.Box(transform.Find("Column"), "Touch layout panel");
                skin?.StyleSettingsPanel(insetPanel);
                UiKit.Size(insetPanel, w: 720, h: 64);
                row = UiKit.Rect(insetPanel.transform, "Touch layout");
                UiKit.Stretch(row, 18, 0, 18, 0);
            }

            var caption = UiKit.Label(row, "Touch layout description", Loc.Get("settings.hudHint"), 19,
                UiKit.Theme.text, TextAlignmentOptions.MidlineLeft);
            skin?.StyleSettingsCopy(caption);
            caption.enableAutoSizing = true;
            caption.fontSizeMin = 15;
            caption.fontSizeMax = 19;
            UiKit.Stretch(caption.rectTransform, 0, 0, HudEditorButtonWidth + 12, 0);

            editHud = UiKit.Button(row, "Edit HUD", Loc.Get("hud.edit.title"),
                new Vector2(HudEditorButtonWidth, UiKit.MinTarget), 20);
            var right = new Vector2(1, 0.5f);
            UiKit.Place((RectTransform)editHud.transform, right, right, Vector2.zero,
                new Vector2(HudEditorButtonWidth, UiKit.MinTarget));
            var art = Resources.Load<CampaignArt>(CampaignArt.ResourcePath)?.ui;
            if (art != null) art.StyleAmberAction(editHud);
            else skin?.StyleSettingsButton(editHud, primary: true);
            _footer = row;
            _footerCaption = caption.rectTransform;
            FitHudEditorRow();
        }

        void OnRectTransformDimensionsChange() => FitHudEditorRow();

        void FitHudEditorRow()
        {
            if (_artPanel == null || _footer == null || editHud == null) return;
            var viewport = ((RectTransform)transform).rect;
            if (viewport.width <= 0 || viewport.height <= 0) return;
            bool portrait = viewport.width < viewport.height;
            if (_portrait != portrait)
            {
                _portrait = portrait;
                if (_artFit != null)
                    _artFit.aspectRatio = portrait ? viewport.width / viewport.height * 1.22f : 16f / 9f;
                foreach (var toggle in new[] { music, sfx, vibration, shake, flash, contrast, dashButton, touch })
                {
                    var rect = (RectTransform)toggle.transform;
                    rect.sizeDelta += new Vector2(portrait ? 6 : -6, 0);
                }
            }
            else if (portrait && _artFit != null)
            {
                _artFit.aspectRatio = viewport.width / viewport.height * 1.22f;
            }

            float panelWidth = _artPanel.rect.width;
            bool stack = portrait || panelWidth < 480;
            float height = stack ? 98 : 56;
            float extension = stack ? 108 : 56;
            var delta = Vector2.down * (extension - _footerExtension);
            _footerExtension = extension;
            _artPanel.offsetMin += delta;
            if (_bottomDivider != null) _bottomDivider.anchoredPosition += delta;
            _footer.offsetMax = new Vector2(-18, height + 4);

            UiKit.Stretch(_footerCaption, 0, stack ? UiKit.MinTarget : 0, stack ? 0 : HudEditorButtonWidth + 12, 0);
            _footerCaption.GetComponent<TextMeshProUGUI>().alignment = stack
                ? TextAlignmentOptions.Midline : TextAlignmentOptions.MidlineLeft;
            var anchor = stack ? new Vector2(0.5f, 0) : new Vector2(1, 0.5f);
            UiKit.Place((RectTransform)editHud.transform, anchor, anchor, Vector2.zero,
                new Vector2(HudEditorButtonWidth, UiKit.MinTarget));
        }

        void OpenHudEditor()
        {
            if (_store == null) return;
            if (_editor == null) _editor = TouchHudEditor.Build(transform.parent);
            Close();
            _editor.Edit(_store, HudPreviewBackdrop, () =>
            {
                Open();
                if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(EditHud.gameObject);
            });
        }

        void Flip(Action<GameSettings> change)
        {
            if (_store == null) return;
            change(_store.Data);
            _store.Save();
            Refresh();
        }

        public void Refresh()
        {
            var d = _store != null ? _store.Data : new GameSettings();
            string On(bool v) => Loc.Get(v ? "common.on" : "common.off");
            music.Text = On(d.music);
            sfx.Text = On(d.sfx);
            vibration.Text = On(d.vibration);
            shake.Text = On(d.shake);
            flash.Text = On(d.reducedFlash);
            contrast.Text = On(d.highContrast);
            dashButton.Text = On(d.dashButton);
            touch.Text = Loc.Get("settings.touch." + d.touch.ToString().ToLowerInvariant());
        }

        public override bool OnBack() { back.Press(); return true; }
    }
}
