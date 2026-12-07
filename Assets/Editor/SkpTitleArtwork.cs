using System;
using Skp.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class SkpTitleArtwork
{
    public const string Sprites = "Assets/UI/Pinto_Final_Menu/Sprites/";
    const string LogoMaterialPath = "Assets/UI/Pinto_Final_Menu/TitleLogo.mat";
    const string PrefabPath = SkpUiSetup.ScreensDir + "/TitleScreen.prefab";
    static readonly Vector2 ReferenceSize = new Vector2(1672, 941);
    static readonly string[] SpriteNames = { "New_Journey", "Continue", "Level_Map", "Settings", "How_To_Play", "Credits" };
    static readonly string[] RowNames = { "title.new", "title.continue", "title.map", "title.settings", "title.how", "title.credits" };

    [MenuItem("Sa Kabilang Pinto/Setup/Rebuild Title Artwork")]
    public static void Rebuild()
    {
        var root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            Populate(root.GetComponent<TitleScreen>());
            if (PrefabUtility.SaveAsPrefabAsset(root, PrefabPath) == null)
                throw new InvalidOperationException("Failed to save " + PrefabPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    public static TitleScreen Build(Transform parent)
    {
        var root = ScreenParts.FullScreen(parent, "TitleScreen");
        var screen = root.gameObject.AddComponent<TitleScreen>();
        Populate(screen);
        return screen;
    }

    static void Populate(TitleScreen screen)
    {
        const float rowLeft = 30f;
        const float rowWidth = 472f;
        const float rowHeight = 73f;
        const float artworkHeight = rowWidth * 170f / 800f;
        const float firstCenter = 400f;
        const float rowStep = 80f;

        var target = screen.transform;
        var rows = screen.Rows;
        var logo = target.Find("MainMenuUI/Title_Logo") ?? target.Find("MainMenuUI/TitleContainer/Title_Logo");
        // Preserve the existing logo. The package contains the same artwork if its old link is missing.
        var logoSprite = logo != null ? logo.GetComponent<Image>().sprite : null;
        if (logoSprite == null) logoSprite = Sprite("Title_Logo");

        foreach (var row in rows)
            if (row != null) row.transform.SetParent(target.parent, false);
        ClearChildren(target);

        var stage = UiKit.Place(UiKit.Rect(target, "MainMenuUI"), Vector2.up, Vector2.up,
            Vector2.zero, ReferenceSize * (960f / ReferenceSize.x));
        screen.stage = stage;
        screen.referenceSize = ReferenceSize;
        if (!screen.TryGetComponent<MainMenuSelectionController>(out var selection))
            selection = screen.gameObject.AddComponent<MainMenuSelectionController>();
        screen.selection = selection;

        var logoImage = Picture(stage, "Title_Logo", logoSprite, new Rect(24, 13, 528, 288));
        logoImage.material = AssetDatabase.LoadAssetAtPath<Material>(LogoMaterialPath);
        Picture(stage, "Divider_Top", Sprite("Divider_Top"), new Rect(61, 299, 467, 40));
        var separator = Sprite("Menu_Separator");
        for (int i = 0; i < rows.Length - 1; i++)
        {
            float center = firstCenter + rowStep * (i + 0.5f);
            Picture(stage, $"Menu_Separator_{i + 1}", separator, new Rect(65, center - 3.3f, 330, 6.6f));
        }
        Picture(stage, "Divider_Bottom", Sprite("Divider_Bottom"), new Rect(57, 842, 352, 53));

        for (int i = 0; i < rows.Length; i++)
        {
            var row = rows[i];
            var rect = row != null ? (RectTransform)row.transform : UiKit.Rect(stage, RowNames[i]);
            rect.SetParent(stage, false);
            Place(rect, new Rect(rowLeft, firstCenter + rowStep * i - rowHeight * 0.5f, rowWidth, rowHeight));
            ClearChildren(rect);
            foreach (var layout in rect.GetComponents<LayoutElement>()) UnityEngine.Object.DestroyImmediate(layout);

            if (!rect.TryGetComponent<Image>(out var hitArea)) hitArea = rect.gameObject.AddComponent<Image>();
            hitArea.sprite = null;
            hitArea.color = Color.clear;

            // Trim the outer glow to keep the illuminated border clear of the separators.
            if (!rect.TryGetComponent<RectMask2D>(out var mask)) mask = rect.gameObject.AddComponent<RectMask2D>();
            mask.softness = new Vector2Int(0, 2);
            var face = UiKit.Rect(rect, "Button Artwork");
            float overhang = (artworkHeight - rowHeight) / (2f * rowHeight);
            face.anchorMin = new Vector2(0f, -overhang);
            face.anchorMax = new Vector2(1f, 1f + overhang);
            face.offsetMin = face.offsetMax = Vector2.zero;
            var image = face.gameObject.AddComponent<Image>();
            image.preserveAspect = true;
            image.raycastTarget = false;

            if (!rect.TryGetComponent<Button>(out var button)) button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = hitArea;
            button.transition = Selectable.Transition.None;
            if (row == null) row = rect.gameObject.AddComponent<PixelButton>();
            row.button = button;
            row.frame = row.highlight = null;
            row.label = row.arrow = null;

            if (!rect.TryGetComponent<TitleButtonArtwork>(out var artwork))
                artwork = rect.gameObject.AddComponent<TitleButtonArtwork>();
            artwork.controller = selection;
            artwork.image = image;
            artwork.hitArea = hitArea;
            artwork.selected = Sprite(SpriteNames[i] + "_Selected");
            artwork.unselected = Sprite(SpriteNames[i] + "_Unselected");
            row.titleArtwork = artwork;
            rows[i] = row;
        }

        screen.newJourney = rows[0];
        screen.continueButton = rows[1];
        screen.levelMap = rows[2];
        screen.settings = rows[3];
        screen.howToPlay = rows[4];
        screen.credits = rows[5];
        screen.Bind(false);
    }

    static Sprite Sprite(string name)
    {
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Sprites + name + ".png");
        if (sprite == null) throw new InvalidOperationException("Missing title sprite: " + name);
        return sprite;
    }

    static Image Picture(Transform parent, string name, Sprite sprite, Rect bounds)
    {
        var rect = UiKit.Rect(parent, name);
        Place(rect, bounds);
        var image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.preserveAspect = true;
        image.raycastTarget = false;
        return image;
    }

    static void Place(RectTransform item, Rect bounds)
    {
        item.anchorMin = new Vector2(bounds.xMin / ReferenceSize.x, 1f - bounds.yMax / ReferenceSize.y);
        item.anchorMax = new Vector2(bounds.xMax / ReferenceSize.x, 1f - bounds.yMin / ReferenceSize.y);
        item.anchoredPosition3D = Vector3.zero;
        item.sizeDelta = Vector2.zero;
    }

    static void ClearChildren(Transform parent)
    {
        for (int i = parent.childCount - 1; i >= 0; i--)
            UnityEngine.Object.DestroyImmediate(parent.GetChild(i).gameObject);
    }
}
