using System;
using System.Collections.Generic;
using System.IO;
using Skp.Core;
using Skp.Preview;
using Skp.Save;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Skp.UI
{
    /// <summary>Edits a draft of the mobile action layout from Settings.</summary>
    [ExecuteAlways]
    public sealed class TouchHudEditor : UiScreen
    {
        const float SideInset = 20f, TopInset = 86f, BottomInset = 154f;
        static Texture2D _guidePattern;
        readonly Dictionary<TouchHudButton, RectTransform> _buttons = new();
        RectTransform _preview, _pauseMarker, _selectionRing;
        Image _scenery;
        AspectRatioFitter _sceneryFit;
        Sprite _defaultScenery;
        RawImage[] _guideRules;
        TMP_Text _hint, _sizeLabel;
        Slider _size, _opacity;
        TouchHudButton _selected;
        SettingsStore _settings;
        TouchHudLayout _draft;
        bool _leftHanded;
        Action _onClose;

        internal static TouchHudEditor Build(Transform parent)
        {
            var root = ScreenParts.FullScreen(parent, "Touch HUD Editor");
            root.gameObject.SetActive(false);
            var screen = root.gameObject.AddComponent<TouchHudEditor>();
            var theme = UiKit.Theme;
            var skin = GameplayUiSkin.Load();
            var art = Resources.Load<CampaignArt>(CampaignArt.ResourcePath)?.ui;
            if (art?.HudEditorBackdrop != null)
            {
                var backdrop = UiKit.Picture(root, "Editor backdrop", art.HudEditorBackdrop, Vector2.zero);
                UiKit.Stretch(backdrop.rectTransform);
                backdrop.preserveAspect = false;
            }
            var scrim = UiKit.Scrim(root);
            scrim.color = new Color32(21, 10, 29, 229);
            scrim.rectTransform.anchorMin = -Vector2.one;
            scrim.rectTransform.anchorMax = 2f * Vector2.one;

            var back = ScreenParts.BackButton(root);
            back.frame.canvasRenderer.cullTransparentMesh = false;
            art?.StyleBack(back);
            back.Clicked += screen.Finish;

            ScreenParts.SettingsHeading(root, "hud.edit.title", skin);
            var heading = (RectTransform)root.Find("Settings heading");
            heading.anchoredPosition = new Vector2(0, -1);
            var title = heading.GetComponent<TMP_Text>();
            title.fontSize = 30;
            title.fontStyle = FontStyles.Normal;
            title.characterSpacing = 5;
            var hint = UiKit.Label(root, "Hint", Loc.Get("hud.edit.help"), 18f, theme.text, TextAlignmentOptions.Center);
            skin?.StyleSettingsCopy(hint);
            screen._hint = hint;
            var hintRect = hint.rectTransform;
            hintRect.anchorMin = Vector2.up;
            hintRect.anchorMax = Vector2.one;
            hintRect.offsetMin = new Vector2(SideInset, -81f);
            hintRect.offsetMax = new Vector2(-SideInset, -54f);
            var toolbar = UiKit.HStack(root, "Toolbar", 8f, align: TextAnchor.MiddleCenter);
            var bottom = new Vector2(0.5f, 0);
            UiKit.Place((RectTransform)toolbar.transform, bottom, bottom, new Vector2(0, 10), new Vector2(361, UiKit.MinTarget));
            PixelButton Tool(string name, string key, Action click, bool primary = false)
            {
                var button = UiKit.Button(toolbar.transform, name, Loc.Get(key),
                    new Vector2(primary ? 128 : 98, UiKit.MinTarget), 20);
                if (primary)
                {
                    var save = TouchControls.HudSprite("Save");
                    button.UseSpriteStates(save, save, save, save, new ColorBlock
                    {
                        normalColor = Color.white, selectedColor = Color.white,
                        pressedColor = new Color(0.8f, 0.72f, 0.7f), disabledColor = Color.gray,
                    });
                    button.label.gameObject.SetActive(false);
                }
                else StyleTextAction(button, art, skin, theme);
                if (!primary)
                {
                    var divider = UiKit.Fill(button.transform, "Divider", new Color32(195, 137, 69, 180));
                    var edge = new Vector2(1f, 0.5f);
                    UiKit.Place(divider.rectTransform, edge, edge, new Vector2(4, 0), new Vector2(1, 21));
                }
                button.Clicked += click;
                return button;
            }
            Tool("Reset", "hud.edit.reset", screen.ResetLayout);
            Tool("Cancel", "hud.edit.cancel", screen.Finish);
            screen.firstSelected = Tool("Save", "hud.edit.save", screen.SaveLayout, primary: true);
            screen.BuildAppearanceControls(root, skin);
            screen.BuildPreview(root, skin, art?.HudEditorBackdrop);
            return screen;
        }

        static void StyleTextAction(PixelButton button, SmoothUiArt art, GameplayUiSkin skin, UiTheme theme)
        {
            button.frame.color = Color.clear;
            button.frame.transform.Find("BrassInlay")?.gameObject.SetActive(false);
            button.UseLanternFace(theme);
            button.highlight = null;
            if (art != null) art.StyleMapActionLabel(button.label);
            else skin?.StyleSettingsCopy(button.label);

            button.button.targetGraphic = button.label;
            button.button.transition = Selectable.Transition.ColorTint;
            var colors = ColorBlock.defaultColorBlock;
            colors.highlightedColor = Color.white;
            colors.selectedColor = new Color32(255, 213, 147, 255);
            colors.pressedColor = new Color32(214, 172, 128, 255);
            button.button.colors = colors;
        }

        void BuildPreview(Transform root, GameplayUiSkin skin, Sprite backdrop)
        {
            _defaultScenery = backdrop;
            var frame = UiKit.Box(root, "Gameplay preview");
            UiKit.Stretch(frame.rectTransform, SideInset - 5, BottomInset - 5, SideInset - 5, TopInset - 5);
            skin?.StyleSettingsPanel(frame);
            frame.raycastTarget = false;
            var crop = UiKit.Rect(frame.transform, "Scenery window");
            UiKit.Stretch(crop, 2, 2, 2, 2);
            crop.gameObject.AddComponent<RectMask2D>();
            _scenery = UiKit.Picture(crop, "Level scenery", null, Vector2.zero);
            _scenery.preserveAspect = false;
            _scenery.color = new Color32(201, 181, 209, 255);
            _sceneryFit = _scenery.gameObject.AddComponent<AspectRatioFitter>();
            _sceneryFit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;

            _preview = UiKit.Rect(root, "Safe Area Preview");
            BuildSafeAreaGuide();

            _selectionRing = UiKit.Rect(_preview, "Selected button outline");
            var ring = new TouchControlShape(_selectionRing);
            ring.Paint(new Color32(255, 213, 125, 100), Color.clear);
            _selectionRing.GetComponent<Image>().raycastTarget = false;

            _pauseMarker = UiKit.Picture(_preview, "Pause", TouchControls.HudSprite("Pause"), Vector2.zero).rectTransform;
            HudView.PlacePauseButton(_pauseMarker);
            foreach (TouchHudButton action in Enum.GetValues(typeof(TouchHudButton)))
            {
                var name = action.ToString();
                var preview = UiKit.Rect(_preview, name);
                TouchControls.CreateActionFace(preview, action);
                preview.gameObject.AddComponent<TouchHudDrag>().Bind(this, action, preview);
                _buttons.Add(action, preview);
            }
        }

        void BuildSafeAreaGuide()
        {
            if (_guidePattern == null)
            {
                _guidePattern = new Texture2D(8, 8, TextureFormat.RGBA32, false)
                {
                    name = "Safe area dash",
                    hideFlags = HideFlags.HideAndDontSave,
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Repeat,
                };
                var pixels = new Color32[64];
                for (int y = 0; y < 5; y++)
                for (int x = 0; x < 5; x++)
                    pixels[y * 8 + x] = new Color32(255, 255, 255, 255);
                _guidePattern.SetPixels32(pixels);
                _guidePattern.Apply(false, true);
            }

            var guide = UiKit.Rect(_preview, "Safe area guide");
            UiKit.Stretch(guide);
            _guideRules = new RawImage[4];
            for (int edge = 0; edge < _guideRules.Length; edge++)
            {
                bool horizontal = edge < 2;
                float side = edge % 2;
                var rect = UiKit.Rect(guide, "Dashed edge");
                rect.anchorMin = horizontal ? new Vector2(0, side) : new Vector2(side, 0);
                rect.anchorMax = horizontal ? new Vector2(1, side) : new Vector2(side, 1);
                rect.pivot = horizontal ? new Vector2(0.5f, side) : new Vector2(side, 0.5f);
                rect.anchoredPosition = Vector2.zero;
                rect.sizeDelta = horizontal ? new Vector2(0, 2) : new Vector2(2, 0);
                var rule = rect.gameObject.AddComponent<RawImage>();
                rule.texture = _guidePattern;
                rule.color = new Color32(255, 201, 101, 230);
                rule.raycastTarget = false;
                _guideRules[edge] = rule;
            }
        }

        void BuildAppearanceControls(Transform root, GameplayUiSkin skin)
        {
            var theme = UiKit.Theme;
            var panel = UiKit.Box(root, "Appearance");
            skin?.StyleSettingsPanel(panel);
            panel.raycastTarget = false;
            var controls = panel.rectTransform;
            var bottom = new Vector2(0.5f, 0);
            UiKit.Place(controls, bottom, bottom, new Vector2(0, 71), new Vector2(462, 74));
            var divider = UiKit.Fill(controls, "Divider", new Color32(119, 79, 60, 255));
            var center = Vector2.one * 0.5f;
            UiKit.Place(divider.rectTransform, center, center, Vector2.zero, new Vector2(1, 45));

            (_size, _sizeLabel) = AddSlider("Size", "", 75, 140, 0);
            (_opacity, _) = AddSlider("Opacity", Loc.Get("hud.edit.opacity"), 25, 100, 1);
            _size.onValueChanged.AddListener(_ => UpdateAppearance());
            _opacity.onValueChanged.AddListener(_ => UpdateAppearance());

            (Slider slider, TMP_Text label) AddSlider(string name, string caption, int minimum, int maximum, int column)
            {
                var cell = UiKit.Rect(controls, name);
                cell.anchorMin = new Vector2(column * 0.5f, 0);
                cell.anchorMax = new Vector2((column + 1) * 0.5f, 1);
                cell.offsetMin = new Vector2(19, 0);
                cell.offsetMax = new Vector2(-19, 0);
                var label = UiKit.Label(cell, "Label", caption, 17, theme.text, wrap: false);
                UiKit.Stretch(label.rectTransform, 0, 41, 0, 4);
                skin?.StyleSettingsCopy(label);

                var hitArea = UiKit.Fill(cell, "Slider", Color.clear);
                hitArea.raycastTarget = true;
                UiKit.Stretch(hitArea.rectTransform, 0, 0, 0, 26);
                var range = UiKit.Rect(hitArea.transform, "Range");
                UiKit.Stretch(range, 12, 0, 12, 0);
                var track = UiKit.Fill(range, "Brass track", new Color32(186, 119, 58, 255));
                var trackRect = track.rectTransform;
                trackRect.anchorMin = new Vector2(0, 0.5f);
                trackRect.anchorMax = new Vector2(1, 0.5f);
                trackRect.sizeDelta = new Vector2(0, 8);
                trackRect.anchoredPosition = Vector2.zero;
                var channel = UiKit.Fill(trackRect, "Recess", new Color32(23, 14, 29, 255));
                UiKit.Stretch(channel.rectTransform, 0, 1, 0, 1);
                var fill = UiKit.Fill(channel.transform, "Gold fill", theme.gold);
                UiKit.Stretch(fill.rectTransform, 0, 1, 0, 1);

                var handle = UiKit.Rect(range, "Handle target");
                handle.sizeDelta = new Vector2(24, 0);
                var thumbArt = skin?.SettingsSliderThumb;
                var thumb = thumbArt != null
                    ? UiKit.Picture(handle, "Capiz thumb", thumbArt, Vector2.one * 24)
                    : UiKit.Fill(handle, "Capiz thumb", theme.goldBright);
                var thumbSize = Vector2.one * (thumbArt != null ? 24 : 13);
                UiKit.Place(thumb.rectTransform, center, center, Vector2.zero, thumbSize);
                if (thumbArt == null) thumb.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
                var slider = hitArea.gameObject.AddComponent<Slider>();
                slider.targetGraphic = thumb;
                slider.handleRect = handle;
                slider.fillRect = fill.rectTransform;
                slider.colors = new ColorBlock
                {
                    normalColor = Color.white,
                    highlightedColor = new Color32(255, 238, 192, 255),
                    selectedColor = new Color32(255, 225, 158, 255),
                    pressedColor = new Color32(230, 173, 119, 255),
                    disabledColor = new Color32(150, 127, 137, 255),
                    colorMultiplier = 1f,
                    fadeDuration = 0.12f,
                };
                slider.wholeNumbers = true;
                slider.minValue = minimum;
                slider.maxValue = maximum;
                return (slider, label);
            }
        }

        internal void SelectButton(TouchHudButton action)
        {
            _selected = action;
            var appearance = _draft.Get(action);
            _size.SetValueWithoutNotify(appearance.SizePercent);
            _opacity.SetValueWithoutNotify(appearance.OpacityPercent);
            _sizeLabel.text = Loc.Format("hud.edit.size", action);
            PlaceSelectionRing();
        }

        void UpdateAppearance()
        {
            var appearance = _draft.Get(_selected);
            appearance.sizePercent = Mathf.RoundToInt(_size.value);
            appearance.opacityPercent = Mathf.RoundToInt(_opacity.value);
            _draft.Set(_selected, appearance);
            TouchControls.PlaceAction(_buttons[_selected], _selected, _draft, _leftHanded);
            PlaceSelectionRing();
            SetHint("hud.edit.help");
        }

        internal void Edit(SettingsStore settings, Sprite backdrop, Action onClose)
        {
            _settings = settings;
            _onClose = onClose;
            _draft = settings.Data.obsidianHud;
            _leftHanded = settings.Data.leftHanded;
            _buttons[TouchHudButton.Dash].gameObject.SetActive(settings.Data.dashButton);
            _scenery.sprite = backdrop != null ? backdrop : _defaultScenery;
            _scenery.enabled = _scenery.sprite != null;
            if (_scenery.enabled) _sceneryFit.aspectRatio = _scenery.sprite.rect.width / _scenery.sprite.rect.height;
            SetHint("hud.edit.help");
            Open();
            FitPreview();
            PlacePreviewButtons();
            SelectButton(TouchHudButton.Jump);
        }

        void OnRectTransformDimensionsChange() => FitPreview();

        void FitPreview()
        {
            if (_preview == null) return;
            var safeSize = ((RectTransform)transform).rect.size;
            var available = safeSize - new Vector2(2f * SideInset, TopInset + BottomInset);
            if (available.x <= 0f || available.y <= 0f) return;
            var middle = Vector2.one * 0.5f;
            UiKit.Place(_preview, middle, middle, new Vector2(0f, (BottomInset - TopInset) * 0.5f), safeSize);
            _preview.localScale = Vector3.one * Mathf.Min(available.x / safeSize.x, available.y / safeSize.y);
            if (_guideRules == null) return;
            for (int edge = 0; edge < _guideRules.Length; edge++)
                _guideRules[edge].uvRect = edge < 2
                    ? new Rect(0, 0.25f, safeSize.x / 12, 0)
                    : new Rect(0.25f, 0, 0, safeSize.y / 12);
        }

        void PlacePreviewButtons()
        {
            foreach (var (action, rect) in _buttons)
                TouchControls.PlaceAction(rect, action, _draft, _leftHanded);
        }

        void PlaceSelectionRing()
        {
            var button = _buttons[_selected];
            UiKit.Place(_selectionRing, button.anchorMin, button.pivot, button.anchoredPosition,
                button.sizeDelta + Vector2.one * 8);
        }

        internal void Drag(TouchHudButton action, RectTransform button, Vector2 center)
        {
            var half = button.rect.size * 0.5f;
            var min = _preview.rect.min + half;
            var max = _preview.rect.max - half;
            var position = new Vector2(Mathf.InverseLerp(min.x, max.x, center.x), Mathf.InverseLerp(min.y, max.y, center.y));
            if (_leftHanded) position.x = 1f - position.x;
            _draft.Set(action, position);
            TouchControls.PlaceAction(button, action, _draft, _leftHanded);
            PlaceSelectionRing();
            SetHint("hud.edit.help");
        }

        void ResetLayout()
        {
            _draft = TouchHudLayout.Default;
            PlacePreviewButtons();
            SelectButton(_selected);
            SetHint("hud.edit.help");
        }

        void SaveLayout()
        {
            foreach (var (action, button) in _buttons)
            {
                if (!button.gameObject.activeSelf) continue;
                var bounds = BoundsOf(button);
                foreach (var (otherAction, other) in _buttons)
                {
                    if (otherAction <= action || !other.gameObject.activeSelf) continue;
                    var otherBounds = BoundsOf(other);
                    float radii = (bounds.width + otherBounds.width) * 0.5f;
                    if ((bounds.center - otherBounds.center).sqrMagnitude < radii * radii)
                    {
                        SetHint("hud.edit.overlap");
                        return;
                    }
                }
                if (bounds.Overlaps(BoundsOf(_pauseMarker)))
                {
                    SetHint("hud.edit.overlap");
                    return;
                }
            }
            var previous = _settings.Data.obsidianHud;
            _settings.Data.obsidianHud = _draft;
            try { _settings.Save(); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                _settings.Data.obsidianHud = previous;
                SetHint("hud.edit.saveError");
                return;
            }
            Finish();
        }

        static Rect BoundsOf(RectTransform button) => new Rect((Vector2)button.localPosition + button.rect.min, button.rect.size);

        void SetHint(string key)
        {
            string text = Loc.Get(key);
            if (_hint.text != text) _hint.text = text;
        }

        void Finish()
        {
            Close();
            _onClose?.Invoke();
        }

        public override bool OnBack() { Finish(); return true; }
    }
}
