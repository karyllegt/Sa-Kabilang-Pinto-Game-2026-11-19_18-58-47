using Skp.Preview;
using Skp.Skills;
using TMPro;
using UnityEngine;
using UnityEngine.Sprites;
using UnityEngine.UI;

namespace Skp.UI
{
    // Applies the supplied art to the existing gameplay UI and leaves its input and layout owners intact.
    public sealed class GameplayUiSkin : ScriptableObject
    {
        const float CapizPlaqueScale = 1.6f;
        internal static readonly Color32 HudInk = new Color32(255, 239, 199, 255);

        [SerializeField] Sprite minimalPanel, pauseWindow, diamond, leaf;
        [SerializeField] Sprite carvedPauseFrame;
        [SerializeField] Sprite pauseSelection, pauseSeparator, pausedText;
        [SerializeField] Sprite introButtonNormal, introButtonSelected, introButtonPressed, introButtonDisabled;
        [SerializeField] Sprite introPortraitBadge, introNext;
        [SerializeField] Sprite letterPaper, letterEnvelope, letterPocket, letterFlap, letterSeal, letterDivider, letterAction;
        [SerializeField] Sprite cooldown;
        [SerializeField] Sprite capizPlaque, capizSkill, capizPause, capizFlameTrack, capizFlameFill;
        [SerializeField] Sprite heartFull, heartEmpty, pauseIcon;
        [SerializeField] Sprite veil, bolt, feathers, dash;
        [SerializeField] TMP_FontAsset font;

        public static GameplayUiSkin Load() => Resources.Load<GameplayUiSkin>("Presentation/GameplayUiSkin");

        internal bool HasLetterArt => letterPaper != null && letterEnvelope != null && letterPocket != null &&
            letterFlap != null && letterSeal != null && letterAction != null;

        internal LetterOverlay CreateLetter(Transform parent) => new LetterOverlay(parent, font, letterPaper,
            letterEnvelope, letterPocket, letterFlap, letterSeal, letterDivider, letterAction, introNext);

        internal void ApplyChapterIntro(Image badge, PixelButton begin, SmoothUiArt art, params TextMeshProUGUI[] copy)
        {
            badge.sprite = introPortraitBadge;
            foreach (var label in copy) UseFont(label);

            if (art != null)
            {
                art.StyleAmberAction(begin);
                return;
            }

            UseSmallMenuButton(begin);
            UiKit.Stretch(begin.label.rectTransform, 18, 4, 38, 4);
            var arrow = UiKit.Picture(begin.transform, "Continue arrow", introNext, new Vector2(21, 21));
            UiKit.Place(arrow.rectTransform, new Vector2(1, 0.5f), Vector2.one * 0.5f,
                new Vector2(-41, 0), new Vector2(21, 21));
        }

        internal void UseSmallMenuButton(PixelButton button, bool primary = false)
        {
            ColorBlock? colors = primary ? new ColorBlock
            {
                normalColor = Color.white,
                selectedColor = new Color32(255, 232, 191, 255),
                pressedColor = Color.white,
                disabledColor = Color.white,
            } : null;
            button.UseSpriteStates(primary ? introButtonSelected : introButtonNormal, introButtonSelected,
                introButtonPressed, introButtonDisabled, colors);
            UseFont(button.label);
            if (primary) button.label.color = Color.white;
        }

        internal void StyleSettingsHeading(TextMeshProUGUI title)
        {
            UseFont(title);
            title.color = Color.white;
            title.fontStyle = FontStyles.Bold;
            title.enableVertexGradient = true;
            var gold = UiKit.Theme.goldBright;
            title.colorGradient = new VertexGradient(HudInk, HudInk, gold, gold);

            if (letterDivider == null) return;
            const float width = 186f;
            var size = new Vector2(width, width * letterDivider.rect.height / letterDivider.rect.width);
            var divider = UiKit.Picture(title.transform, "Woven divider", letterDivider, size);
            UiKit.Place(divider.rectTransform, new Vector2(0.5f, 0), Vector2.one * 0.5f, new Vector2(0, -4), size);
        }

        internal void StyleSettingsPanel(Image image)
        {
            if (minimalPanel != null) Panel(image, minimalPanel);
        }

        internal Sprite SettingsSliderThumb => diamond;

        internal void StyleSettingsCopy(TextMeshProUGUI label)
        {
            UseFont(label);
            label.lineSpacing = 2;
        }

