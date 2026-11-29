using UnityEngine;
using UnityEngine.UI;

namespace Skp.UI
{
    /// <summary>Draws every title option from the same illustrated capital letters.</summary>
    [ExecuteAlways]
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class TitleMenuLabel : MaskableGraphic
    {
        const string Alphabet = "ACDEGHIJLMNOPRSTUVWY";
        const float AtlasSize = 1254f;
        const float WidthScale = 0.86f;
        const float Tracking = 2.8f;
        const float WordGap = 10.5f;

        // Top-left pixel bounds in Title_Menu_Letters_Clean.png, in Alphabet order.
        static readonly RectInt[] Ink =
        {
            new(66, 167, 187, 168), new(318, 169, 146, 171), new(549, 171, 161, 166), new(795, 171, 138, 167), new(1021, 169, 167, 172),
            new(69, 450, 178, 166), new(361, 449, 74, 167), new(565, 447, 105, 188), new(788, 450, 137, 166), new(999, 450, 205, 166),
            new(67, 730, 182, 169), new(312, 727, 169, 172), new(559, 729, 135, 167), new(787, 729, 175, 167), new(1052, 727, 116, 172),
            new(75, 1006, 155, 169), new(307, 1007, 172, 174), new(538, 1007, 176, 175), new(752, 1007, 232, 173), new(1028, 1007, 164, 169)
        };

        [SerializeField] Texture2D atlas;
        [SerializeField] string caption;
        [SerializeField] bool selected;

        public override Texture mainTexture => atlas != null ? atlas : base.mainTexture;

        public void Bind(Texture2D letters, string title)
        {
            atlas = letters;
            caption = title;
            SetAllDirty();
        }

        public void SetSelected(bool value)
        {
            if (selected == value) return;
            selected = value;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (atlas == null || string.IsNullOrEmpty(caption)) return;

            var bounds = rectTransform.rect;
            float unit = bounds.height / 28f;
            float height = unit * (selected ? 24f : 20f);
            float baseline = bounds.center.y - height * 0.5f;
            float x = bounds.xMin;
            Color32 tint = color;
            foreach (char letter in caption)
            {
                if (letter == ' ')
                {
                    x += unit * (WordGap - Tracking);
                    continue;
                }
                int index = Alphabet.IndexOf(letter);
                if (index < 0) continue;

                var ink = Ink[index];
                // The J descender hangs below the common baseline.
                float scale = height / (letter == 'J' ? 169f : ink.height);
                float width = ink.width * scale * WidthScale;
                float y = baseline + height - ink.height * scale;
                AddGlyph(mesh, ink, new Rect(x, y, width, ink.height * scale), tint);
                x += width + unit * Tracking;
            }
        }

        static void AddGlyph(VertexHelper mesh, RectInt ink, Rect position, Color32 tint)
        {
            const float pad = 2f;
            float xPad = position.width * pad / ink.width;
            float yPad = position.height * pad / ink.height;
            float left = (ink.xMin - pad) / AtlasSize, right = (ink.xMax + pad) / AtlasSize;
            float low = 1f - (ink.yMax + pad) / AtlasSize, high = 1f - (ink.yMin - pad) / AtlasSize;
            int i = mesh.currentVertCount;
            mesh.AddVert(new Vector3(position.xMin - xPad, position.yMin - yPad), tint, new Vector2(left, low));
            mesh.AddVert(new Vector3(position.xMin - xPad, position.yMax + yPad), tint, new Vector2(left, high));
            mesh.AddVert(new Vector3(position.xMax + xPad, position.yMax + yPad), tint, new Vector2(right, high));
            mesh.AddVert(new Vector3(position.xMax + xPad, position.yMin - yPad), tint, new Vector2(right, low));
            mesh.AddTriangle(i, i + 1, i + 2);
            mesh.AddTriangle(i + 2, i + 3, i);
        }
    }
}
