using UnityEngine;
using UnityEngine.UI;

namespace Skp.UI
{
    /// <summary>Shared, tintable masks rendered by the same uGUI Images as the other HUD art.</summary>
    internal sealed class TouchControlShape
    {
        static (Sprite fill, Sprite stroke) _masks;
        readonly Image _fill, _stroke;
        internal static Sprite FillSprite
        {
            get
            {
                if (_masks.fill == null) _masks = CreateMasks();
                return _masks.fill;
            }
        }

        internal static Sprite StrokeSprite
        {
            get
            {
                if (_masks.stroke == null) _masks = CreateMasks();
                return _masks.stroke;
            }
        }

        internal TouchControlShape(RectTransform rect)
        {
            _fill = rect.gameObject.AddComponent<Image>();
            _fill.sprite = FillSprite;
            var outlineRect = UiKit.Rect(rect, "Outline");
            UiKit.Stretch(outlineRect);
            _stroke = outlineRect.gameObject.AddComponent<Image>();
            _stroke.sprite = _masks.stroke;
            _stroke.raycastTarget = false;
        }

        internal void Paint(Color ink, Color fill)
        {
            _stroke.color = ink;
            _fill.color = fill;
        }

        static (Sprite fill, Sprite stroke) CreateMasks()
        {
            var size = new Vector2Int(144, 144);
            var half = (Vector2)size * 0.5f;
            var fill = new Color32[size.x * size.y];
            var stroke = new Color32[fill.Length];
            for (int y = 0; y < size.y; y++)
            for (int x = 0; x < size.x; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f) - half;
                float distance = p.magnitude - (half.x - 1f);
                float inside = Coverage(distance + 4f);
                float rim = Coverage(distance) - inside;
                rim += 0.28f * (Coverage(distance + 10f) - Coverage(distance + 13f));
                int i = y * size.x + x;
                fill[i] = White(inside);
                stroke[i] = White(rim);
            }
            return (SpriteFrom(size, fill, "Touch ring fill"), SpriteFrom(size, stroke, "Touch ring outline"));
        }

        static float Coverage(float distance) => Mathf.Clamp01(0.5f - distance);
        static Color32 White(float alpha) => new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));

        internal static Sprite CreateDashedOutline(Vector2Int size)
        {
            const int strokeWidth = 2;
            const float segmentLength = 18f;
            var pixels = new Color32[size.x * size.y];
            float horizontalPeriod = (size.x - 1) / Mathf.Round((size.x - 1) / segmentLength);
            float verticalPeriod = (size.y - 1) / Mathf.Round((size.y - 1) / segmentLength);
            for (int y = 0; y < size.y; y++)
            for (int x = 0; x < size.x; x++)
            {
                bool topOrBottom = y < strokeWidth || y >= size.y - strokeWidth;
                bool leftOrRight = x < strokeWidth || x >= size.x - strokeWidth;
                if ((topOrBottom && InDash(x, horizontalPeriod)) || (leftOrRight && InDash(y, verticalPeriod)))
                    pixels[y * size.x + x] = White(1f);
            }
            return SpriteFrom(size, pixels, "Touch hint dashed border");
        }

        static bool InDash(int position, float period) => Mathf.Repeat(position + period * 0.25f, period) < period * 0.5f;

        static Sprite SpriteFrom(Vector2Int size, Color32[] pixels, string name)
        {
            var texture = new Texture2D(size.x, size.y, TextureFormat.RGBA32, false)
            {
                name = name, hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp,
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            var sprite = Sprite.Create(texture, new Rect(0f, 0f, size.x, size.y), Vector2.one * 0.5f,
                100f, 0, SpriteMeshType.FullRect);
            sprite.name = name;
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }
    }
}