        internal void StyleSettingsButton(PixelButton button, bool primary = false)
        {
            // Keep the full button as the hit area while giving the lettering a taller face.
            var hitArea = button.frame;
            hitArea.color = Color.clear;
            hitArea.transform.Find("BrassInlay")?.gameObject.SetActive(false);
            var face = UiKit.Picture(button.transform, "Settings button face", null, Vector2.zero);
            UiKit.Stretch(face.rectTransform, 0, 5, 0, 5);
            face.transform.SetAsFirstSibling();
            button.frame = face;
            UseSmallMenuButton(button, primary);
            face.preserveAspect = false;
            button.label.enabled = true;
            button.label.color = HudInk;
            button.label.lineSpacing = 2;
            button.label.fontStyle = FontStyles.Bold;
            button.label.enableAutoSizing = true;
            button.label.fontSize = button.label.fontSizeMax = 18;
            button.label.fontSizeMin = 15;
            UiKit.Stretch(button.label.rectTransform, 12, 4, 12, 4);
        }

        internal void ApplyTouchSkillIcon(LanternTouchFace face, LanternMark mark)
        {
            if (mark == LanternMark.Veil) face.UseIcon(veil);
            if (mark == LanternMark.Bolt) face.UseIcon(bolt);
        }

        public void Apply(LevelUi ui)
        {
            var hud = ui.hud;
            ApplyHud(hud);
            UseHudFont(hud.bossName);
            UiKit.Stretch(hud.bossName.rectTransform, 8, 16, 8, 3);
            hud.bossName.alignment = TextAlignmentOptions.Center;
            Panel(ui.toast.box, minimalPanel);
            Panel(ui.dialog.box.GetComponent<Image>(), minimalPanel);
            if (HasLetterArt) ui.dialog.UseLetterSkin(this);
            foreach (var label in ui.dialog.GetComponentsInChildren<TextMeshProUGUI>(true)) UseFont(label);
            UseFont(ui.toast.label);
            Ornament(ui.toast.box.rectTransform, diamond, new Vector2(0.5f, 1f), Vector2.zero, 16);
            ApplyPause(ui.pause);
            ApplyResults(ui);
            if (ui.touch != null) ui.touch.UseActionIcons(veil, bolt);
        }

        void ApplyResults(LevelUi ui)
        {
            var clear = ui.clear;
            StyleResult(clear, 660, 34, clear.next, clear.replay, clear.map);
            ResultText(clear.levelName, 24, HudInk);
            ResultText(clear.clueLabel, 17, UiKit.Theme.goldBright);
            ResultText(clear.clue, 23, HudInk);
            clear.clue.fontStyle = FontStyles.Italic;
            UseFont(clear.skillText);

            foreach (var value in new[] { clear.time, clear.score, clear.fragments })
            {
                var tile = value.transform.parent;
                Panel(tile.GetComponent<Image>(), capizPlaque, CapizPlaqueScale);
                var layout = tile.GetComponent<VerticalLayoutGroup>();
                layout.padding = UiKit.Pad(12, 8);
                layout.spacing = 2;
                ResultText(tile.Find("Label").GetComponent<TextMeshProUGUI>(), 17, UiKit.Theme.goldBright);
                ResultText(value, 27, HudInk);
            }

            StyleResult(ui.gameOver, 540, 30, ui.gameOver.retry, ui.gameOver.map);
            ResultText(ui.gameOver.stats, 22, HudInk);
            StyleResult(ui.ending, 704, 42, ui.ending.menu);
            ResultText(ui.ending.body, 23, HudInk);
            ResultText(ui.ending.stats, 20, UiKit.Theme.goldBright);
        }

        void StyleResult(UiScreen screen, float width, float headingSize, params PixelButton[] buttons)
        {
            var box = (RectTransform)screen.transform.Find("Box");
            Panel(box.GetComponent<Image>(), pauseWindow);
            box.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            var layout = box.GetComponent<VerticalLayoutGroup>();
            layout.padding = UiKit.Pad(30, 27);
            layout.spacing = 8;
            var title = box.Find("Title").GetComponent<TextMeshProUGUI>();
            UiKit.Size(title, width - layout.padding.horizontal);
            ResultText(title, headingSize, UiKit.Theme.goldBright);
            title.fontStyle = FontStyles.Bold;
            foreach (Transform child in box)
                if (child.name == "Carved header trim") child.gameObject.SetActive(false);
            Ornament(box, leaf, new Vector2(0.5f, 1), Vector2.zero, 48);
            Ornament(box, diamond, new Vector2(0.5f, 0), Vector2.zero, 34);

            var scrim = screen.transform.Find("Scrim").GetComponent<Image>();
            scrim.rectTransform.anchorMin = -Vector2.one;
            scrim.rectTransform.anchorMax = 2 * Vector2.one;
            scrim.color = new Color(0.055f, 0.025f, 0.08f, 0.84f);
            foreach (var button in buttons)
            {
                UseSmallMenuButton(button);
                ResultText(button.label, 21, HudInk);
            }
        }

