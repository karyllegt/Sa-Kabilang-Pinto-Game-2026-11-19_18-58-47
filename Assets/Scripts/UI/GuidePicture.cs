using System.Collections.Generic;
using Skp.Core;
using Skp.Levels;
using Skp.Player;
using Skp.Skills;
using UnityEngine;
using UnityEngine.UI;

namespace Skp.UI
{
    /// <summary>Small scenes made from the same sprites as gameplay. Coordinates start at the bottom left.</summary>
    internal sealed class GuidePicture
    {
        readonly CampaignArt _art = Resources.Load<CampaignArt>(CampaignArt.ResourcePath);
        readonly RectTransform _canvas;
        readonly List<Image> _images = new();
        LevelPrefabCatalog Pieces => _art.ui.GuidePieces;
        PlayerAnimSet _player;
        int _used, _tick;
        static readonly Color Gold = new Color32(255, 219, 120, 255);

        public GuidePicture(Transform parent)
        {
            _canvas = UiKit.Rect(parent, "Demonstration");
            UiKit.Stretch(_canvas, 1, 1, 1, 1);
            _canvas.gameObject.AddComponent<RectMask2D>();
        }

        Image DrawSprite(Sprite sprite, float x, float y, float w, float h, float opacity = 1, float angle = 0)
        {
            if (_used == _images.Count) _images.Add(UiKit.Fill(_canvas, "Detail", Color.white));
            var image = _images[_used++];
            image.enabled = true;
            image.type = Image.Type.Simple;
            image.sprite = sprite;
            image.color = new Color(1, 1, 1, opacity);
            var rect = image.rectTransform;
            UiKit.Place(rect, Vector2.zero, Vector2.one * 0.5f, new Vector2(x, y), new Vector2(w, h));
            rect.localRotation = Quaternion.Euler(0, 0, angle);
            rect.localScale = Vector3.one;
            return image;
        }

        Image Figure(Sprite sprite, float x, float y, float height, float opacity = 1, float angle = 0) =>
            DrawSprite(sprite, x, y, height * sprite.rect.width / sprite.rect.height, height, opacity, angle);

        void Platform(float x, float top, float width, LedgeKind kind = LedgeKind.Wood)
        {
            var sprite = Pieces.Ledge(kind, 1, false).main.sprite;
            var ledge = DrawSprite(sprite, x, top - 11, width, 22);
            if (sprite.border != Vector4.zero)
            {
                ledge.type = Image.Type.Tiled;
                ledge.pixelsPerUnitMultiplier = sprite.rect.height / (22 * ledge.pixelsPerUnit);
            }
            if (kind == LedgeKind.Inverted) ledge.rectTransform.localScale = new Vector3(1, -1, 1);
        }

        Image Hero(float x, float feet, TalaAnim pose, float alpha = 1, bool inverted = false)
        {
            var sprite = _player.Frame(pose, _tick) ?? _player.Frame(TalaAnim.Idle, 0);
            // The character frames have transparent padding below the feet.
            var hero = Figure(sprite, x, feet + (inverted ? -28 : 28), 70, alpha);
            if (inverted) hero.rectTransform.localScale = new Vector3(1, -1, 1);
            return hero;
        }

        void Arrow(float x, float y, float endX, float endY, float bend = 0)
        {
            var start = new Vector2(x, y);
            var end = new Vector2(endX, endY);
            var delta = end - start;
            int n = Mathf.CeilToInt(delta.magnitude / 13);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                var p = start + delta * t + Vector2.up * (4 * bend * t * (1 - t));
                DrawSprite(UiKit.Theme.white, p.x, p.y, 4, 4, 1, 45).color = Gold;
            }
            float angle = Mathf.Atan2(delta.y - 4 * bend, delta.x) * Mathf.Rad2Deg;
            for (int side = -1; side <= 1; side += 2)
            {
                float a = angle + side * 38;
                Vector2 p = end - (Vector2)(Quaternion.Euler(0, 0, a) * Vector3.right) * 7;
                DrawSprite(UiKit.Theme.white, p.x, p.y, 16, 4, 1, a).color = Gold;
            }
        }

