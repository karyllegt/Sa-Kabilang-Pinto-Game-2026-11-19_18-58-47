using UnityEngine;

namespace Skp.UI
{
    /// <summary>Pause menu. Back resumes.</summary>
    public class PauseScreen : UiScreen
    {
        public PixelButton resume, settings, toLantern, restart, quit;

        public override void Open()
        {
            ClearPickers();
            base.Open();
            SelectPicker(resume);
        }

        void ClearPickers()
        {
            foreach (var item in new[] { resume, settings, toLantern, restart, quit })
                if (item != null) item.ClearInteractionVisual();
        }

        internal void SelectPicker(PixelButton selected)
        {
            if (selected == null || (selected != resume && selected != settings &&
                selected != toLantern && selected != restart && selected != quit)) return;
            // Touch cancellation can leave a previous row pressed without a pointer-up event.
            // The pause menu has one picker, including after reopening a nested screen.
            foreach (var item in new[] { resume, settings, toLantern, restart, quit })
                if (item != null && item != selected) item.ClearInteractionVisual();
            selected.SetHighlighted(true);
        }

        public static PauseScreen Build(Transform parent)
        {
            var th = UiKit.Theme;
            var root = ScreenParts.FullScreen(parent, "PauseScreen");
            var s = root.gameObject.AddComponent<PauseScreen>();
            var v = ScreenParts.ModalBox(root, 300, 6);
            UiKit.Text(v.transform, "Title", Loc.Get("pause.title"), th.headingSize, th.gold);
            PixelButton B(string key) => UiKit.Button(v.transform, key, Loc.Get(key), new Vector2(252, UiKit.MinTarget));
            s.resume = B("pause.resume");
            s.settings = B("pause.settings");
            s.toLantern = B("pause.lantern");
            s.restart = B("pause.restart");
            s.quit = B("pause.quit");
            s.firstSelected = s.resume;
            root.gameObject.SetActive(false);
            return s;
        }

        public override bool OnBack() { resume.Press(); return true; }
    }
}