        void ResultText(TextMeshProUGUI label, float size, Color color)
        {
            UseFont(label);
            label.fontSize = size;
            label.color = color;
        }

        void ApplyHud(HudView hud)
        {
            hud.UseCompactLayout();
            var score = hud.score;
            Backing(score.transform.parent, "Score label ink");
            UseHudFont(score);
            score.fontSize = score.fontSizeMax = 19;
            score.fontSizeMin = 12;
            score.enableAutoSizing = true;
            score.extraPadding = true;
            score.textWrappingMode = TextWrappingModes.NoWrap;
            score.alignment = TextAlignmentOptions.Center;
            UiKit.Size(score, h: 30);
            UseHudFont(hud.objective);
            hud.objective.fontSize = 19;
            Panel(hud.objectiveBox.GetComponent<Image>(), capizPlaque, CapizPlaqueScale);
            hud.UseHeartSprites(heartFull, heartEmpty);

            var bar = hud.flameBar;
            bar.GetComponent<Image>().enabled = false;
            bar.Find("Edge").gameObject.SetActive(false);
            var track = bar.Find("Back").GetComponent<Image>();
            track.sprite = capizFlameTrack;
            track.color = Color.white;
            UiKit.Stretch(track.rectTransform);
            hud.flameFill.sprite = capizFlameFill;
            hud.flameFill.type = Image.Type.Sliced;
            hud.flameFill.pixelsPerUnitMultiplier = 3;
            hud.flameFill.color = Color.white;
            UiKit.Stretch(hud.flameFill.rectTransform, HudView.FlameInset, 2.5f, HudView.FlameInset, 2.5f);

            var pauseColors = new ColorBlock
            {
                normalColor = new Color(0.91f, 0.89f, 0.9f),
                selectedColor = Color.white,
                pressedColor = new Color(0.78f, 0.64f, 0.63f),
                disabledColor = new Color(0.56f, 0.51f, 0.58f),
            };
            hud.pause.UseSpriteStates(capizPause, capizPause, capizPause, capizPause, pauseColors);
            var pauseFrame = hud.pause.frame.rectTransform;
            var pauseSymbol = FixedArt(hud.pause.label, pauseIcon, new Vector2(40, 40), pauseFrame);
            // Unity aligns the aspect-fitted sprite toward the frame's top-right pivot.
            var spriteSize = capizPause.rect.size;
            var frameSize = pauseFrame.rect.size;
            float scale = Mathf.Min(frameSize.x / spriteSize.x, frameSize.y / spriteSize.y);
            pauseSymbol.anchoredPosition = Vector2.Scale(
                frameSize - spriteSize * scale, pauseFrame.pivot - Vector2.one * 0.5f);
            foreach (var chip in hud.chips)
            {
                var icon = chip.skillId switch
                {
                    SkillIds.Veil => veil, SkillIds.Bolt => bolt,
                    SkillIds.Glide or SkillIds.DoubleJump => feathers, SkillIds.Swift => dash,
                    _ => UiKit.SkillArt?.Get(chip.skillId)?.icon
                };
                chip.UseFrame(capizSkill, icon, cooldown);
            }
        }

        void UseHudFont(TextMeshProUGUI label)
        {
            // The font's default material has no outline. Setting outlineWidth
            // would restore TMP's cached material instance from the old font.
            if (font != null)
            {
                label.font = font;
                label.fontSharedMaterial = font.material;
            }
            label.fontStyle = FontStyles.Normal;
            label.color = HudInk;
            label.lineSpacing = 2;
        }

        void Backing(Transform parent, string oldName)
        {
            var panel = parent.Find(oldName)?.GetComponent<Image>();
            if (panel == null)
            {
                panel = UiKit.Fill(parent, oldName, Color.white);
                panel.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                panel.transform.SetAsFirstSibling();
            }
            Panel(panel, capizPlaque, CapizPlaqueScale);
            UiKit.Stretch(panel.rectTransform);
        }

        void ApplyPause(PauseScreen pause)
        {
            const float rowWidth = 344f;
            const int spacing = 8;
            var colors = new ColorBlock
            {
                normalColor = Color.clear,
                selectedColor = Color.white,
                pressedColor = new Color(0.82f, 0.73f, 0.68f),
                disabledColor = Color.clear,
            };

            var box = (RectTransform)pause.transform.Find("Box");
            StylePausePanel(box.GetComponent<Image>());
            box.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 420f);
            box.anchoredPosition = new Vector2(0, -10);
            var layout = box.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(32, 32, 30, 24);
            layout.spacing = spacing;