        public void Draw(string id, int step, bool boy)
        {
            _used = 0;
            _tick = 6;
            _player = _art.ui.GuidePlayer(boy);
            var backdrop = id == "spirit" ? _art.ui.Scenery(Skp.Dimensions.Dim.Spirit) :
                id == "inverted" ? _art.ui.Scenery(Skp.Dimensions.Dim.Inverted) : _art.ui.GuideBackdrop;
            DrawSprite(UiKit.Theme.white, 300, 95, 600, 190).color = new Color32(19, 9, 31, 255);
            DrawSprite(backdrop, 300, 95, 600, 338, 0.52f);
            switch (id)
            {
                case "left":
                case "right":
                case "down":
                case "jump":
                case "ward":
                    Preview(id, step, 0, float.PositiveInfinity, float.PositiveInfinity);
                    return;
                case "pause":
                    Platform(300, 40, 560);
                    Hero(300, 40, TalaAnim.Run);
                    Arrow(375, 78, 484, 78);
                    break;
                case "spirit":
                case "inverted":
                    Realm(id == "inverted", step);
                    break;
                case SkillIds.Heart:
                    Hearts(step);
                    break;
                case SkillIds.Bolt:
                case SkillIds.TripleBolt:
                    Bolts(id == SkillIds.TripleBolt, step);
                    break;
                case SkillIds.Veil:
                case SkillIds.GreaterVeil:
                    Veil(id == SkillIds.GreaterVeil, step);
                    break;
                default:
                    Movement(id == "dash" ? SkillIds.Swift : id, step);
                    break;
            }
            HideUnused();
        }

        // Keep the two backdrop layers. Reuse the same Images for the moving scene.
        public void Preview(string id, int step, float seconds, float secondJump, float release)
        {
            _used = 2;
            _tick = Mathf.FloorToInt(60 * seconds);
            float t = Mathf.Clamp01(seconds / 1.5f);
            switch (id)
            {
                case "left":
                case "right":
                case "pause":
                    Platform(300, 40, 560);
                    bool left = id == "left";
                    float walk = Mathf.Clamp01(Mathf.Min(seconds, release) / 1.5f);
                    bool walking = seconds < release && walk < 1 && id != "pause";
                    var hero = Hero(id == "pause" ? 300 : Mathf.Lerp(90, 510, left ? 1 - walk : walk),
                        40, walking ? TalaAnim.Run : TalaAnim.Idle);
                    if (left) hero.rectTransform.localScale = new Vector3(-1, 1, 1);
                    if (id == "pause") Figure(TouchControls.HudSprite("Pause"), 300, 141, 58);
                    break;
                case "down":
                    Platform(300, 120, 260);
                    Platform(300, 24, 480);
                    float fall = Mathf.Clamp01(seconds / .7f);
                    Hero(300, 120 - 96 * fall * fall, fall < 1 ? TalaAnim.Fall : TalaAnim.Land);
                    break;
                case "jump":
                case SkillIds.DoubleJump:
                    JumpPreview(id == SkillIds.DoubleJump, seconds, secondJump, release);
                    break;
                case SkillIds.Glide:
                    Platform(82, 101, 164);
                    Platform(501, 25, 194);
                    float drop = Mathf.Max(0, seconds - Mathf.Max(.32f, release));
                    float y = 101 + 13 * Mathf.Sin(Mathf.PI * Mathf.Min(t * 2, 1)) -
                        76 * Mathf.Clamp01((t - .36f) / .64f) - 320 * drop * drop;
                    float x = Mathf.Lerp(98, 498, t);
                    // A missed ledge must not teleport the falling character back onto it.
                    float edgeTime = (404 - 98) * 1.5f / 400;
                    float earlyDrop = Mathf.Max(0, edgeTime - Mathf.Max(.32f, release));
                    bool landing = x >= 404 && y <= 25 && 320 * earlyDrop * earlyDrop < 28;
                    bool wings = seconds >= .38f && seconds < release && !landing;
                    if (wings) Figure(_art.glideWings, x, y + 41, 67);
                    Hero(x, landing ? 25 : y, landing ? TalaAnim.Land : wings ? TalaAnim.Glide :
                        seconds < .38f ? TalaAnim.JumpRise : TalaAnim.Fall);
                    break;
                case "dash":
                case SkillIds.Swift:
                    Platform(95, 37, 190);
                    Platform(505, 37, 190);
                    float dash = Mathf.SmoothStep(100, 500, seconds / .65f);
                    for (int i = 1; i <= 4; i++)
                        if (dash > 100 + i * 36 && seconds < .8f)
                            Hero(dash - i * 36, 37, TalaAnim.Dash, (.8f - seconds) * (1 - .18f * i));
                    Hero(dash, 37, dash < 500 ? TalaAnim.Dash : TalaAnim.Idle);
                    break;
                case "ward":
                    Platform(300, 30, 550);
                    Hero(235, 30, seconds < .65f ? TalaAnim.Ward : TalaAnim.Idle);
                    Figure(Pieces.tikbalang.main.sprite, 340 + 100 * Mathf.Clamp01(seconds * 2), 80, 100, 1, -12);
                    Figure(_art.ui.GuideWard, 235, 72, 70 + 200 * Mathf.Min(seconds * 2, 1), Mathf.Clamp01(1 - seconds));
                    break;
                case SkillIds.Veil:
                case SkillIds.GreaterVeil:
                    Veil(id == SkillIds.GreaterVeil, step, t);
                    break;
                case SkillIds.Bolt:
                case SkillIds.TripleBolt:
                    BoltPreview(id == SkillIds.TripleBolt, seconds);
                    break;
                case SkillIds.Heart:
                    Hearts(step, t);
                    break;
                case "spirit" when step == 2:
                    Platform(97, 26, 166);
                    Hero(45 + t * 98, 26, TalaAnim.Run).color = new Color32(12, 6, 23, 235);
                    Platform(290, 68, 164, LedgeKind.Spirit);
                    Platform(502, 97, 160, LedgeKind.Spirit);
                    Figure(Pieces.lantern.main.sprite, 530, 143, 62);
                    Hero(270 + 210 * t, 68 + 29 * t + 136 * t * (1 - t),
                        t == 1 ? TalaAnim.Land : t < .5f ? TalaAnim.JumpRise : TalaAnim.Fall);
                    break;
                case "spirit":
                case "inverted":
                    DoorPreview(id == "inverted", step == 2, t);
                    break;
            }
            HideUnused();
        }

