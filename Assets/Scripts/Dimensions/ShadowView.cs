using System.Collections.Generic;
using Skp.Player;
using UnityEngine;

namespace Skp.Dimensions
{
    /// <summary>
    /// Reuses one silhouette and pair of eyes for each shadow in the Spirit Realm.
    /// </summary>
    public class ShadowView : MonoBehaviour
    {
        public PlayerController player;
        public SpriteRenderer body;
        public Sprite[] frames = new Sprite[2];
        public Material silhouetteMaterial;
        public Sprite eyeSprite;
        readonly List<(SpriteRenderer sprite, SpriteRenderer left, SpriteRenderer right)> _figures = new();

        void Awake()
        {
            if (body != null && _figures.Count == 0) AddFigure(body);
        }

        void AddFigure(SpriteRenderer sprite)
        {
            if (silhouetteMaterial != null) sprite.sharedMaterial = silhouetteMaterial;
            _figures.Add((sprite, Eye(sprite.transform, "Left eye"), Eye(sprite.transform, "Right eye")));
        }

        SpriteRenderer Eye(Transform parent, string name)
        {
            if (silhouetteMaterial == null || eyeSprite == null) return null;
            var eye = new GameObject(name).AddComponent<SpriteRenderer>();
            eye.transform.SetParent(parent, false);
            eye.sprite = eyeSprite; eye.sortingOrder = body.sortingOrder + 1;
            eye.transform.localScale = new Vector3(0.72f, 0.56f, 1);
            eye.color = new Color(0.85f, 0.95f, 1, 1); eye.enabled = false;
            return eye;
        }

        void LateUpdate()
        {
            if (_figures.Count == 0) AddFigure(body);
            var sim = player != null ? player.Sim : null;
            bool show = sim != null && sim.Dimension == Dim.Spirit && sim.Life == PlayerLife.Playing;
            int count = show ? sim.Shadows.Length : 0;
            while (_figures.Count < count)
            {
                var sprite = new GameObject($"Anino {_figures.Count + 1}").AddComponent<SpriteRenderer>();
                sprite.transform.SetParent(transform, false);
                sprite.sortingLayerID = body.sortingLayerID;
                sprite.sortingOrder = body.sortingOrder;
                sprite.sharedMaterial = body.sharedMaterial;
                AddFigure(sprite);
            }
            for (int i = 0; i < _figures.Count; i++)
            {
                var (sprite, left, right) = _figures[i];
                bool visible = i < count && sim.Shadows[i].Active;
                sprite.enabled = visible;
                if (left != null) left.enabled = right.enabled = visible;
                if (visible) Draw(sim, sim.Shadows[i], sprite, left, right);
            }
        }

        void Draw(PlayerSim sim, ShadowChaser shadow, SpriteRenderer body, SpriteRenderer left, SpriteRenderer right)
        {
            var s = shadow.Current;
            bool smooth = player.view != null && player.view.SmoothMotion;
            Vector2 previous = shadow.Previous.Position;
            bool stunned = shadow.StunTicks > 0;
            if (silhouetteMaterial != null && player.view != null && player.view.ActiveAnims != null)
            {
                bool moving = Mathf.Abs(s.Position.x - previous.x) > 0.001f;
                var pose = moving ? TalaAnim.Run : TalaAnim.Idle;
                if (shadow.Resident && shadow.Standing == null)
                    pose = shadow.VerticalSpeed > 0 ? TalaAnim.JumpRise : TalaAnim.Fall;
                body.sprite = player.view.ActiveAnims.Frame(pose, (int)(sim.Tick % int.MaxValue));
            }
            else if (frames != null && frames.Length > 0 && frames[0] != null)
                body.sprite = frames[(int)((sim.Tick >> 3) & 1) % frames.Length];
            body.flipX = s.Facing < 0;
            body.color = stunned ? new Color(0.25f, 0.88f, 0.82f, 0.25f) : silhouetteMaterial != null ? new Color(0.04f, 0.025f, 0.07f, 0.9f) : new Color(1f, 1f, 1f, 0.65f);
            if (left != null)
            {
                left.transform.localPosition = new Vector3(0, 0.7f, 0);
                right.transform.localPosition = new Vector3(s.Facing * 0.06f, 0.7f, 0);
            }
            Vector2 pos = smooth ? Vector2.Lerp(previous, s.Position, player.RenderAlpha) : s.Position;
            float x = pos.x + sim.Size.x * 0.5f;
            body.transform.position = new Vector3(smooth ? x : Mathf.Round(x * 16f) / 16f,
                smooth ? pos.y : Mathf.Round(pos.y * 16f) / 16f, transform.position.z);
        }
    }
}
