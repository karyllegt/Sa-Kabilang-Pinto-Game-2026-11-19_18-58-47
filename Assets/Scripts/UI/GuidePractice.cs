using Skp.Core;
using Skp.Save;
using Skp.Skills;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Skp.UI
{
    // A local preview only. Never send virtual gamepad input to the paused level.
    public sealed class GuidePractice : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
    {
        public RectTransform Strip { get; private set; }
        public Image Face { get; private set; }
        public bool Playing { get; private set; }
        RectTransform _rim;
        GuidePicture _picture;
        TextMeshProUGUI _prompt, _caption;
        string _id, _instruction;
        bool _boy, _held;
        int _step;
        float _time, _secondJump, _release;
        int? _pointer;
        static readonly Vector2 Center = Vector2.one * .5f;

        internal static GuidePractice Build(Transform parent)
        {
            var strip = UiKit.Rect(parent, "Practice");
            var brass = new Color32(156, 119, 83, 255);
            var rim = UiKit.Fill(strip, "Illustration border", brass).rectTransform;
            var card = UiKit.Fill(strip, "Try button", brass);
            var practice = card.gameObject.AddComponent<GuidePractice>();
            practice.Strip = strip;
            practice._rim = rim;
            practice._picture = new GuidePicture(rim);
            var well = UiKit.Fill(card.transform, "Inset", new Color32(19, 9, 31, 255));
            UiKit.Stretch(well.rectTransform, 1, 1, 1, 1);
            practice.Face = UiKit.Picture(card.transform, "HUD button", null, Vector2.one * 104);
            UiKit.Place(practice.Face.rectTransform, Center, Center, Vector2.zero, Vector2.one * 104);
            var font = Resources.Load<TMP_FontAsset>("Fonts/Alegreya SDF");
            TextMeshProUGUI Label(string name, float y, float size, Color color)
            {
                var label = UiKit.Label(card.transform, name, "", size, color, TextAlignmentOptions.Center, false);
                UiKit.Place(label.rectTransform, Center, Center, Vector2.up * y, new Vector2(120, 34));
                if (font != null) label.font = font;
                label.fontStyle = FontStyles.Bold;
                label.enableAutoSizing = true;
                label.fontSizeMin = 10;
                label.fontSizeMax = size;
                return label;
            }
            practice._prompt = Label("Gesture", 71, 16, new Color32(165, 232, 207, 255));
            practice._caption = Label("Action", -71, 21, new Color32(250, 218, 158, 255));
            // Catch the entire card, including its labels, so a tap cannot skip the guide.
            card.raycastTarget = true;
            return practice;
        }

        public static string ActionFor(string id, int step) => id switch
        {
            SkillIds.DoubleJump or SkillIds.Glide or "jump" => "Jump",
            SkillIds.Veil or SkillIds.GreaterVeil => "Veil",
            SkillIds.Bolt or SkillIds.TripleBolt => "Bolt",
            SkillIds.Swift or "dash" => "Dash",
            "spirit" when step == 2 => "Jump",
            "spirit" or "inverted" => "Door",
            "ward" => "Ward",
            "left" => "Left",
            "right" => "Right",
            "down" => "Down",
            "pause" => "Pause",
            _ => null
        };

        internal static string Highlight(string text, string id, int step)
        {
            var action = ActionFor(id, step);
            if (action == null || string.IsNullOrEmpty(text)) return text;
            string phrase = action.ToUpperInvariant() + " button";
            return text.Replace(phrase, $"<b><color=#FADA9E>{phrase}</color></b>");
        }

        internal void Show(string id, int step, bool boy)
        {
            _id = id;
            _step = step;
            _boy = boy;
            _pointer = null;
            _held = Playing = false;
            string action = ActionFor(id, step);
            bool left = System.Enum.TryParse(action, out TouchHudButton control) && TouchControls.IsDirection(control);
            if (GameRoot.Instance?.Settings?.Data.leftHanded == true) left = !left;
            float side = left ? -1 : 1;
            UiKit.Place(_rim, Center, Center, Vector2.right * (-70 * side), new Vector2(602, 192));
            UiKit.Place((RectTransform)transform, Center, Center, Vector2.right * (308 * side), new Vector2(126, 192));
            Face.sprite = action == null ? UiKit.Theme.heartFull : TouchControls.HudSprite(action);
            Face.rectTransform.localScale = Vector3.one;
            _caption.text = action?.ToUpperInvariant() ?? "+1 HP";
            _instruction = Loc.Get(action == null ? "guide.auto" :
                id is SkillIds.Glide or "left" or "right" ? "guide.hold" : "guide.tap");
            _prompt.text = _instruction;
            _picture.Draw(id, step, boy);
            if (id == SkillIds.Heart) StartPreview();
        }

        void StartPreview()
        {
            Playing = true;
            _time = 0;
            _release = _secondJump = float.PositiveInfinity;
            Render();
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (_pointer.HasValue || e.button != PointerEventData.InputButton.Left || _id == SkillIds.Heart) return;
            _pointer = e.pointerId;
            _held = true;
            Face.rectTransform.localScale = Vector3.one * .91f;
            if (_id == SkillIds.DoubleJump && Playing && _time < 1 && float.IsInfinity(_secondJump))
            {
                _secondJump = Mathf.Clamp(_time, .25f, .85f);
                _prompt.text = _instruction;
                return;
            }
            StartPreview();
            if (_id == SkillIds.DoubleJump) _prompt.text = Loc.Get("guide.again");
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (_pointer != e.pointerId) return;
            _pointer = null;
            _held = false;
            _release = _time;
            Face.rectTransform.localScale = Vector3.one;
        }

        // DialogBox handles background clicks as Next. Consume preview clicks here.
        public void OnPointerClick(PointerEventData e) => e.Use();

        void Render() => _picture.Preview(_id, _step, _time, _secondJump, _release);

        void Update()
        {
            if (!Playing) return;
            _time += Time.unscaledDeltaTime;
            if (_time >= 1 && _id == SkillIds.DoubleJump) _prompt.text = _instruction;
            if (_id == SkillIds.Glide && _held && _time >= 1.25f) _prompt.text = Loc.Get("guide.release");
            if (_time < 1.85f) Render();
            else if (!_held && _time > 2.35f)
            {
                Playing = false;
                _prompt.text = _instruction;
                _picture.Draw(_id, _step, _boy);
            }
        }
    }
}