        void JumpPreview(bool twice, float seconds, float second, float release)
        {
            Platform(129, 25, 230);
            Platform(495, twice ? 96 : 25, 200);
            float t = Mathf.Clamp01(seconds);
            float height = twice ? 66 : Mathf.Lerp(40, 90, release / .35f);
            float feet = 25 + 4 * height * t * (1 - t);
            float x = twice ? 95 + 92 * t : 95 + 400 * t;
            if (twice && seconds >= second)
            {
                t = Mathf.Clamp01((seconds - second) / .95f);
                float start = 25 + 4 * height * second * (1 - second);
                feet = Mathf.Lerp(start, 96, t) + 116 * t * (1 - t);
                x = Mathf.Lerp(95 + 92 * second, 495, t);
            }
            Hero(x, feet, t == 1 ? TalaAnim.Land : t < .5f ? TalaAnim.JumpRise : TalaAnim.Fall);
        }

        void BoltPreview(bool spread, float seconds)
        {
            float t = Mathf.Clamp01(seconds / .8f);
            Platform(300, 28, 550);
            Hero(95, 28, t < 1 ? TalaAnim.Bolt : TalaAnim.Idle);
            if (spread) Figure(Pieces.tikbalang.main.sprite, 502, 78, 100, 1, t == 1 ? -15 : 0);
            else DrawSprite(t == 1 ? Pieces.thorns.states[1] : Pieces.thorns.main.sprite, 489, 100, 43, 146);
            if (t == 1) return;
            float x = 140 + 330 * t;
            int rays = spread ? 1 : 0;
            for (int i = -rays; i <= rays; i++)
                Figure(Pieces.bolt.main.sprite, x, 80 + i * (x - 140) * .22f, 24, 1, i * 12);
        }

        void DoorPreview(bool inverted, bool returning, float t)
        {
            bool ceiling = inverted && (returning ? t < .5f : t >= .5f);
            bool arriving = t >= .5f;
            Platform(300, ceiling ? 180 : 26, 510, ceiling ? LedgeKind.Inverted :
                arriving && !returning ? LedgeKind.Spirit : LedgeKind.Wood);
            var door = returning ? Pieces.doorHome : inverted ? Pieces.doorInverted : Pieces.doorSpirit;
            var frame = Figure(door.main.sprite, 300, ceiling ? 94 : 90, 129);
            if (ceiling) frame.rectTransform.localScale = new Vector3(1, -1, 1);
            Hero(300 + Mathf.Max(0, t - .6f) * 390, ceiling ? 158 : 26,
                arriving ? TalaAnim.Run : TalaAnim.Door, Mathf.Clamp01(Mathf.Abs(t - .5f) * 4), ceiling);
        }

        void HideUnused()
        {
            for (int i = _used; i < _images.Count; i++) _images[i].enabled = false;
        }