            var scrim = pause.transform.Find("Scrim").GetComponent<Image>();
            scrim.rectTransform.anchorMin = -Vector2.one;
            scrim.rectTransform.anchorMax = 2 * Vector2.one;
            scrim.color = new Color(0.07f, 0.025f, 0.09f, 0.72f);

            var title = box.Find("Title").GetComponent<TextMeshProUGUI>();
            UiKit.Size(title, rowWidth, 44);
            FixedArt(title, pausedText, new Vector2(166, 35));
            AddPauseRule(title.transform);
            foreach (Transform child in box)
                if (child.name == "Carved header trim") child.gameObject.SetActive(false);

            foreach (var button in new[] { pause.resume, pause.settings, pause.toLantern, pause.restart, pause.quit })
            {
                UiKit.Size(button, rowWidth, UiKit.MinTarget);
                var contents = button.gameObject.AddComponent<CanvasGroup>();
                button.UseSpriteStates(pauseSelection, pauseSelection, pauseSelection, pauseSelection, colors, contents);
                button.frame.preserveAspect = false;

                var label = button.label;
                UseFont(label);
                label.color = HudInk;
                label.fontSize = label.fontSizeMax = 24;
                label.fontSizeMin = 18;
                label.enableAutoSizing = true;
                label.characterSpacing = 2;
                label.alignment = TextAlignmentOptions.Midline;
                UiKit.Stretch(label.rectTransform, 42, 0, 42, 0);
                if (button != pause.quit) AddPauseRule(button.transform);
            }

            void AddPauseRule(Transform parent)
            {
                var size = new Vector2(260, 7);
                var rule = UiKit.Picture(parent, "Menu separator", pauseSeparator, size);
                UiKit.Place(rule.rectTransform, new Vector2(0.5f, 0), Vector2.one * 0.5f,
                    new Vector2(0, -spacing * 0.5f), size);
            }
        }

        void StylePausePanel(Image panel)
        {
            Panel(panel, pauseWindow);
            if (carvedPauseFrame == null || pauseWindow == null) return;

            // Sample the existing plum gradient from inside the gold trim.
            panel.color = Color.clear;
            var backdrop = UiKit.Rect(panel.transform, "Plum backdrop").gameObject.AddComponent<RawImage>();
            backdrop.raycastTarget = false;
            backdrop.texture = pauseWindow.texture;
            var inner = DataUtility.GetInnerUV(pauseWindow);
            var outer = DataUtility.GetOuterUV(pauseWindow);
            const float trimPixels = 19f;
            float trim = (outer.w - outer.y) * trimPixels / pauseWindow.rect.height;
            backdrop.uvRect = Rect.MinMaxRect(inner.x, outer.y + trim, inner.z, outer.w - trim);
            backdrop.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            backdrop.transform.SetAsFirstSibling();
            UiKit.Stretch(backdrop.rectTransform, 2, 2, 2, 2);

            var frame = UiKit.Picture(panel.transform, "Carved hardwood frame", carvedPauseFrame, Vector2.zero);
            frame.GetComponent<LayoutElement>().ignoreLayout = true;
            frame.preserveAspect = false;
            frame.transform.SetSiblingIndex(1);
            // Compensate for the transparent padding so the rails align with the panel edges.
            UiKit.Stretch(frame.rectTransform, -31, -36, -31, -34);
        }

        static void Panel(Image image, Sprite sprite, float pixelsPerUnit = 2)
        {
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = pixelsPerUnit;
            image.color = Color.white;
            var inlay = image.transform.Find("BrassInlay");
            if (inlay != null) inlay.gameObject.SetActive(false);
        }

        void UseFont(TextMeshProUGUI label)
        {
            if (font == null || label.font == font) return;
            label.font = font;
            label.fontSharedMaterial = font.material;
            label.lineSpacing = 2;
        }

        static void Ornament(RectTransform parent, Sprite sprite, Vector2 anchor, Vector2 offset, float width)
        {
            var image = UiKit.Picture(parent, sprite.name, sprite, Vector2.one * width);
            image.GetComponent<LayoutElement>().ignoreLayout = true;
            UiKit.Place(image.rectTransform, anchor, Vector2.one * 0.5f, offset, Vector2.one * width);
        }

        static RectTransform FixedArt(TextMeshProUGUI label, Sprite sprite, Vector2 size, Transform artParent = null)
        {
            label.enabled = false;
            var image = UiKit.Picture(artParent != null ? artParent : label.transform, sprite.name, sprite, size);
            return UiKit.Place(image.rectTransform, Vector2.one * 0.5f, Vector2.one * 0.5f, Vector2.zero, size);
        }
    }
}
