using Skp.Dimensions;
using Skp.Levels;
using Skp.Player;
using Skp.Skills;
using Skp.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Skp.Preview
{
    [CreateAssetMenu(menuName = "Sa Kabilang Pinto/Smooth UI Art")]
    public sealed class SmoothUiArt : ScriptableObject
    {
        const string HudShadeName = "HUD contrast gradient";
        [SerializeField] UiTheme theme;
        [SerializeField] Material sceneryGrade;
        [SerializeField] SpriteRenderer talaRim, mapLabelBacking;
        [SerializeField] Sprite mapBackdrop, hudFade;
        [SerializeField] LevelPrefabCatalog mapCatalog;
        [Header("Map menu artwork")]
        [SerializeField] Sprite mapPanel, mapDivider, mapMedallion;
        [SerializeField] Sprite mapHeadingMark, mapMenuRule, mapStagePanel;
        [SerializeField] Sprite mapButton, mapEnter;
        [SerializeField] Sprite mapStoryIcon, mapStandardIcon, mapNightmareIcon;
        [SerializeField] Sprite backFace, backText, backArrow;
        [SerializeField] Sprite mapWindow, portraitRing, skillLock;
        [SerializeField] Sprite lolaDialoguePortrait;
        [SerializeField] PlayerAnimSet girl, boy;
        [SerializeField] Sprite[] lolaFrames;
        [SerializeField] LevelArt environment;
        [SerializeField] LevelPrefabCatalog[] levels;
        [SerializeField] Sprite ward, veil, spiritScenery, invertedScenery;

        public void Activate() => UiTheme.Override = theme;
        public void Deactivate()
        {
            if (UiTheme.Override == theme) UiTheme.Override = null;
        }

        public Sprite Scenery(Dim dimension) => dimension == Dim.Spirit ? spiritScenery :
            dimension == Dim.Inverted ? invertedScenery : null;

        public void Apply(Scene scene, int levelIndex, float aspect, bool highContrast = false, bool configureLevelArt = true)
        {
            var original = UiTheme.LoadDefault();
            var roots = scene.GetRootGameObjects();
            foreach (var root in roots)
            {
                foreach (var text in root.GetComponentsInChildren<TextMeshProUGUI>(true)) StyleText(text, original);
                foreach (var image in root.GetComponentsInChildren<Image>(true)) StyleImage(image, original);
                foreach (var chip in root.GetComponentsInChildren<SkillChip>(true))
                {
                    StyleSkill(chip);
                }
                foreach (var button in root.GetComponentsInChildren<PixelButton>(true))
                {
                    if (button.arrow != null)
                    {
                        button.arrow.text = "";
                        button.selectionMark = Mark(button.arrow.transform, LanternMark.Capiz, "Focus capiz",
                            new Vector2(0.5f, 0.5f), Vector2.zero, 23);
                    }
                    button.UseLanternFace(theme);
                    if (button.name == "Back" && button.label != null && backFace != null)
                        StyleBack(button);
                }
            }
            // Finish the shared theme pass before styling named widgets. The level
            // runner and the level canvas can live on different scene roots.
            foreach (var root in roots)
            {
                foreach (var dialog in root.GetComponentsInChildren<DialogBox>(true)) StyleDialog(dialog);
                foreach (var flow in root.GetComponentsInChildren<TitleFlow>(true)) StyleTitle(flow);
                foreach (var settings in root.GetComponentsInChildren<SettingsScreen>(true)) StyleHeading(settings);
                foreach (var runner in root.GetComponentsInChildren<LevelRunner>(true))
                {
                    if (configureLevelArt)
                    {
                        int act = runner.levels[Mathf.Clamp(levelIndex, 0, runner.levels.Length - 1)].spec.act;
                        ApplyLevelArt(runner, act);
                    }
                    StyleHud(runner.ui.hud);
                    StyleTouch(runner.ui.touch);
                    StyleModal(runner.ui.pause);
                    StyleModal(runner.ui.clear);
                    StyleModal(runner.ui.gameOver);
                    StyleModal(runner.ui.ending);
                    runner.ui.UseLanternHud();
                    runner.ui.ApplyGameplaySkin();
                    AddHudShade(runner, highContrast);
                }
                foreach (var camera in root.GetComponentsInChildren<Camera>(true))
                {
                    var pixelCamera = camera.GetComponent<PixelPerfectCamera>();
                    if (pixelCamera != null) pixelCamera.enabled = false;
                }
            }
            foreach (var root in roots)
                foreach (var map in root.GetComponentsInChildren<MapController>(true)) StyleMap(map);
            FitTitle(scene, aspect);
        }

        public void FitTitle(Scene scene, float aspect)
        {
            var camera = Camera.main;
            if (camera == null) return;
            foreach (var root in scene.GetRootGameObjects())
            {
                var backdrop = root.GetComponent<SpriteRenderer>();
                if (backdrop == null || backdrop.sprite != theme.menuBackdrop) continue;
                float artAspect = backdrop.sprite.rect.width / backdrop.sprite.rect.height;
                float height = camera.orthographicSize * 2f * Mathf.Max(1f, aspect / artAspect);
                backdrop.size = new Vector2(height * artAspect, height);
            }
        }

        void StyleTitle(TitleFlow flow)
        {
            StyleHeading(flow.difficulty);
            StyleHeading(flow.howTo);
            StyleHeading(flow.credits);
            foreach (var root in flow.gameObject.scene.GetRootGameObjects())
            {
                if (root.name != "Background" || !root.TryGetComponent(out SpriteRenderer backdrop)) continue;
                backdrop.sprite = theme.menuBackdrop;
                backdrop.drawMode = SpriteDrawMode.Sliced;
                backdrop.color = Color.white;
                Grade(backdrop, 1);
            }
        }

        void StyleHeading(UiScreen screen)
        {
            if (screen == null) return;
            var item = screen.transform.Find("Heading");
            if (item == null || !item.TryGetComponent<TextMeshProUGUI>(out var heading)) return;
            Display(heading, 27);
            heading.color = theme.goldBright;
            if (theme.ornamentalDivider == null) return;
            var size = new Vector2(230, 230 * theme.ornamentalDivider.rect.height / theme.ornamentalDivider.rect.width);
            var divider = UiKit.Picture(screen.transform, "Ornamental divider", theme.ornamentalDivider, size);
            UiKit.Place(divider.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f),
                new Vector2(0, -63), size);
        }

        void StyleMap(MapController map)
        {
            map.background.sprite = mapBackdrop;
            Grade(map.background, 0);
            map.background.drawMode = SpriteDrawMode.Sliced;
            map.background.size = new Vector2(MapModel.MapWidth / 16f, MapModel.MapHeight / 16f);
            map.catalog = mapCatalog;
            map.font = theme.font;
            map.lanternTheme = theme;
            map.lanternLabelBacking = mapLabelBacking;
            map.dialog.coveredCard = map.screen.infoPanel.gameObject;

            var screen = map.screen;
            if (mapPanel != null && screen.actNumber == null)
            {
                map.menuMedallion = mapMedallion;
                map.menuPlaque = mapPanel;
                map.storyIcon = mapStoryIcon;
                map.standardIcon = mapStandardIcon;
                map.nightmareIcon = mapNightmareIcon;
                StyleMapMenu(screen);
                StyleMapTalk(map.dialog);
                if (map.skillsScreen != null) StyleMapSkills(map.skillsScreen);
            }

            map.girlFrames = MapFrames(girl);
            map.boyFrames = MapFrames(boy);
            map.lolaFrames = lolaFrames;
        }

        void StyleMapMenu(MapScreen screen)
        {
            var top = screen.topBar;
            top.GetComponent<HorizontalLayoutGroup>().enabled = false;
            top.offsetMin = new Vector2(22, -76);
            top.offsetMax = new Vector2(-22, -12);
            var shade = UiKit.Picture(screen.transform, "Act title shade", hudFade, Vector2.zero);
            shade.preserveAspect = false;
            shade.rectTransform.anchorMin = new Vector2(-1, 1);
            shade.rectTransform.anchorMax = new Vector2(2, 1);
            shade.rectTransform.offsetMin = new Vector2(0, -196);
            shade.rectTransform.offsetMax = new Vector2(0, 36);
            shade.transform.SetSiblingIndex(top.GetSiblingIndex());

            UiKit.Place((RectTransform)screen.back.transform, Vector2.up, new Vector2(0, 0.5f),
                new Vector2(0, -26), new Vector2(118, UiKit.MinTarget));
            MapUtility(screen.talk, 65, 0, theme.portraitLola, 21);
            screen.difficultyIcon = MapUtility(screen.difficulty, 113, 70, mapNightmareIcon, 17);
            MapUtility(screen.skills, 75, 188, theme.Mark(LanternMark.Capiz), 20);
            screen.skills.Text = Loc.Get("skills.title");

            var actPanel = (RectTransform)screen.act.transform.parent;
            actPanel.GetComponent<Image>().enabled = false;
            actPanel.Find("BrassInlay")?.gameObject.SetActive(false);
            actPanel.pivot = new Vector2(0.5f, 1);
            actPanel.anchorMin = new Vector2(0.14f, 1);
            actPanel.anchorMax = new Vector2(0.86f, 1);
            actPanel.anchoredPosition = Vector2.zero;
            actPanel.sizeDelta = new Vector2(0, 105);
            PlaceMenuArt(actPanel, "Title star", mapHeadingMark, new Vector2(0.5f, 1),
                new Vector2(0, -14), new Vector2(28, 26));
            var actNumberBacking = UiKit.Fill(actPanel, "Act number backing", new Color(0.07f, 0.045f, 0.10f, 0.82f));
            UiKit.Place(actNumberBacking.rectTransform, new Vector2(0.5f, 1), Vector2.one * 0.5f,
                new Vector2(0, -35), new Vector2(82, 22));
            screen.actNumber = UiKit.Label(actPanel, "Act number", "", 16, theme.goldBright, wrap: false);
            UiKit.Place(screen.actNumber.rectTransform, new Vector2(0.5f, 1), Vector2.one * 0.5f,
                new Vector2(0, -35), new Vector2(140, 20));
            MapLabel(screen.actNumber, 16, 16, theme.text, 9);
            UiKit.Stretch(screen.act.rectTransform, 3, 23, 3, 46);
            MapLabel(screen.act, 36, 21, Color.white, 3);
            screen.act.fontStyle = FontStyles.Bold;
            screen.act.enableVertexGradient = true;
            screen.act.colorGradient = new VertexGradient(new Color32(255, 239, 188, 255),
                new Color32(255, 239, 188, 255), new Color32(248, 180, 95, 255), new Color32(248, 180, 95, 255));
            PlaceMenuArt(actPanel, "Main menu divider", mapDivider, new Vector2(0.5f, 0),
                new Vector2(0, 8), new Vector2(266, 23));

            var info = screen.infoPanel;
            UiKit.Place(info, new Vector2(0.5f, 0), new Vector2(0.5f, 0),
                new Vector2(0, 3), new Vector2(612, 70));
            var frame = info.GetComponent<Image>();
            frame.sprite = mapStagePanel;
            frame.type = Image.Type.Simple;
            frame.color = Color.white;
            info.Find("BrassInlay")?.gameObject.SetActive(false);

            var copy = (RectTransform)screen.levelName.transform.parent;
            copy.GetComponent<VerticalLayoutGroup>().enabled = false;
            UiKit.Stretch(copy, 88, 8, 180, 9);
            UiKit.Stretch(screen.levelName.rectTransform, 0, 1, 0, 26);
            UiKit.Stretch(screen.levelSub.rectTransform, 0, 29, 0, 0);
            MapLabel(screen.levelName, 26, 19, theme.text, 0);
            screen.levelName.fontStyle = FontStyles.Bold;
            MapLabel(screen.levelSub, 16, 15, theme.goldBright, 4);
            StyleMapEnter(screen.enter);
        }

        static Image PlaceMenuArt(Transform parent, string name, Sprite art, Vector2 anchor, Vector2 offset, Vector2 size)
        {
            var image = UiKit.Picture(parent, name, art, size);
            UiKit.Place(image.rectTransform, anchor, Vector2.one * 0.5f, offset, size);
            return image;
        }

        void StyleBack(PixelButton button)
        {
            // The root keeps its top-left layout and raycast area. The aspect-fitted art
            // uses a centered pivot so it aligns with the arrow and lettering in every screen.
            button.frame.color = Color.clear;
            button.frame.transform.Find("BrassInlay")?.gameObject.SetActive(false);
            var face = UiKit.Picture(button.transform, "Back face", backFace, Vector2.zero);
            UiKit.Stretch(face.rectTransform);
            face.transform.SetAsFirstSibling();
            button.frame = face;
            button.UseSpriteStates(backFace, backFace, backFace, backFace, new ColorBlock
            {
                normalColor = Color.white,
                selectedColor = new Color32(255, 231, 180, 255),
                pressedColor = new Color32(205, 164, 147, 255),
                disabledColor = new Color32(170, 149, 176, 255)
            });
            button.label.enabled = false;
            PlaceMenuArt(button.transform, "Back arrow", backArrow, Vector2.one * 0.5f,
                new Vector2(-24, 0), new Vector2(24, 24));
            PlaceMenuArt(button.transform, "Back text artwork", backText, Vector2.one * 0.5f,
                new Vector2(10, 0), new Vector2(49, 16));
        }

        Image MapUtility(PixelButton button, float width, float right, Sprite icon, float iconSize)
        {
            UiKit.Place((RectTransform)button.transform, Vector2.one, new Vector2(1, 0.5f),
                new Vector2(-right, -26), new Vector2(width, UiKit.MinTarget));
            var hitArea = button.frame;
            hitArea.color = Color.clear;
            hitArea.transform.Find("BrassInlay")?.gameObject.SetActive(false);
            var rule = PlaceMenuArt(button.transform, "Menu separator", mapMenuRule, new Vector2(0.5f, 0),
                new Vector2(0, 14), new Vector2(width - 7, 2));
            rule.preserveAspect = false;
            button.frame = rule;
            button.UseSpriteStates(mapMenuRule, mapMenuRule, mapMenuRule, mapMenuRule, new ColorBlock
            {
                normalColor = new Color(1, 1, 1, 0.83f),
                selectedColor = Color.white,
                pressedColor = theme.goldBright,
                disabledColor = theme.textDisabled
            });
            rule.preserveAspect = false;
            button.highlight = PlaceMenuArt(button.transform, "Capiz focus", mapDivider, new Vector2(0.5f, 0),
                new Vector2(0, 12), new Vector2(width - 10, 7));
            button.highlight.enabled = false;
            UiKit.Stretch(button.label.rectTransform, 23, 5, 2, 5);
            MapLabel(button.label, 16, 15, theme.text, 0);
            return PlaceMenuArt(button.transform, "Map action icon", icon, new Vector2(0, 0.5f),
                new Vector2(11, 0), Vector2.one * iconSize);
        }

        void StyleMapEnter(PixelButton button)
        {
            UiKit.Place((RectTransform)button.transform, new Vector2(1, 0.5f), new Vector2(1, 0.5f),
                new Vector2(-11, 0), new Vector2(164, UiKit.MinTarget));
            StyleAmberAction(button);
        }

        void StyleAmberAction(PixelButton button)
        {
            var colors = new ColorBlock
            {
                normalColor = new Color32(223, 179, 177, 255),
                selectedColor = new Color32(236, 191, 186, 255),
                pressedColor = new Color32(212, 165, 137, 255),
                disabledColor = new Color32(169, 155, 177, 255)
            };
            button.UseSpriteStates(mapEnter, mapEnter, mapEnter, mapButton, colors);
            button.frame.preserveAspect = false;
            UiKit.Stretch(button.label.rectTransform, 16, 5, 28, 5);
            MapLabel(button.label, 20, 15, theme.text, 5);
            PlaceMenuArt(button.transform, "Action arrow", theme.Mark(LanternMark.Right), new Vector2(1, 0.5f),
                new Vector2(-30, 0), new Vector2(18, 18));
        }

        void StyleMapTalk(DialogBox dialog)
        {
            var box = dialog.box;
            var shade = UiKit.Scrim(dialog.transform);
            shade.color = new Color(0.07f, 0.035f, 0.11f, 0.42f);
            shade.gameObject.AddComponent<EventTrigger>(); // Block clicks behind the dialogue rail.
            shade.rectTransform.anchorMin = -Vector2.one;
            shade.rectTransform.anchorMax = 2 * Vector2.one;
            shade.transform.SetAsFirstSibling();
            box.anchorMin = new Vector2(0.07f, 0);
            box.anchorMax = new Vector2(0.93f, 0);
            box.pivot = new Vector2(0.5f, 0);
            box.anchoredPosition = new Vector2(0, 16);
            box.sizeDelta = new Vector2(0, 177);
            StyleMapWindow(box.GetComponent<Image>());
            box.Find("BrassInlay")?.gameObject.SetActive(false);

            var row = (RectTransform)box.Find("Row");
            var left = (RectTransform)row.Find("Left");
            var textColumn = (RectTransform)row.Find("Text");
            row.GetComponent<HorizontalLayoutGroup>().enabled = false;
            left.GetComponent<VerticalLayoutGroup>().enabled = false;
            textColumn.GetComponent<VerticalLayoutGroup>().enabled = false;
            UiKit.Stretch(row);
            UiKit.Stretch(left);
            UiKit.Stretch(textColumn);

            var portrait = dialog.portrait;
            dialog.lolaPortraitOverride = lolaDialoguePortrait;
            var portraitFill = portrait.transform.parent.GetComponent<Image>();
            portraitFill.sprite = mapMedallion;
            portraitFill.type = Image.Type.Simple;
            portraitFill.preserveAspect = true;
            portraitFill.color = new Color32(68, 44, 64, 255);
            portraitFill.transform.Find("BrassInlay")?.gameObject.SetActive(false);
            portraitFill.transform.Find("Portrait capiz")?.gameObject.SetActive(false);
            UiKit.Place(portraitFill.rectTransform, new Vector2(0, 0.5f), Vector2.one * 0.5f,
                new Vector2(82, 0), new Vector2(96, 96));
            // The dialogue portrait's circular alpha edge extends slightly under the gold rim.
            UiKit.Stretch(portrait.rectTransform, 6, 4, 6, 8);
            PlaceMenuArt(portraitFill.transform, "Lola portrait ring", portraitRing, Vector2.one * 0.5f,
                Vector2.zero, new Vector2(100, 100));
            var line = UiKit.Fill(box, "Portrait rule", new Color32(114, 75, 89, 255));
            UiKit.Place(line.rectTransform, new Vector2(0, 0.5f), Vector2.one * 0.5f,
                new Vector2(141, 0), new Vector2(1, 125));
            Mark(box, LanternMark.Capiz, "Portrait rule capiz", new Vector2(0, 0.5f), new Vector2(141, 0), 9);

            var sub = dialog.sub;
            UiKit.Stretch(sub.rectTransform, 158, 143, 24, 14);
            MapLabel(sub, 15, 15, theme.goldBright, 4);
            var speaker = dialog.speaker;
            UiKit.Stretch(speaker.rectTransform, 158, 106, 24, 36);
            MapLabel(speaker, 28, 25, theme.text, 0);
            speaker.fontStyle = FontStyles.Bold;
            dialog.standardSpeakerInk = theme.text;

            var body = dialog.body;
            UiKit.Stretch(body.rectTransform, 158, 48, 24, 74);
            MapLabel(body, 20, 16, theme.text, 0);
            body.textWrappingMode = TextWrappingModes.Normal;
            body.lineSpacing = 2;

            var next = dialog.next;
            UiKit.Place((RectTransform)next.transform, new Vector2(1, 0), new Vector2(1, 0.5f),
                new Vector2(-16, 29), new Vector2(133, UiKit.MinTarget));
            StyleAmberAction(next);
            next.label.fontSizeMax = 18;
            next.label.characterSpacing = 2;
        }

        void StyleMapWindow(Image image)
        {
            image.sprite = mapWindow;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 2.7f;
            image.color = Color.white;
        }

        void StyleMapSkills(SkillsScreen screen)
        {
            var root = screen.transform;
            var shade = root.Find("Scrim").GetComponent<Image>();
            shade.color = new Color(0.09f, 0.04f, 0.14f, 0.78f);
            shade.rectTransform.anchorMin = -Vector2.one;
            shade.rectTransform.anchorMax = 2 * Vector2.one;
            var backdropSpace = UiKit.Rect(root, "Skills backdrop bounds");
            backdropSpace.anchorMin = new Vector2(-0.06f, -0.06f);
            backdropSpace.anchorMax = new Vector2(1.06f, 1.06f);
            backdropSpace.offsetMin = backdropSpace.offsetMax = Vector2.zero;
            backdropSpace.SetAsFirstSibling();
            var backdrop = UiKit.Picture(backdropSpace, "Skills backdrop", theme.menuBackdrop, Vector2.zero);
            var cover = backdrop.gameObject.AddComponent<AspectRatioFitter>();
            cover.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            cover.aspectRatio = theme.menuBackdrop.rect.width / theme.menuBackdrop.rect.height;
            root.Find("Column").gameObject.SetActive(false);

            var heading = root.Find("Heading").GetComponent<TextMeshProUGUI>();
            UiKit.Place(heading.rectTransform, new Vector2(0.5f, 1), Vector2.one * 0.5f,
                new Vector2(0, -52), new Vector2(390, 45));
            MapLabel(heading, 39, 31, theme.goldBright, 3);
            heading.fontStyle = FontStyles.Bold;
            PlaceMenuArt(root, "Title star", mapHeadingMark, new Vector2(0.5f, 1),
                new Vector2(0, -22), new Vector2(21, 23));
            PlaceMenuArt(root, "Skills divider", mapDivider, new Vector2(0.5f, 1),
                new Vector2(0, -83), new Vector2(242, 19));

            var content = UiKit.Rect(root, "Skill selection");
            UiKit.Stretch(content, 48, 88, 48, 112);
            var grid = UiKit.Rect(content, "Skill grid");
            grid.anchorMin = Vector2.zero;
            grid.anchorMax = new Vector2(0.46f, 1);
            grid.offsetMin = Vector2.zero;
            grid.offsetMax = new Vector2(-9, 0);

            int count = SkillIds.All.Length;
            var tiles = new PixelButton[count];
            var tileIcons = new Image[count];
            var selection = new Image[count];
            for (int i = 0; i < count; i++)
            {
                var tile = tiles[i] = UiKit.Button(grid, "Skill tile " + (i + 1), "", Vector2.one, 17);
                var rect = tile.frame.rectTransform;
                float left = (i % 2) * 0.5f;
                float top = 1f - (i / 2) * 0.25f;
                rect.anchorMin = new Vector2(left, top - 0.25f);
                rect.anchorMax = new Vector2(left + 0.5f, top);
                rect.offsetMin = new Vector2(3, 3);
                rect.offsetMax = new Vector2(-3, -3);
                tile.UseSpriteStates(mapWindow, mapWindow, mapWindow, mapWindow, new ColorBlock
                {
                    normalColor = new Color32(213, 186, 213, 255),
                    selectedColor = Color.white,
                    pressedColor = new Color32(224, 163, 141, 255),
                    disabledColor = theme.textDisabled
                });
                StyleMapWindow(tile.frame);
                tile.frame.color = new Color32(213, 186, 213, 255);
                selection[i] = UiKit.Fill(rect, "Selected skill", Color.white);
                StyleMapWindow(selection[i]);
                selection[i].color = new Color32(255, 211, 171, 255);
                UiKit.Stretch(selection[i].rectTransform, 2, 2, 2, 2);
                selection[i].transform.SetAsFirstSibling();
                selection[i].enabled = false;
                tile.highlight = PlaceMenuArt(rect, "Skill focus", mapDivider, new Vector2(0.5f, 0),
                    new Vector2(0, 9), new Vector2(75, 9));
                tile.highlight.enabled = false;
                tileIcons[i] = PlaceMenuArt(rect, "Skill icon", skillLock, new Vector2(0, 0.5f),
                    new Vector2(30, 0), new Vector2(38, 33));
                UiKit.Stretch(tile.label.rectTransform, 54, 5, 8, 5);
                tile.label.alignment = TextAlignmentOptions.MidlineLeft;
                MapLabel(tile.label, 17, 14, theme.text, 0);
                tile.label.fontStyle = FontStyles.Bold;
            }

            var detail = UiKit.Fill(content, "Skill details", Color.white);
            StyleMapWindow(detail);
            var detailRect = detail.rectTransform;
            detailRect.anchorMin = new Vector2(0.46f, 0);
            detailRect.anchorMax = Vector2.one;
            detailRect.offsetMin = new Vector2(9, 3);
            detailRect.offsetMax = new Vector2(0, -3);
            var art = PlaceMenuArt(detailRect, "Selected skill icon", skillLock, new Vector2(0.5f, 0.76f),
                Vector2.zero, new Vector2(123, 82));
            PlaceMenuArt(detailRect, "Skill detail divider", mapDivider, new Vector2(0.5f, 0.53f),
                Vector2.zero, new Vector2(228, 19));
            var name = SkillDetailLabel(detailRect, "Selected skill name", 30, 22, theme.text, 0.42f, 39);
            name.fontStyle = FontStyles.Bold;
            var alias = SkillDetailLabel(detailRect, "Selected skill alias", 19, 16, theme.goldBright, 0.285f, 26);
            var description = SkillDetailLabel(detailRect, "Selected skill description", 21, 16, theme.text, 0.14f, 68);
            description.textWrappingMode = TextWrappingModes.Normal;
            description.lineSpacing = 1;
            screen.UseGrid(tiles, tileIcons, selection, art, name, alias, description, skillLock);
        }

        TextMeshProUGUI SkillDetailLabel(RectTransform parent, string name, float size, float minimum,
            Color color, float centerY, float height)
        {
            var label = UiKit.Label(parent, name, "", size, color, wrap: false);
            var rect = label.rectTransform;
            rect.anchorMin = new Vector2(0, centerY);
            rect.anchorMax = new Vector2(1, centerY);
            rect.offsetMin = new Vector2(22, -height / 2);
            rect.offsetMax = new Vector2(-22, height / 2);
            MapLabel(label, size, minimum, color, 0);
            return label;
        }

        void MapLabel(TextMeshProUGUI label, float size, float minimum, Color color, float spacing)
        {
            Display(label, size);
            label.fontStyle = FontStyles.Normal;
            label.color = color;
            label.characterSpacing = spacing;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.fontSizeMin = minimum;
            label.fontSizeMax = size;
            label.enableAutoSizing = minimum < size;
        }

        void Grade(SpriteRenderer backdrop, float warmth)
        {
            if (sceneryGrade == null) return;
            backdrop.sharedMaterial = sceneryGrade;
            var properties = new MaterialPropertyBlock();
            backdrop.GetPropertyBlock(properties);
            properties.SetFloat("_Title", warmth);
            backdrop.SetPropertyBlock(properties);
        }

        static Sprite[] MapFrames(PlayerAnimSet set)
        {
            var run = set.Get(TalaAnim.Run).frames;
            return new[] { set.Frame(TalaAnim.Idle, 0), run[0], run[run.Length / 2], set.Frame(TalaAnim.JumpRise, 0) };
        }

        public void ApplyLevelArt(LevelRunner runner, int act)
        {
            runner.view.art = environment;
            runner.view.catalog = levels[Mathf.Clamp(act - 1, 0, levels.Length - 1)];
            var player = runner.player.view;
            player.girlAnims = girl;
            player.boyAnims = boy;
            player.UseLanternRim(talaRim);
            player.wardRing.sprite = ward;
            player.veilRing.sprite = veil;
            player.boltPrefab = runner.view.catalog.bolt;
        }

        void AddHudShade(LevelRunner runner, bool highContrast)
        {
            var hud = runner.ui.hud;
            var shade = UiKit.Rect(hud.transform, HudShadeName);
            shade.SetAsFirstSibling();
            shade.anchorMin = new Vector2(0f, 1f);
            shade.anchorMax = Vector2.one;
            shade.offsetMin = new Vector2(0f, -180f);
            shade.offsetMax = Vector2.zero;
            var image = shade.gameObject.AddComponent<Image>();
            image.sprite = hudFade;
            image.raycastTarget = false;
            SetHudContrast(runner, highContrast);
        }

        public void SetHudContrast(LevelRunner runner, bool highContrast)
        {
            if (runner == null) return;
            var shade = runner.ui.hud.transform.Find(HudShadeName);
            if (shade != null && shade.TryGetComponent(out Image image))
                image.color = new Color(1f, 1f, 1f, highContrast ? 1f : 0.85f);
        }

        void StyleHud(HudView hud)
        {
            TextBacking(hud.levelName.transform.parent, "Level label ink");
            TextBacking(hud.levelLabel.transform.parent, "Score label ink");
            var skillsPosition = hud.skillsColumn.anchoredPosition;
            hud.skillsColumn.anchoredPosition = new Vector2(skillsPosition.x, -67);
            UiKit.Size(hud.levelName, 268);
            hud.levelName.fontSize = 22;
            hud.levelName.color = theme.goldBright;
            hud.levelName.fontStyle |= FontStyles.Bold;
            hud.dimension.fontSize = 16;
            hud.objective.fontSize = 16;
            hud.flameFill.sprite = theme.white;
            UiKit.Size(hud.flameBar, 224, 23);
            foreach (var heart in hud.hearts) UiKit.Size(heart, 27, 27);
            var objective = hud.objectiveBox.GetComponent<Image>();
            objective.sprite = theme.pixelBox;
            objective.type = Image.Type.Sliced;
            objective.pixelsPerUnitMultiplier = 2.3f;
            objective.color = Color.white;
        }

        void TextBacking(Transform parent, string name)
        {
            var ink = UiKit.Fill(parent, name, theme.panel);
            ink.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            UiKit.Stretch(ink.rectTransform, -5, -2, -5, -2);
            ink.transform.SetAsFirstSibling();
        }

        void StyleSkill(SkillChip chip)
        {
            var def = theme.skillArt.Get(chip.skillId);
            if (def == null) return;
            if (!chip.active)
            {
                if (chip.icon != null)
                {
                    chip.icon.sprite = def.icon;
                    UiKit.Stretch(chip.icon.rectTransform, 4, 4, 4, 4);
                }
                return;
            }
            var icon = UiKit.Picture(chip.transform, "Active skill icon", def.icon, new Vector2(27, 27));
            UiKit.Place(icon.rectTransform, new Vector2(0f, 1f), new Vector2(0.5f, 1f),
                new Vector2(18, -2), new Vector2(27, 27));
            UiKit.Stretch(chip.key.rectTransform, 32, 4, 4, 5);
            chip.key.fontSize = 16;
            chip.label.fontSize = 15;
        }

        void StyleTouch(TouchControls touch)
        {
            if (touch == null) return;
            foreach (var slot in touch.slots)
            {
                if (slot.rect == null || !System.Enum.TryParse(slot.rect.name, out LanternMark mark) ||
                    (int)mark > (int)LanternMark.Door) continue;
                var face = slot.rect.GetComponent<Image>();
                face.color = Color.white;
                face.pixelsPerUnitMultiplier = 1.5f;
                var label = slot.rect.GetComponentInChildren<TextMeshProUGUI>(true);
                bool movement = mark == LanternMark.Left || mark == LanternMark.Right;
                if (label != null)
                {
                    label.enabled = !movement;
                    label.fontSize = 16;
                    label.fontStyle |= FontStyles.Bold;
                    UiKit.Stretch(label.rectTransform, 0, 4, 0, 0);
                    label.alignment = TextAlignmentOptions.Bottom;
                }
                var icon = Mark(slot.rect, mark, "Touch symbol", new Vector2(0.5f, 0.5f),
                    new Vector2(0, movement ? 0 : 9), movement ? 54 : 43);
                var accent = mark == LanternMark.Ward ? theme.teal : mark == LanternMark.Veil ? theme.violet : theme.goldBright;
                var style = slot.rect.gameObject.AddComponent<LanternTouchFace>();
                style.Initialize(face, icon, label, theme, accent);
            }
            touch.CacheLanternFaces();
        }

        void StyleDialog(DialogBox dialog)
        {
            dialog.box.anchorMin = new Vector2(0.5f, 0);
            dialog.box.anchorMax = new Vector2(0.5f, 0);
            dialog.box.sizeDelta = new Vector2(700, 172);
            dialog.box.anchoredPosition = new Vector2(0, 12);
            var row = dialog.box.Find("Row").GetComponent<HorizontalLayoutGroup>();
            row.padding = new RectOffset(17, 17, 12, 12);
            row.spacing = 14;
            var portraitFrame = dialog.portrait.transform.parent.GetComponent<Image>();
            UiKit.Size(portraitFrame, 112, 83);
            Mark(portraitFrame.transform, LanternMark.Capiz, "Portrait capiz", new Vector2(1, 1),
                new Vector2(-10, -11), 22);
            dialog.sub.fontSize = 15;
            dialog.sub.color = theme.teal;
            Display(dialog.speaker, 20);
            dialog.body.fontSize = 18;
        }

        void StyleModal(UiScreen screen)
        {
            if (screen == null) return;
            if (screen.transform.Find("Scrim") is RectTransform scrim)
            {
                // The content remains inside the safe area. Only the dimmer reaches the screen edges.
                scrim.anchorMin = new Vector2(-1, -1);
                scrim.anchorMax = new Vector2(2, 2);
            }
            var box = screen.transform.Find("Box");
            if (box == null) return;
            Display(box.Find("Title")?.GetComponent<TextMeshProUGUI>(), 26);
            Mark(box, LanternMark.Trim, "Carved header trim", new Vector2(0, 1), new Vector2(36, -35), 35);
            Mark(box, LanternMark.Trim, "Carved header trim", new Vector2(1, 1), new Vector2(-36, -35), 35);
        }

        void Display(TextMeshProUGUI label, float size)
        {
            if (label == null) return;
            if (theme.displayFont != null)
            {
                label.font = theme.displayFont;
                label.fontSharedMaterial = theme.displayFont.material;
            }
            label.fontSize = size;
        }

        Image Mark(Transform parent, LanternMark mark, string name, Vector2 anchor, Vector2 offset, float size)
        {
            var extent = Vector2.one * size;
            var image = UiKit.Picture(parent, name, theme.Mark(mark), extent);
            image.GetComponent<LayoutElement>().ignoreLayout = true;
            UiKit.Place(image.rectTransform, anchor, new Vector2(0.5f, 0.5f), offset, extent);
            return image;
        }

        void StyleText(TextMeshProUGUI text, UiTheme original)
        {
            if (text.font != original.font) return;
            bool outlined = text.fontSharedMaterial == original.fontOutline || text.outlineWidth > 0.01f;
            text.font = theme.font;
            text.fontSharedMaterial = outlined ? theme.fontOutline : theme.font.material;
            text.fontSize = Mathf.Max(theme.tinySize, text.fontSize * 1.25f);
            if (text.enableAutoSizing)
            {
                text.fontSizeMin = Mathf.Max(theme.tinySize, text.fontSizeMin * 1.25f);
                text.fontSizeMax = Mathf.Max(text.fontSizeMin, text.fontSizeMax * 1.25f);
            }
            text.lineSpacing = 3f;
            text.color = ColorFor(text.color, original);
        }

        void StyleImage(Image image, UiTheme original)
        {
            Sprite existing = image.sprite;
            if (existing == original.pixelBox) image.sprite = theme.pixelBox;
            else if (existing == original.heartFull) image.sprite = theme.heartFull;
            else if (existing == original.heartEmpty) image.sprite = theme.heartEmpty;
            else if (existing == original.cardGirl) image.sprite = theme.cardGirl;
            else if (existing == original.cardBoy) image.sprite = theme.cardBoy;
            else if (existing == original.portraitLola) image.sprite = theme.portraitLola;
            else if (existing == original.portraitGirl) image.sprite = theme.portraitGirl;
            else if (existing == original.portraitBoy) image.sprite = theme.portraitBoy;
            else if (existing == original.portraitClue) image.sprite = theme.portraitClue;
            else if (existing == original.portraitAnino) image.sprite = theme.portraitAnino;
            else if (existing == original.portraitBoss) image.sprite = theme.portraitBoss;
            else if (existing == original.titleArt) image.sprite = theme.titleArt;
            if (image.name == "BrassInlay") image.enabled = false;
            image.color = ColorFor(image.color, original);
        }

        Color ColorFor(Color value, UiTheme original)
        {
            Color replacement;
            if (Matches(value, original.text)) replacement = theme.text;
            else if (Matches(value, original.textDim)) replacement = theme.textDim;
            else if (Matches(value, original.textDisabled)) replacement = theme.textDisabled;
            else if (Matches(value, original.gold)) replacement = theme.gold;
            else if (Matches(value, original.goldBright)) replacement = theme.goldBright;
            else if (Matches(value, original.panel)) replacement = theme.panel;
            else if (Matches(value, original.highlight)) replacement = theme.highlight;
            else if (Matches(value, original.shadow)) replacement = theme.shadow;
            else if (Matches(value, original.scrim)) replacement = theme.scrim;
            else return value;
            replacement.a = Matches(value, original.scrim) ? theme.scrim.a : value.a;
            return replacement;
        }

        static bool Matches(Color a, Color b) =>
            Mathf.Abs(a.r - b.r) < 0.003f && Mathf.Abs(a.g - b.g) < 0.003f && Mathf.Abs(a.b - b.b) < 0.003f;
    }
}