        void Realm(bool inverted, int step)
        {
            var door = inverted ? Pieces.doorInverted : Pieces.doorSpirit;
            if (step == 1)
            {
                Platform(300, 29, 510);
                Figure(door.main.sprite, 397, 101, 146);
                Hero(161, 29, TalaAnim.Run);
                Arrow(218, 65, 314, 65);
            }
            else if (inverted)
            {
                Platform(101, 26, 165);
                Hero(93, 26, TalaAnim.Idle, 0.52f);
                Platform(292, 180, 153, LedgeKind.Inverted);
                Arrow(163, 48, 208, 145);
                Hero(286, 158, TalaAnim.Run, inverted: true);
                Platform(496, 180, 164);
                Figure(Pieces.doorHome.main.sprite, 496, 101, 115).rectTransform.localScale = new Vector3(1, -1, 1);
                Arrow(338, 128, 423, 128, -50);
            }
            else
            {
                Platform(97, 26, 166);
                Hero(82, 26, TalaAnim.Run).color = new Color32(12, 6, 23, 235);
                Platform(290, 68, 164, LedgeKind.Spirit);
                Hero(281, 68, TalaAnim.Run);
                Platform(502, 97, 160, LedgeKind.Spirit);
                Figure(Pieces.lantern.main.sprite, 504, 143, 62);
                Arrow(334, 113, 442, 123, 39);
            }
        }

        void Movement(string id, int step)
        {
            bool dash = id == SkillIds.Swift, glide = id == SkillIds.Glide;
            float start = glide ? 110 : 27;
            float finish = dash || glide ? 27 : 104;
            Platform(82, start, 164);
            Platform(515, finish, 170);
            Hero(103, start, TalaAnim.Run, step == 1 ? 1 : 0.38f);
            Hero(495, finish, TalaAnim.Land, step == 3 ? 1 : 0.42f);
            if (dash)
            {
                for (int i = 0; i < 3; i++) Hero(194 + i * 36, 43, TalaAnim.Dash, 0.16f + i * 0.15f);
                Hero(309, 43, TalaAnim.Dash);
                Arrow(372, 77, 441, 77);
            }
            else if (glide)
            {
                Figure(_art.glideWings, 297, 132, 78);
                Hero(299, 81, TalaAnim.Glide);
                Arrow(157, 145, 224, 140, 10);
                Arrow(372, 109, 445, 76);
            }
            else
            {
                Arrow(153, 60, 246, 94, 37);
                Hero(293, 70, TalaAnim.JumpRise);
                Arrow(339, 113, 444, 141, 38);
            }
        }

        void Veil(bool greater, int step, float progress = -1)
        {
            Platform(300, 26, 550);
            int count = greater ? 5 : 3;
            for (int i = 0; i < count; i++)
                DrawSprite(Pieces.spike.main.sprite, 300 + (i - count / 2) * 68, 36, 68, 21);
            if (progress >= 0)
            {
                float pos = 83 + progress * 434;
                Hero(pos, 26, progress == 1 ? TalaAnim.Idle : TalaAnim.Run);
                Figure(_art.ui.GuideVeil, pos, 63, 118, 1 - Mathf.InverseLerp(.87f, 1, progress));
                return;
            }
            float x = step == 1 ? 95 : step == 3 ? 505 : 300;
            Hero(x, 43, TalaAnim.Run);
            Figure(_art.ui.GuideVeil, x, 81, 124, step == 3 ? 0.38f : 1);
            if (x < 450) Arrow(x + 82, 83, 493, 83);
            else Arrow(140, 83, 403, 83);
        }

        void Bolts(bool spread, int step)
        {
            Platform(300, 28, 550);
            Hero(95, 28, step == 1 ? TalaAnim.Idle : TalaAnim.Bolt);
            if (spread) Figure(Pieces.tikbalang.main.sprite, 502, 78, 100);
            else DrawSprite((step == 3 ? Pieces.thorns.states[1] : Pieces.thorns.main.sprite), 489, 100, 43, 146);
            if (step == 1 || (!spread && step == 3)) Arrow(172, 69, 435, 69);
            else
            {
                int rays = spread ? 1 : 0;
                for (int i = -rays; i <= rays; i++)
                {
                    float x = step == 3 ? 403 : 310;
                    Figure(Pieces.bolt.main.sprite, x, 77 + i * (x - 140) * 0.22f, 24, 1, i * 12);
                }
            }
        }

        void Hearts(int step, float progress = 1)
        {
            Platform(97, 33, 149);
            Hero(98, 33, TalaAnim.Idle);
            var theme = UiKit.Theme;
            for (int i = 0; i < 4; i++) Figure(theme.heartFull, 225 + i * 63, 94, 48);
            Arrow(457, 94, 490, 94);
            bool full = (progress >= .3f) != (step == 2);
            Figure(full ? theme.heartFull : theme.heartEmpty, 540, 94, 64 + 15 * Mathf.Sin(Mathf.PI * progress));
        }
    }
}
