using Skp.Skills;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Skp.UI
{
    // Applies the supplied art to the existing gameplay UI and leaves its input and layout owners intact.
    public sealed class GameplayUiSkin : ScriptableObject
    {
        const float CapizPlaqueScale = 1.6f;
        internal static readonly Color32 HudInk = new Color32(255, 239, 199, 255);

        [SerializeField] Sprite minimalPanel, pauseWindow, diamond, leaf, starLeft, starRight;
        [SerializeField] Sprite buttonNormal, buttonSelected, buttonPressed, buttonDisabled;
        [SerializeField] Sprite introButtonNormal, introButtonSelected, introButtonPressed, introButtonDisabled;
        [SerializeField] Sprite introPortraitBadge, introNext;
        [SerializeField] Sprite letterPaper, letterEnvelope, letterPocket, letterFlap, letterSeal, letterDivider, letterAction;
        [SerializeField] Sprite controlNormal, controlPressed, controlDisabled, cooldown;
        [SerializeField] Sprite capizPlaque, capizSkill, capizPause, capizFlameTrack, capizFlameFill;
        [SerializeField] Sprite heartFull, heartEmpty, pauseIcon;
        [SerializeField] Sprite veil, bolt, feathers, dash;
        [SerializeField] Sprite pausedText, resumeText, settingsText, lanternText, restartText, quitText;
        [SerializeField] TMP_FontAsset font;

        public static GameplayUiSkin Load() => Resources.Load<GameplayUiSkin>("Presentation/GameplayUiSkin");

        internal bool HasLetterArt => letterPaper != null && letterEnvelope != null && letterPocket != null &&
            letterFlap != null && letterSeal != null && letterAction != null;

        internal LetterOverlay CreateLetter(Transform parent) => new LetterOverlay(parent, font, letterPaper,
            letterEnvelope, letterPocket, letterFlap, letterSeal, letterDivider, letterAction, introNext);

        internal void ApplyChapterIntro(Image badge, PixelButton begin, params TextMeshProUGUI[] copy)
        {
            badge.sprite = introPortraitBadge;
            begin.UseSpriteStates(introButtonNormal, introButtonSelected, introButtonPressed, introButtonDisabled);
            UseFont(begin.label);
            foreach (var label in copy) UseFont(label);

            UiKit.Stretch(begin.label.rectTransform, 18, 4, 38, 4);
            var arrow = UiKit.Picture(begin.transform, "Continue arrow", introNext, new Vector2(21, 21));
            UiKit.Place(arrow.rectTransform, new Vector2(1, 0.5f), Vector2.one * 0.5f,
                new Vector2(-41, 0), new Vector2(21, 21));
        }

        public void Apply(LevelUi ui)
        {
            var hud = ui.hud;
            ApplyHud(hud);
            Panel(ui.toast.box, minimalPanel);
            Panel(ui.dialog.box.GetComponent<Image>(), minimalPanel);
            if (HasLetterArt) ui.dialog.UseLetterSkin(this);
            foreach (var label in ui.dialog.GetComponentsInChildren<TextMeshProUGUI>(true)) UseFont(label);
            UseFont(ui.toast.label);
            Ornament(ui.toast.box.rectTransform, diamond, new Vector2(0.5f, 1f), Vector2.zero, 16);
            ApplyPause(ui.pause);
            ApplyResults(ui);
            if (ui.touch != null)
            {
                foreach (var slot in ui.touch.slots)
                    if (slot.rect != null && slot.rect.TryGetComponent<LanternTouchFace>(out var face))
                        face.UseSprites(controlNormal, controlPressed, controlDisabled,
                            slot.rect.name == "Dash" ? dash : slot.rect.name == "Veil" ? veil :
                            slot.rect.name == "Bolt" ? bolt : null);
            }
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
                button.UseSpriteStates(introButtonNormal, introButtonSelected, introButtonPressed, introButtonDisabled);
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
            var left = hud.levelName.transform.parent;
            var right = hud.levelLabel.transform.parent;
            Backing(left, "Level label ink");
            Backing(right, "Score label ink");
            HudLabel(hud.levelName, 23, 34, TextAlignmentOptions.MidlineLeft);
            HudLabel(hud.dimension, 15, 24, TextAlignmentOptions.MidlineLeft);
            HudLabel(hud.levelLabel, 19, 27, TextAlignmentOptions.MidlineRight);
            HudLabel(hud.livesScore, 19, 27, TextAlignmentOptions.MidlineRight);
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

        void HudLabel(TextMeshProUGUI label, float size, float height, TextAlignmentOptions alignment)
        {
            UseHudFont(label);
            label.fontSize = label.fontSizeMax = size;
            label.fontSizeMin = 12;
            label.enableAutoSizing = false;
            label.extraPadding = true;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            label.alignment = alignment;
            var layout = UiKit.Size(label, h: height);
            layout.minWidth = layout.preferredWidth = -1;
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
            var box = (RectTransform)pause.transform.Find("Box");
            Panel(box.GetComponent<Image>(), pauseWindow);
            box.sizeDelta = new Vector2(420, box.sizeDelta.y);
            box.anchoredPosition = new Vector2(0, -10);
            var layout = box.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(32, 32, 30, 24);
            layout.spacing = 4;
            var scrim = pause.transform.Find("Scrim").GetComponent<Image>();
            scrim.rectTransform.anchorMin = -Vector2.one;
            scrim.rectTransform.anchorMax = 2 * Vector2.one;
            scrim.color = new Color(0.07f, 0.025f, 0.09f, 0.72f);

            var title = box.Find("Title").GetComponent<TextMeshProUGUI>();
            UiKit.Size(title, 220, 44);
            FixedArt(title, pausedText, new Vector2(166, 35));
            foreach (Transform child in box)
                if (child.name == "Carved header trim") child.gameObject.SetActive(false);
            Ornament(box, leaf, new Vector2(0.5f, 1), Vector2.zero, 55);
            Ornament(box, diamond, new Vector2(0.5f, 0), Vector2.zero, 42);
            Ornament(box, starLeft, new Vector2(0.5f, 1), new Vector2(-118, -52), 37);
            Ornament(box, starRight, new Vector2(0.5f, 1), new Vector2(118, -52), 37);

            foreach (var (button, lettering) in new[]
            {
                (pause.resume, resumeText), (pause.settings, settingsText), (pause.toLantern, lanternText),
                (pause.restart, restartText), (pause.quit, quitText)
            })
            {
                UiKit.Size(button, 344, UiKit.MinTarget);
                button.UseSpriteStates(buttonNormal, buttonSelected, buttonPressed, buttonDisabled);
                FixedArt(button.label, lettering, new Vector2(194, 24));
            }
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
