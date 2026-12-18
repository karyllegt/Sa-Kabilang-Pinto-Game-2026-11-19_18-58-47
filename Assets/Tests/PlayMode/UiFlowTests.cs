using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Skp.Core;
using Skp.Levels;
using Skp.Player;
using Skp.Save;
using Skp.Skills;
using Skp.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Skp.Tests
{
    /// <summary>
    /// M5 flows in the real scenes: Boot to Title to Map (Lola's first meeting once), entering a level (intro,
    /// wipe, play), Level Clear and the token walking on, double Enter, locked nodes, Back/Escape everywhere,
    /// wipes blocking input, pause freezing play, and Game Over (Retry, Map). Any error log fails a test.
    /// </summary>
    public class UiFlowTests
    {
        string _dir;
        SaveService _save;
        Keyboard _kb;
        InputSettings.BackgroundBehavior _bg;
        InputSettings.EditorInputBehaviorInPlayMode _editorInput;

        GameRoot Root => GameRoot.Instance;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "skp_ui_flow_" + System.Guid.NewGuid().ToString("N"));
            _save = new SaveService(_dir);
            _save.Load();
            // batch-mode editors have no focused window: let the simulated keyboard through anyway
            _bg = InputSystem.settings.backgroundBehavior;
            _editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            if (_kb != null) { InputSystem.RemoveDevice(_kb); _kb = null; }
            InputSystem.settings.backgroundBehavior = _bg;
            InputSystem.settings.editorInputBehaviorInPlayMode = _editorInput;
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        static IEnumerator WaitFor(System.Func<bool> cond, float timeout = 15f, string what = "condition")
        {
            float t = 0;
            while (!cond() && t < timeout) { t += Time.unscaledDeltaTime; yield return null; }
            Assert.IsTrue(cond(), "timed out waiting for " + what);
        }

        static IEnumerator Seconds(float s)
        {
            float t = 0;
            while (t < s) { t += Time.unscaledDeltaTime; yield return null; }
        }

        IEnumerator Boot(string scene)
        {
            if (Root == null) { SceneManager.LoadScene(SceneNames.Boot); yield return WaitFor(() => Root != null, 5, "GameRoot"); }
            Root.UseSave(_save);
            yield return WaitFor(() => !Root.Loader.IsBusy, 10, "idle loader");
            SceneManager.LoadScene(scene);
            yield return WaitFor(() => SceneManager.GetActiveScene().name == scene, 10, scene);
            yield return null;
        }

        IEnumerator Load(string scene)
        {
            Assert.IsTrue(Root.Loader.Load(scene), "load " + scene);
            yield return WaitFor(() => SceneManager.GetActiveScene().name == scene && !Root.Loader.IsBusy, 10, scene);
            yield return null;
        }

        static IEnumerator Dismiss(DialogBox d)
        {
            float t0 = Time.realtimeSinceStartup;
            while (d.IsOpen && Time.realtimeSinceStartup - t0 < 10f) // the skill box holds taps for a moment
            {
                yield return WaitFor(() => !UiGate.Blocked, 5, "wipe");
                d.Advance();
                yield return null;
            }
            Assert.IsFalse(d.IsOpen, "dialog closed");
        }

        IEnumerator StartLevel(int level, string diff = "standard")
        {
            _save.Data.metLola = true;
            GameSession.Pending = new LevelRequest { Level = level, Difficulty = diff };
            yield return Load(SceneNames.Level);
            var runner = Object.FindAnyObjectByType<LevelRunner>();
            Assert.IsNotNull(runner.Session);
            Assert.IsTrue(runner.ui.dialog.IsOpen, "before-stage dialog");
            yield return Dismiss(runner.ui.dialog);
            yield return WaitFor(() => runner.ui.Playing && !UiGate.Blocked, 5, "play after the wipe");
        }

        static void TryGuideButton(GuidePractice practice)
        {
            var pointer = new PointerEventData(EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(practice.Face.canvas.worldCamera,
                    practice.Face.rectTransform.position)
            };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            Assert.IsNotEmpty(hits, practice.Face.sprite.name);
            var target = hits[0].gameObject;
            Assert.AreSame(practice.gameObject, ExecuteEvents.GetEventHandler<IPointerDownHandler>(target));
            ExecuteEvents.ExecuteHierarchy(target, pointer, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.ExecuteHierarchy(target, pointer, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.ExecuteHierarchy(target, pointer, ExecuteEvents.pointerClickHandler);
            Assert.IsTrue(practice.Playing);
        }

        [UnityTest]
        public IEnumerator MobileGuide_HowToButtonsAndAllPickupPages()
        {
            yield return Boot(SceneNames.Title);
            var flow = Object.FindAnyObjectByType<TitleFlow>();
            flow.title.howToPlay.Press();
            var how = flow.howTo;
            int demos = 0;
            for (int i = 0; i < HowToScreen.Pages; i++)
            {
                how.ShowPage(i);
                yield return null;
                Canvas.ForceUpdateCanvases();
                var action = how.GetComponentInChildren<GuidePractice>();
                if (action == null) continue;
                Assert.IsNotNull(action.Face.sprite);
                TryGuideButton(action);
                Assert.AreEqual(i, how.Page);
                demos++;
            }
            Assert.AreEqual(11, demos);
            how.back.Press();
            _save.Data.metLola = true;
            yield return Load(SceneNames.Map);
            Assert.IsTrue(Object.FindAnyObjectByType<MapController>().Enter());
            yield return WaitFor(() => SceneManager.GetActiveScene().name == SceneNames.Level && !Root.Loader.IsBusy);
            var runner = Object.FindAnyObjectByType<LevelRunner>();
            var dialog = runner.ui.dialog;
            var sim = runner.Session.Sim;
            long tick = sim.Tick;
            int flame = sim.Flame;
            var pages = new List<DialogLine>(RealmTutorial.Pages(0));
            pages.AddRange(RealmTutorial.Pages(2));
            foreach (var id in SkillIds.All) pages.AddRange(SkillTutorial.Pages(SkillLibrary.Find(id)));
            dialog.Show(pages, null, true);
            for (int i = 0; i < pages.Count; i++)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                var line = pages[i];
                var practice = dialog.GetComponentInChildren<GuidePractice>();
                var name = GuidePractice.ActionFor(line.Illustration, line.StepNumber);
                Assert.IsNotNull(practice.Face.sprite);
                Assert.IsFalse(dialog.body.isTextOverflowing, line.Text);
                if (name != null)
                {
                    Assert.AreEqual(name, practice.Face.sprite.name);
                    StringAssert.Contains(name.ToUpperInvariant() + " button", dialog.body.text);
                    TryGuideButton(practice);
                    if (line.Illustration == SkillIds.DoubleJump) TryGuideButton(practice);
                }
                yield return null;
                Assert.AreEqual(i, dialog.LineIndex, line.Text);
                Assert.AreEqual(tick, sim.Tick);
                Assert.AreEqual(flame, sim.Flame);
                dialog.next.Press();
            }
            Assert.IsFalse(dialog.IsOpen);
        }

        IEnumerator PressKey(Key key)
        {
            if (_kb == null) _kb = InputSystem.AddDevice<Keyboard>();
            InputSystem.QueueStateEvent(_kb, new KeyboardState(key));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(_kb, new KeyboardState());
            yield return null;
            yield return null;
        }

        // ---------------------------------------------------------------------------------------------

        [UnityTest]
        public IEnumerator KeyboardPlaysLevelWhileTouchControlsAreVisible()
        {
            yield return Boot(SceneNames.Title);
            var settings = Root.Settings.Data;
            var previousTouch = settings.touch;
            try
            {
                settings.touch = TouchMode.On;
                yield return StartLevel(0);
                var runner = Object.FindAnyObjectByType<LevelRunner>();
                var sim = runner.Session.Sim;
                var touch = runner.ui.touch;
                yield return WaitFor(() => touch.buttons.activeInHierarchy && sim.Grounded, 2, "touch HUD and grounded player");

                _kb = InputSystem.AddDevice<Keyboard>();
                float initialX = sim.Position.x;
                InputSystem.QueueStateEvent(_kb, new KeyboardState(Key.A));
                yield return WaitFor(() => sim.Position.x < initialX - 0.1f, 2, "keyboard movement");
                Assert.IsTrue(touch.buttons.activeInHierarchy);

                bool jumped = false;
                sim.Jumped += () => jumped = true;
                yield return PressKey(Key.Space);
                yield return WaitFor(() => jumped, 2, "keyboard jump");
                Assert.IsTrue(touch.buttons.activeInHierarchy);

                yield return PressKey(Key.Escape);
                Assert.IsTrue(runner.ui.pause.IsOpen, "keyboard pause");
                yield return PressKey(Key.Escape);
                yield return WaitFor(() => !runner.ui.Paused && touch.buttons.activeInHierarchy, 2, "keyboard resume");
            }
            finally
            {
                settings.touch = previousTouch;
            }
        }

        [UnityTest]
        public IEnumerator TouchHudEditorSavesAndRestoresButtonPositions()
        {
            yield return Boot(SceneNames.Title);
            Root.Settings.Data.touch = TouchMode.Off;
            var titleFlow = Object.FindAnyObjectByType<TitleFlow>();
            titleFlow.title.settings.Press();
            yield return null;
            Canvas.ForceUpdateCanvases();
            var entryRect = (RectTransform)titleFlow.settings.EditHud.transform;
            var entryRaycaster = entryRect.GetComponentInParent<GraphicRaycaster>();
            var entryTap = new PointerEventData(EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(entryRaycaster.eventCamera,
                    entryRect.TransformPoint(entryRect.rect.center)),
            };
            var entryHits = new System.Collections.Generic.List<RaycastResult>();
            EventSystem.current.RaycastAll(entryTap, entryHits);
            Assert.IsNotEmpty(entryHits);
            Assert.AreSame(entryRect.gameObject, ExecuteEvents.GetEventHandler<IPointerClickHandler>(entryHits[0].gameObject));
            titleFlow.settings.EditHud.Press();
            Assert.IsInstanceOf<TouchHudEditor>(UiNavigator.Top, "the title settings can edit a layout with touch off");
            yield return null;
            Canvas.ForceUpdateCanvases();
            var editorBack = (RectTransform)UiNavigator.Top.transform.Find("Back");
            Assert.AreEqual("BackArrowBrass", editorBack.GetComponent<PixelButton>().frame.sprite.name);
            entryTap.position = RectTransformUtility.WorldToScreenPoint(entryRaycaster.eventCamera,
                editorBack.TransformPoint(editorBack.rect.center));
            EventSystem.current.RaycastAll(entryTap, entryHits);
            Assert.IsNotEmpty(entryHits);
            Assert.AreSame(editorBack.gameObject, ExecuteEvents.GetEventHandler<IPointerClickHandler>(entryHits[0].gameObject));
            var draftSize = UiNavigator.Top.transform.Find("Appearance/Size/Slider").GetComponent<Slider>();
            draftSize.value = draftSize.maxValue;
            ExecuteEvents.Execute(editorBack.gameObject, entryTap, ExecuteEvents.pointerClickHandler);
            Assert.AreSame(titleFlow.settings, UiNavigator.Top);
            Assert.AreEqual(75, Root.Settings.Data.obsidianHud.jump.SizePercent);
            titleFlow.settings.EditHud.Press();
            PressTool((TouchHudEditor)UiNavigator.Top, "Save");
            Assert.AreSame(titleFlow.settings, UiNavigator.Top);
            Assert.AreEqual(TouchMode.Off, Root.Settings.Data.touch);
            titleFlow.settings.back.Press();
            Assert.AreSame(titleFlow.title, UiNavigator.Top);

            Root.Settings.Data.touch = TouchMode.On;
            yield return StartLevel(0);
            var ui = Object.FindAnyObjectByType<LevelRunner>().ui;
            var liveJump = (RectTransform)ui.touch.buttons.transform.Find("Jump");

            TouchHudEditor OpenEditor()
            {
                ui.Pause();
                Assert.IsNull(ui.pause.transform.Find("Edit HUD"));
                if (ui.pause.IsOpen) ui.pause.settings.Press();
                Assert.AreSame(ui.settings, UiNavigator.Top);
                Assert.IsTrue(ui.settings.EditHud.gameObject.activeInHierarchy);
                ui.settings.EditHud.Press();
                Canvas.ForceUpdateCanvases();
                Assert.IsTrue(ui.Paused);
                Assert.IsFalse(ui.touch.buttons.activeInHierarchy, "editing does not activate gameplay input");
                Assert.IsInstanceOf<TouchHudEditor>(UiNavigator.Top);
                return (TouchHudEditor)UiNavigator.Top;
            }

            var editor = OpenEditor();
            var preview = (RectTransform)editor.transform.Find("Safe Area Preview");
            Assert.IsNotNull(ui.settings.GetComponentsInChildren<Image>(true)
                .FirstOrDefault(image => image.name == "Panel_9Slice" && image.gameObject.activeSelf),
                "Settings retains its original panel artwork");
            Assert.IsNotNull(editor.transform.Find("Settings heading/Woven divider"));
            var reset = editor.transform.Find("Toolbar/Reset").GetComponent<PixelButton>();
            var cancel = editor.transform.Find("Toolbar/Cancel").GetComponent<PixelButton>();
            var save = editor.transform.Find("Toolbar/Save").GetComponent<PixelButton>();
            Assert.AreEqual(0f, reset.frame.color.a);
            Assert.AreEqual(0f, cancel.frame.color.a);
            Assert.IsFalse(reset.transform.Find("BrassInlay").gameObject.activeSelf);
            Assert.IsFalse(cancel.transform.Find("BrassInlay").gameObject.activeSelf);
            Assert.AreEqual("Save", save.frame.sprite.name);
            Assert.IsFalse(save.label.gameObject.activeSelf);
            Assert.AreEqual("Pause", preview.Find("Pause").GetComponent<Image>().sprite.name);
            Assert.AreEqual("Pause", ui.hud.pause.frame.sprite.name);
            foreach (var action in new[] { reset, cancel })
            {
                Assert.AreSame(ui.settings.EditHud.label.font, action.label.font);
                Assert.AreEqual(ui.settings.EditHud.label.fontStyle, action.label.fontStyle);
                Assert.AreEqual(ui.settings.EditHud.label.characterSpacing, action.label.characterSpacing);
            }
            Assert.AreEqual("Selected_Button_Blank", ui.settings.EditHud.frame.sprite.name);
            Assert.IsNotNull(ui.settings.EditHud.transform.Find("Action arrow"));
            Assert.AreEqual("Panel_9Slice", ui.settings.EditHud.transform.parent.parent.name);
            Assert.AreEqual(Loc.Get("settings.hudHint"), ui.settings.EditHud.transform.parent
                .Find("Touch layout description").GetComponent<TMPro.TextMeshProUGUI>().text);
            var scenery = editor.transform.Find("Gameplay preview/Scenery window/Level scenery").GetComponent<Image>();
            Assert.AreSame(Object.FindAnyObjectByType<LevelRunner>().backdrop.sprite, scenery.sprite);
            Assert.IsNotNull(preview.Find("Safe area guide"));
            var jump = (RectTransform)preview.Find("Jump");
            var ward = (RectTransform)preview.Find("Ward");
            var door = (RectTransform)preview.Find("Door");
            var liveDoor = (RectTransform)ui.touch.door.transform;
            Assert.IsNotNull(door.Find("Round face"));
            Assert.AreEqual(new Vector2(135, 207), door.anchoredPosition);
            Assert.AreEqual(new Vector2(-135, 94), jump.anchoredPosition);
            Assert.AreEqual(117, jump.rect.width, 0.01f);
            Assert.AreEqual(57, door.rect.width, 0.01f);
            Assert.AreEqual(54, ward.rect.width, 0.01f);
            foreach (var slot in ui.touch.slots)
            {
                var sample = (RectTransform)preview.Find(slot.rect.name);
                Assert.AreEqual(slot.rect.anchoredPosition, sample.anchoredPosition);
                Assert.AreEqual(slot.rect.sizeDelta, sample.sizeDelta);
                float expectedAlpha = sample.name is "Jump" or "Door" or "Left" or "Right" or "Down" ? .8f : 1f;
                Assert.AreEqual(expectedAlpha, sample.GetComponent<CanvasGroup>().alpha, .001f, sample.name);
                Assert.AreEqual(expectedAlpha, slot.rect.GetComponent<CanvasGroup>().alpha, .001f, slot.rect.name);
                Assert.AreSame(slot.rect.Find("Round face").GetComponent<Image>().sprite, sample.Find("Round face").GetComponent<Image>().sprite);
            }
            Assert.IsTrue(preview.Find("Veil").gameObject.activeInHierarchy, "locked skills can be placed in advance");
            Assert.IsNull(jump.GetComponent<OnScreenButton>(), "the preview never sends gameplay input");
            PressTool(editor, "Save");
            Assert.IsFalse(Root.Settings.Data.obsidianHud.jump.customized, "saving defaults does not pin an untouched button");

            editor = OpenEditor();
            DragHudButton(jump, ward.localPosition);
            PressTool(editor, "Save");
            Assert.IsTrue(editor.IsOpen, "an overlapping layout stays in the editor");
            Assert.AreEqual(Vector2.right, liveJump.anchorMin, "unsaved positions never move the live button");

            DragHudButton(jump, preview.rect.min - Vector2.one * 100f);
            Assert.AreEqual(Vector2.zero, jump.anchorMin, "dragging past the safe area clamps to its edge");
            var desired = new Vector2(0.45f, 0.16f);
            var target = preview.rect.min + jump.rect.size * 0.5f + Vector2.Scale(preview.rect.size - jump.rect.size, desired);
            DragHudButton(jump, target);
            var desiredDoor = new Vector2(0.68f, 0.72f);
            var doorTarget = preview.rect.min + door.rect.size * 0.5f + Vector2.Scale(preview.rect.size - door.rect.size, desiredDoor);
            DragHudButton(door, doorTarget);
            var sizeSlider = editor.transform.Find("Appearance/Size/Slider").GetComponent<Slider>();
            var opacitySlider = editor.transform.Find("Appearance/Opacity/Slider").GetComponent<Slider>();
            sizeSlider.value = 125;
            opacitySlider.value = 45;
            Assert.AreEqual("Door size", sizeSlider.transform.parent.Find("Label").GetComponent<TMPro.TMP_Text>().text);
            Assert.AreEqual(door.anchoredPosition, ((RectTransform)preview.Find("Selected button outline")).anchoredPosition);
            Assert.AreEqual("Opacity", opacitySlider.transform.parent.Find("Label").GetComponent<TMPro.TMP_Text>().text);
            Assert.AreEqual(sizeSlider.normalizedValue, sizeSlider.fillRect.anchorMax.x, 0.001f);
            Assert.AreEqual(opacitySlider.normalizedValue, opacitySlider.fillRect.anchorMax.x, 0.001f);
            Assert.AreEqual(95, door.rect.width, 0.01f);
            Assert.AreEqual(0.45f, door.GetComponent<CanvasGroup>().alpha, 0.001f);
            Assert.AreEqual(liveJump.rect.width, jump.rect.width, 0.01f, "appearance changes affect only the selected button");
            Assert.AreEqual(57, liveDoor.rect.width, 0.01f, "unsaved changes stay in the preview");
            PressTool(editor, "Save");
            Assert.AreSame(ui.settings, UiNavigator.Top);
            var savedLayout = new SettingsStore(Root.Settings.Directory).Load().obsidianHud;
            var saved = savedLayout.jump;
            Assert.IsTrue(saved.customized);
            Assert.Less(Vector2.Distance(saved.position, desired), 0.002f);
            Assert.Less(Vector2.Distance(saved.position, liveJump.anchorMin), 0.001f);
            Assert.IsTrue(savedLayout.door.customized);
            Assert.Less(Vector2.Distance(savedLayout.door.position, desiredDoor), 0.002f);
            Assert.Less(Vector2.Distance(savedLayout.door.position, liveDoor.anchorMin), 0.001f);
            Assert.AreEqual(125, savedLayout.door.SizePercent);
            Assert.AreEqual(45, savedLayout.door.OpacityPercent);
            Assert.AreEqual(95, liveDoor.rect.width, 0.01f);
            Assert.AreEqual(0.45f, liveDoor.GetComponent<CanvasGroup>().alpha, 0.001f);
            Root.Settings.Data.leftHanded = true;
            Root.Settings.Save();
            Assert.AreEqual(1f - saved.position.x, liveJump.anchorMin.x, 0.001f);
            Assert.AreEqual(1f - savedLayout.door.position.x, liveDoor.anchorMin.x, 0.001f);
            Root.Settings.Data.leftHanded = false;
            Root.Settings.Save();

            ui.settings.back.Press();
            Assert.AreSame(ui.pause, UiNavigator.Top);
            ui.Resume();
            yield return WaitFor(() => ui.touch.buttons.activeInHierarchy, 2f, "customized controls in gameplay");
            yield return null;
            Canvas.ForceUpdateCanvases();
            var touchRaycaster = ui.touch.GetComponent<GraphicRaycaster>();
            var pointer = new PointerEventData(EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(touchRaycaster.eventCamera, liveJump.TransformPoint(liveJump.rect.center)),
            };
            var hits = new System.Collections.Generic.List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            Assert.AreSame(liveJump.gameObject, ExecuteEvents.GetEventHandler<IPointerDownHandler>(hits.FirstOrDefault().gameObject),
                "a relocated button receives taps. Hits " + string.Join(", ", hits.Select(hit => hit.gameObject.name)));

            yield return StartLevel(1);
            ui = Object.FindAnyObjectByType<LevelRunner>().ui;
            liveJump = (RectTransform)ui.touch.buttons.transform.Find("Jump");
            liveDoor = (RectTransform)ui.touch.door.transform;
            Assert.Less(Vector2.Distance(saved.position, liveJump.anchorMin), 0.001f, "the layout survives a level change");
            Assert.Less(Vector2.Distance(savedLayout.door.position, liveDoor.anchorMin), 0.001f);
            ui.touch.SetPlaying(true, true);
            Assert.IsTrue(liveDoor.gameObject.activeInHierarchy, "the customized Door shows in range");
            ui.touch.SetPlaying(true, false);
            Assert.IsTrue(liveDoor.gameObject.activeInHierarchy, "Up remains visible out of range");

            Root.Settings.Data.obsidianHud.Set(TouchHudButton.Jump, Vector2.up);
            Root.Settings.Data.leftHanded = true;
            Root.Settings.Save();
            yield return WaitFor(() => ui.touch.buttons.activeInHierarchy, 2f);
            yield return null;
            Canvas.ForceUpdateCanvases();
            var pauseRect = (RectTransform)ui.hud.pause.transform;
            pointer.position = RectTransformUtility.WorldToScreenPoint(null, pauseRect.TransformPoint(pauseRect.rect.center));
            hits.Clear();
            EventSystem.current.RaycastAll(pointer, hits);
            Assert.AreSame(pauseRect.gameObject, ExecuteEvents.GetEventHandler<IPointerDownHandler>(hits.FirstOrDefault().gameObject),
                "a mirrored custom layout cannot block the pause button");
            Root.Settings.Data.obsidianHud.Set(TouchHudButton.Jump, saved.position);
            Root.Settings.Data.leftHanded = false;
            Root.Settings.Save();

            editor = OpenEditor();
            PressTool(editor, "Reset");
            Assert.IsTrue(UiNavigator.Back(), "Back cancels the draft");
            Assert.Less(Vector2.Distance(saved.position, liveJump.anchorMin), 0.001f);
            editor = OpenEditor();
            PressTool(editor, "Reset");
            PressTool(editor, "Save");
            Assert.AreEqual(Vector2.right, liveJump.anchorMin);
            Assert.AreEqual(Vector2.zero, liveDoor.anchorMin);
            Assert.AreEqual(57, liveDoor.rect.width, 0.01f);
            Assert.AreEqual(.8f, liveDoor.GetComponent<CanvasGroup>().alpha, 0.001f);
            var resetLayout = new SettingsStore(Root.Settings.Directory).Load().obsidianHud;
            Assert.IsFalse(resetLayout.jump.customized);
            Assert.IsFalse(resetLayout.door.customized);
            Assert.AreEqual(TouchHudLayout.Default, resetLayout);
            Assert.AreEqual(75, resetLayout.door.SizePercent);
            Assert.AreEqual(80, resetLayout.door.OpacityPercent);
        }

        static void PressTool(TouchHudEditor editor, string name) =>
            editor.transform.Find("Toolbar/" + name).GetComponent<PixelButton>().Press();

        static void DragHudButton(RectTransform button, Vector2 center)
        {
            var surface = (RectTransform)button.parent;
            var raycaster = button.GetComponentInParent<GraphicRaycaster>();
            var pointer = new PointerEventData(EventSystem.current)
            {
                button = PointerEventData.InputButton.Left,
                pointerId = 1,
                pointerPressRaycast = new RaycastResult { module = raycaster },
                pressPosition = RectTransformUtility.WorldToScreenPoint(raycaster.eventCamera, button.TransformPoint(button.rect.center)),
                position = RectTransformUtility.WorldToScreenPoint(raycaster.eventCamera, surface.TransformPoint(center)),
            };
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.beginDragHandler);
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.dragHandler);
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.endDragHandler);
        }

        [UnityTest]
        public IEnumerator TouchDirectionsHaveSingleTargetsAndDoorNeverJumps()
        {
            yield return Boot(SceneNames.Title);
            Root.Settings.Data.touch = TouchMode.On;
            yield return StartLevel(0);
            var runner = Object.FindAnyObjectByType<LevelRunner>();
            var sim = runner.Session.Sim;
            var touch = runner.ui.touch;
            var buttons = touch.buttons.transform;
            yield return WaitFor(() => buttons.gameObject.activeInHierarchy, 2, "visible touch controls");
            yield return null;
            var camera = touch.GetComponent<GraphicRaycaster>().eventCamera;
            Canvas.ForceUpdateCanvases();
            Assert.IsNull(buttons.Find("Move Gesture"));
            int jumps = 0, doors = 0;
            sim.Jumped += () => jumps++;
            sim.DoorUsed += _ => doors++;
            PointerEventData Press(string name, int id)
            {
                var rect = (RectTransform)buttons.Find(name);
                var pointer = new PointerEventData(EventSystem.current)
                {
                    pointerId = id,
                    position = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center))
                };
                var hits = new List<RaycastResult>();
                EventSystem.current.RaycastAll(pointer, hits);
                var targets = hits.Select(hit => ExecuteEvents.GetEventHandler<IPointerDownHandler>(hit.gameObject))
                    .Where(go => go != null && go.GetComponent<OnScreenButton>() != null).ToArray();
                CollectionAssert.AreEqual(new[] { rect.gameObject }, targets,
                    name + " at " + pointer.position + " hit " + string.Join(", ", hits.Select(hit => hit.gameObject.name)));
                pointer.pointerPress = ExecuteEvents.ExecuteHierarchy(hits.First().gameObject, pointer, ExecuteEvents.pointerDownHandler);
                Assert.AreSame(rect.gameObject, pointer.pointerPress);
                return pointer;
            }
            void Release(PointerEventData pointer) =>
                ExecuteEvents.Execute(pointer.pointerPress, pointer, ExecuteEvents.pointerUpHandler);

            yield return WaitFor(() => sim.Grounded, 2, "starting floor");
            float x = sim.Position.x;
            var right = Press("Right", 1);
            yield return WaitFor(() => sim.Position.x > x + 0.05f, 2, "move right");
            var jump = Press("Jump", 2);
            yield return WaitFor(() => jumps == 1, 2, "jump while moving");
            Release(jump);
            Release(right);
            var left = Press("Left", 3);
            yield return WaitFor(() => sim.Velocity.x < 0, 2, "move left");
            Release(left);
            yield return WaitFor(() => sim.Grounded, 3, "land");
            var platform = sim.World.Ledges.First(l => l.Kind == LedgeKind.Wood);
            sim.Position = new Vector2(platform.Rect.center.x - sim.Size.x / 2, platform.Rect.yMax);
            sim.Velocity = Vector2.zero;
            yield return WaitFor(() => sim.Standing == platform, 2, "land on ledge");
            var down = Press("Down", 4);
            yield return WaitFor(() => sim.Position.y < platform.Rect.yMax, 2, "drop through ledge");
            Release(down);
            var door = sim.World.Doors.First(d => d.Kind == DoorKind.Enter);
            sim.Position = new Vector2(door.Rect.center.x - sim.Size.x / 2, door.Rect.yMin);
            sim.Velocity = Vector2.zero;
            yield return WaitFor(() => sim.NearDoor >= 0, 2, "in doorway");
            var up = Press("Door", 5);
            yield return WaitFor(() => doors == 1, 2, "enter door");
            Release(up);
            Assert.AreEqual(1, jumps, "only the right-hand Jump button may jump");
        }

        [UnityTest]
        public IEnumerator TouchDashButton_WorksFromLevelOneAlongsideSwipeAndReflectsSwiftCooldown()
        {
            yield return Boot(SceneNames.Title);
            Root.Settings.Data.touch = TouchMode.On;
            yield return StartLevel(0);

            var runner = Object.FindAnyObjectByType<LevelRunner>();
            var ui = runner.ui;
            var dash = (RectTransform)ui.touch.buttons.transform.Find("Dash");
            var swipe = ui.touch.buttons.transform.Find("Dash Gesture").gameObject;
            var dashButton = dash.GetComponent<OnScreenButton>();

            ui.Pause();
            ui.pause.settings.Press();
            Assert.IsTrue(Root.Settings.Data.dashButton);
            ui.settings.EditHud.Press();
            var editor = (TouchHudEditor)UiNavigator.Top;
            var preview = (RectTransform)editor.transform.Find("Safe Area Preview");
            var previewDash = (RectTransform)preview.Find("Dash");
            Assert.IsTrue(previewDash.gameObject.activeInHierarchy);
            Assert.IsNull(previewDash.GetComponent<OnScreenButton>());
            DragHudButton(previewDash, preview.rect.center);
            PressTool(editor, "Save");
            Assert.AreSame(ui.settings, UiNavigator.Top);
            ui.settings.back.Press();
            ui.Resume();
            yield return WaitFor(() => swipe.activeInHierarchy, 2f, "basic swipe dash");
            Assert.IsTrue(dashButton.isActiveAndEnabled);
            Assert.Less(Vector2.Distance(Vector2.one * 0.5f, dash.anchorMin), 0.002f);
            Assert.IsFalse(ui.touch.veil.activeInHierarchy);
            Assert.IsFalse(ui.touch.bolt.activeInHierarchy);
            var sim = runner.Session.Sim;
            var sweep = dash.Find("Cooldown").GetComponent<Image>();
            var timer = dash.Find("Remaining").GetComponent<TMPro.TMP_Text>();
            Assert.IsFalse(sweep.raycastTarget || timer.raycastTarget);
            Assert.IsFalse(sim.Has(SkillIds.Swift));
            int basicTicks = 0;
            foreach (bool upgraded in new[] { false, true })
            {
                if (upgraded) Assert.IsTrue(runner.Session.Skills.Learn(SkillIds.Swift));
                var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
                dashButton.OnPointerDown(pointer);
                yield return WaitFor(() => sweep.enabled && timer.enabled, 2f, "Dash cooldown");
                dashButton.OnPointerUp(pointer);
                Assert.Greater(sim.DashCooldown, 0);
                Assert.Greater(sweep.fillAmount, 0f);
                StringAssert.IsMatch(@"^0\.[1-6]$", timer.text);
                if (!upgraded) basicTicks = sim.DashCooldownDuration;
                else Assert.Less(sim.DashCooldownDuration, basicTicks);
                yield return WaitFor(() => !sweep.enabled && !timer.enabled, 2f, "Dash ready");
                Assert.AreEqual(0, sim.DashCooldown);
            }

            ui.Pause();
            ui.pause.settings.Press();
            ui.settings.dashButton.Press();
            ui.settings.back.Press();
            ui.Resume();
            Assert.IsFalse(new SettingsStore(Root.Settings.Directory).Load().dashButton);
            yield return WaitFor(() => swipe.activeInHierarchy, 2f, "return to swipe dash");
            Assert.IsFalse(dashButton.isActiveAndEnabled);
        }

        [UnityTest]
        public IEnumerator StartupTouchHintPulsesAndLeavesTheDirectionsAndSwipeInteractive()
        {
            yield return Boot(SceneNames.Title);
            // Reset after reaching Title so the previous test's level cannot consume the one-time guide.
            Root.UseSave(_save);
            Root.Settings.Data.touch = TouchMode.On;
            yield return StartLevel(0);

            var touch = Object.FindAnyObjectByType<LevelRunner>().ui.touch;
            var move = (RectTransform)touch.buttons.transform.Find("Right");
            var dash = (RectTransform)touch.buttons.transform.Find("Dash Gesture");
            var note = touch.buttons.transform.Find("Gesture note").GetComponent<CanvasGroup>();
            var noteRect = (RectTransform)note.transform;
            var label = note.GetComponentInChildren<TMPro.TMP_Text>(true);
            Assert.AreEqual(Vector2.one * 0.5f, noteRect.anchorMin);
            Assert.AreEqual(noteRect.anchorMin, noteRect.anchorMax);
            Assert.AreEqual(Vector2.zero, noteRect.anchoredPosition);
            Assert.IsFalse(note.blocksRaycasts);
            Assert.IsNull(move.Find("Guide"));
            Assert.IsNull(dash.Find("Guide"));
            yield return WaitFor(() => note.gameObject.activeInHierarchy, 2f, "the combined touch hint at startup");
            Assert.AreEqual(Loc.Get("touch.dashButtonNote"), label.text);
            label.ForceMeshUpdate();
            Assert.IsFalse(label.isTextOverflowing);

            touch.Apply(new GameSettings { touch = TouchMode.On, leftHanded = true, dashButton = true });
            Assert.AreEqual(Loc.Get("touch.dashButtonNote.leftHanded"), label.text);
            touch.Apply(new GameSettings { touch = TouchMode.On, leftHanded = true, dashButton = false });
            Assert.AreEqual(Loc.Get("touch.gestureNote.leftHanded"), label.text);
            touch.Apply(Root.Settings.Data);

            yield return WaitFor(() => note.alpha < 0.9f, 2f, "the touch hint to pulse");
            yield return WaitFor(() => !note.gameObject.activeSelf, 5f, "the touch hint to disappear");

            Canvas.ForceUpdateCanvases();
            var raycaster = touch.GetComponent<GraphicRaycaster>();
            var hits = new System.Collections.Generic.List<RaycastResult>();
            foreach (var pad in new[] { move, dash })
            {
                hits.Clear();
                var pointer = new PointerEventData(EventSystem.current)
                {
                    position = RectTransformUtility.WorldToScreenPoint(raycaster.eventCamera, pad.TransformPoint(pad.rect.center)),
                };
                EventSystem.current.RaycastAll(pointer, hits);
                Assert.AreSame(pad.gameObject, ExecuteEvents.GetEventHandler<IPointerDownHandler>(hits.First().gameObject), pad.name + " still receives touch");
            }

            yield return StartLevel(1);
            var nextTouch = Object.FindAnyObjectByType<LevelRunner>().ui.touch;
            yield return WaitFor(() => nextTouch.buttons.activeInHierarchy, 2f, "the next level's controls");
            Assert.IsFalse(nextTouch.buttons.transform.Find("Gesture note").gameObject.activeSelf);
        }

        [UnityTest]
        public IEnumerator TitleMenu_OneSelectionAndFiveSeparators_WithMouseKeyboardAndGamepad()
        {
            var mouse = InputSystem.AddDevice<Mouse>();
            var gamepad = InputSystem.AddDevice<Gamepad>();
            try
            {
                yield return Boot(SceneNames.Title);
                var flow = Object.FindAnyObjectByType<TitleFlow>();
                var title = flow.title;
                var rows = title.Rows;
                var separators = title.GetComponentsInChildren<Image>()
                    .Where(image => image.sprite != null && image.sprite.name == "Menu_Separator").ToArray();
                var bounds = rows.Select(row => ((RectTransform)row.transform).rect).ToArray();
                Assert.AreEqual(1, Object.FindObjectsByType<EventSystem>().Length);
                Assert.AreEqual(5, separators.Length);
                CheckSelection(title.newJourney);
                Assert.IsFalse(title.continueButton.button.interactable);

                yield return PressKey(Key.DownArrow);
                CheckSelection(title.levelMap);
                InputSystem.QueueStateEvent(gamepad, new GamepadState().WithButton(GamepadButton.DpadUp));
                yield return null;
                yield return null;
                InputSystem.QueueStateEvent(gamepad, new GamepadState());
                yield return null;
                CheckSelection(title.newJourney);

                _save.Data.cont.active = true;
                flow.Swap(title);
                CheckSelection(title.newJourney);
                Assert.IsTrue(title.continueButton.button.interactable);
                yield return PressKey(Key.DownArrow);
                CheckSelection(title.continueButton);

                foreach (var row in rows.Reverse())
                {
                    Vector2 center = RectTransformUtility.WorldToScreenPoint(null, row.transform.position);
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = center });
                    yield return null;
                    yield return null;
                    CheckSelection(row);
                    Assert.AreSame(title, flow.Current, "Hover must not activate the row");
                }

                void CheckSelection(PixelButton selected)
                {
                    Assert.AreSame(selected.gameObject, EventSystem.current.currentSelectedGameObject);
                    for (int i = 0; i < rows.Length; i++)
                    {
                        var artwork = rows[i].titleArtwork;
                        Assert.AreSame(rows[i] == selected ? artwork.selected : artwork.unselected, artwork.image.sprite);
                        Assert.IsTrue(artwork.image.preserveAspect);
                        Assert.AreEqual(Selectable.Transition.None, rows[i].button.transition);
                        Assert.AreEqual(bounds[i], ((RectTransform)rows[i].transform).rect);
                    }
                    foreach (var separator in separators)
                    {
                        Assert.IsTrue(separator.isActiveAndEnabled);
                        Assert.IsFalse(separator.raycastTarget);
                    }
                }
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(gamepad);
            }
        }

        [UnityTest]
        public IEnumerator TitleMenu_SubmitOpensEveryExistingDestination()
        {
            yield return Boot(SceneNames.Title);
            var flow = Object.FindAnyObjectByType<TitleFlow>();
            var title = flow.title;

            foreach (var (row, destination) in new (PixelButton, UiScreen)[]
            {
                (title.newJourney, flow.characters),
                (title.settings, flow.settings),
                (title.howToPlay, flow.howTo),
                (title.credits, flow.credits)
            })
            {
                EventSystem.current.SetSelectedGameObject(row.gameObject);
                yield return PressKey(Key.Enter);
                Assert.AreSame(destination, flow.Current);
                yield return PressKey(Key.Escape);
                Assert.AreSame(title, flow.Current);
            }

            EventSystem.current.SetSelectedGameObject(title.levelMap.gameObject);
            yield return PressKey(Key.Enter);
            yield return WaitFor(() => SceneManager.GetActiveScene().name == SceneNames.Map && !Root.Loader.IsBusy, 10, "map");

            _save.Data.cont = new ResumeState { active = true, lv = 1, cp = 0, vit = 3, flame = 100, lives = 4 };
            yield return Load(SceneNames.Title);
            flow = Object.FindAnyObjectByType<TitleFlow>();
            Assert.IsTrue(flow.title.continueButton.button.interactable);
            Assert.AreSame(flow.title.newJourney.gameObject, EventSystem.current.currentSelectedGameObject);
            yield return PressKey(Key.DownArrow);
            yield return PressKey(Key.Enter);
            yield return WaitFor(() => SceneManager.GetActiveScene().name == SceneNames.Level && !Root.Loader.IsBusy, 10, "saved level");
            Assert.AreEqual(1, Object.FindAnyObjectByType<LevelRunner>().Session.Level);
        }

        [UnityTest]
        public IEnumerator NewJourney_ReachesMap_OnNodeOne_AndLolaMeetsTalaExactlyOnce()
        {
            yield return Boot(SceneNames.Boot);
            yield return WaitFor(() => SceneManager.GetActiveScene().name == SceneNames.Title && !Root.Loader.IsBusy, 10, "title");
            var flow = Object.FindAnyObjectByType<TitleFlow>();
            Assert.IsTrue(flow.title.IsOpen);
            Assert.IsFalse(flow.title.continueButton.Interactable, "Continue greyed without a save");
            Assert.IsTrue(flow.title.continueButton.gameObject.activeInHierarchy, "greyed, not hidden");

            flow.title.newJourney.Press();
            Assert.IsTrue(flow.characters.IsOpen);
            flow.characters.boy.Press();
            Assert.AreEqual("boy", _save.Data.@char);
            Assert.IsTrue(flow.difficulty.IsOpen);
            Assert.IsFalse(flow.difficulty.endless.Interactable, "Endless locked before the story is cleared");
            flow.difficulty.standard.Press();
            yield return WaitFor(() => SceneManager.GetActiveScene().name == SceneNames.Map && !Root.Loader.IsBusy, 10, "map");

            var map = Object.FindAnyObjectByType<MapController>();
            Assert.AreEqual(0, map.Model.Selected, "node 1 selected");
            Assert.AreEqual("standard", _save.Data.diff);
            yield return WaitFor(() => map.dialog.IsOpen, 3, "Lola's first meeting");
            Assert.AreEqual(1, map.LolaTalks);
            Assert.AreEqual(5, map.dialog.LineCount);
            yield return Dismiss(map.dialog);
            Assert.IsTrue(_save.Data.metLola);
            yield return Seconds(1.5f);
            Assert.AreEqual(1, map.LolaTalks, "shown once");

            yield return Load(SceneNames.Map);
            map = Object.FindAnyObjectByType<MapController>();
            yield return Seconds(1.5f);
            Assert.AreEqual(0, map.LolaTalks, "not again on the next visit");
            Assert.IsFalse(map.dialog.IsOpen);
        }

        [UnityTest]
        public IEnumerator EnterLevel_Intro_Wipe_Play_Clear_ThenTheTokenWalksOn()
        {
            _save.Data.metLola = true;
            yield return Boot(SceneNames.Map);
            var map = Object.FindAnyObjectByType<MapController>();
            Assert.IsTrue(map.Enter());
            yield return WaitFor(() => SceneManager.GetActiveScene().name == SceneNames.Level && !Root.Loader.IsBusy, 10, "level");
            var runner = Object.FindAnyObjectByType<LevelRunner>();
            var ui = runner.ui;
            var sim = runner.Session.Sim;
            Assert.IsTrue(ui.dialog.IsOpen, "before-stage dialog first");
            Assert.AreEqual("1. Fiesta Night", ui.dialog.speaker.text);
            var begin = ui.dialog.next;
            Assert.AreSame(begin, ui.dialog.firstSelected);
            long t0 = sim.Tick;
            yield return Seconds(0.5f);
            Assert.AreEqual(t0, sim.Tick, "play waits for the dialog");
            begin.Press(); // completes the typewriter
            Assert.IsTrue(ui.dialog.IsOpen);
            begin.Press(); // BEGIN
            Assert.AreEqual(Speaker.RealmGuide, ui.dialog.CurrentLine.Who);
            Assert.AreEqual("spirit", ui.dialog.CurrentLine.Illustration);
            Assert.IsNotNull(ui.dialog.box.GetComponentInChildren<RectMask2D>());
            ui.dialog.next.Press();
            yield return Seconds(0.3f);
            Assert.AreEqual(t0, sim.Tick, "play waits for the second guide page");
            ui.dialog.next.Press();
            Assert.IsTrue(new SaveService(_dir).Load().seenSpiritGuide);
            Assert.IsTrue(Root.Wipe.Busy, "circle wipe into the level");
            Assert.IsTrue(Root.Input.Blocked, "input blocked during the wipe");
            yield return WaitFor(() => ui.Playing && !UiGate.Blocked, 5, "play");
            yield return Seconds(0.4f);
            Assert.Greater(sim.Tick, t0, "simulation runs");

            // the letter, its dialog, then the exit
            sim.Invulnerable = 100000;
            var clue = runner.Session.World.Items.First(i => i.Kind == ItemKind.Clue && i.Mask == Skp.Dimensions.Dim.Ordinary);
            sim.Position = new Vector2(clue.Rect.center.x - sim.Size.x / 2, clue.Rect.y);
            yield return WaitFor(() => sim.HasClue, 3, "letter");
            yield return WaitFor(() => ui.dialog.IsOpen, 2, "letter dialog");
            Assert.AreNotSame(begin, ui.dialog.next, "letters use the regular dialogue layout");
            StringAssert.Contains("Come home", ui.dialog.body.text);
            long t1 = sim.Tick;
            yield return Seconds(0.3f);
            Assert.AreEqual(t1, sim.Tick, "frozen while reading");
            yield return Dismiss(ui.dialog);
            var exit = runner.Session.World.Doors.First(d => d.Kind == DoorKind.Exit);
            sim.SetDimension(Skp.Dimensions.Dim.Ordinary);
            sim.Position = new Vector2(exit.Rect.center.x - sim.Size.x / 2, exit.Rect.y);
            bool pressed = false;
            runner.player.InputOverride = () => { var p = !pressed; pressed = true; return new PlayerInputFrame { InteractPressed = p }; };
            yield return WaitFor(() => runner.Session.Completed, 3, "level complete");
            yield return null;
            Assert.IsTrue(ui.clear.IsOpen, "Level Clear box");
            Assert.AreEqual("LEVEL 1 CLEAR", ui.clear.title.text);
            Assert.AreEqual(Mathf.RoundToInt(sim.Tick / 60f) + "s", ui.clear.time.text);
            Assert.AreEqual(sim.Score.ToString(), ui.clear.score.text);
            Assert.AreEqual(sim.Shards + "/3", ui.clear.fragments.text);
            StringAssert.Contains("midnight bell", ui.clear.clue.text);
            Assert.AreEqual(2, _save.Data.unlocked, "next node unlocked");

            ui.clear.map.Press();
            yield return WaitFor(() => SceneManager.GetActiveScene().name == SceneNames.Map && !Root.Loader.IsBusy, 10, "map");
            map = Object.FindAnyObjectByType<MapController>();
            Assert.AreEqual(1, map.Model.Selected, "the new node is selected");
            yield return WaitFor(() => map.Model.At == 1 && !map.Model.Walking, 5, "token walks to node 2");
        }

        [UnityTest]
        public IEnumerator MoonlitSubtitle_UsesTheMapButton_InEveryLevelIntro()
        {
            _save.Data.metLola = true;
            yield return Boot(SceneNames.Map);
            var mapButton = Object.FindAnyObjectByType<MapController>().screen.enter;
            var mapFace = mapButton.frame.sprite;
            var mapArrow = mapButton.transform.Find("Action arrow").GetComponent<Image>().sprite;

            LevelRunner runner = null;
            int campaignLength = LevelCatalog.Defaults().Length;
            for (int level = 0; level <= campaignLength; level++)
            {
                bool endless = level == campaignLength;
                int index = endless ? -1 : level;
                var previous = runner;
                GameSession.Pending = new LevelRequest { Level = index, Difficulty = "standard", Loop = 1 };
                Assert.IsTrue(Root.Loader.Load(SceneNames.Level));
                yield return WaitFor(() => (runner = Object.FindAnyObjectByType<LevelRunner>()) != null &&
                    runner != previous && runner.Session != null && !Root.Loader.IsBusy, 10, $"level {index}");

                var dialog = runner.ui.dialog;
                var spec = runner.Session.Spec;
                Assert.IsTrue(dialog.IsOpen);
                Assert.IsFalse(runner.ui.Playing);
                Assert.IsFalse(runner.ui.hud.gameObject.activeSelf);
                Assert.AreEqual(endless ? Loc.Format("level.endless.sub", runner.Session.Loop + 1) :
                    LevelCatalog.ActNames[spec.act - 1].Replace(" - ", " · "), dialog.sub.text);
                Assert.AreEqual(endless ? spec.name : Loc.Format("level.node", level + 1, spec.name), dialog.speaker.text);
                Assert.AreEqual(endless ? Loc.Get("level.endless.intro") : spec.intro, dialog.body.text);
                Assert.AreEqual(Loc.Get("common.begin"), dialog.next.Text);
                Assert.AreSame(mapFace, dialog.next.frame.sprite);
                Assert.AreEqual(mapArrow.rect, dialog.next.transform.Find("Action arrow").GetComponent<Image>().sprite.rect);
                Assert.AreEqual("Chapter heading", dialog.portrait.transform.parent.parent.name);
                Assert.IsNotNull(dialog.body.transform.parent.Find("Subtitle rule"));
                Assert.That(dialog.speaker.rectTransform.position.y, Is.GreaterThan(dialog.body.rectTransform.position.y));

                dialog.CompleteLine();
                dialog.next.Press();
                if (index == 0 || index == 2)
                {
                    Assert.IsTrue(dialog.IsOpen);
                    Assert.AreEqual(Speaker.RealmGuide, dialog.CurrentLine.Who);
                    Assert.IsFalse(runner.ui.Playing);
                    Assert.IsFalse(index == 0 ? _save.Data.seenSpiritGuide : _save.Data.seenInvertedGuide);
                    dialog.next.Press();
                    Assert.AreEqual(2, dialog.CurrentLine.StepNumber);
                    Assert.IsFalse(runner.ui.Playing);
                    dialog.next.Press();
                    Assert.IsTrue(index == 0 ? _save.Data.seenSpiritGuide : _save.Data.seenInvertedGuide);
                }
                yield return WaitFor(() => runner.ui.Playing && !UiGate.Blocked, 5, "play after the intro");
                Assert.IsFalse(dialog.IsOpen);
            }
        }

        [UnityTest]
        public IEnumerator DoubleEnter_StartsTheLevelOnce()
        {
            _save.Data.metLola = true;
            yield return Boot(SceneNames.Map);
            var map = Object.FindAnyObjectByType<MapController>();
            int loads = 0;
            System.Action<string> count = n => { if (n == SceneNames.Level) loads++; };
            Root.Loader.SceneLoaded += count;
            try
            {
                map.screen.enter.Press();
                map.screen.enter.Press();
                Assert.IsFalse(map.Enter(), "third press ignored");
                yield return null;
                map.screen.enter.Press();
                yield return WaitFor(() => SceneManager.GetActiveScene().name == SceneNames.Level && !Root.Loader.IsBusy, 10, "level");
                yield return Seconds(0.8f);
                Assert.AreEqual(1, loads, "one level load");
            }
            finally { Root.Loader.SceneLoaded -= count; }
        }

        [UnityTest]
        public IEnumerator LockedNode_CannotBeEntered_AndPlaysTheLockedCue()
        {
            _save.Data.metLola = true;
            yield return Boot(SceneNames.Map);
            var map = Object.FindAnyObjectByType<MapController>();
            map.TapNode(4);
            Assert.AreEqual("locked", UiAudio.LastCue);
            Assert.AreEqual(4, map.Model.InfoNode);
            StringAssert.Contains("clear level 4 first", map.screen.levelSub.text.ToLowerInvariant());
            Assert.IsFalse(map.screen.enter.Interactable, "ENTER disabled");
            int before = UiAudio.CueCount;
            map.screen.enter.Press();
            Assert.AreEqual("locked", UiAudio.LastCue);
            Assert.AreEqual(before + 1, UiAudio.CueCount);
            map.Step(5);
            Assert.AreEqual(0, map.Model.Selected, "cannot walk into locked nodes");
            yield return Seconds(0.8f);
            Assert.AreEqual(SceneNames.Map, SceneManager.GetActiveScene().name);
            Assert.IsFalse(Root.Loader.IsBusy);
        }

        [UnityTest]
        public IEnumerator MapTouch_CanBrowseEveryActFromAFirstStageSave()
        {
            _save.Data.metLola = true;
            yield return Boot(SceneNames.Map);
            var map = Object.FindAnyObjectByType<MapController>();
            var camera = map.cam;
            camera.aspect = 20f / 9f;
            yield return null; // Let the map reframe before projecting stage positions.
            var phone = InputSystem.AddDevice<Touchscreen>();
            try
            {
                var left = (Vector2)camera.ViewportToScreenPoint(new Vector3(0.14f, 0.55f));
                var right = (Vector2)camera.ViewportToScreenPoint(new Vector3(0.86f, 0.55f));
                var first = (Vector2)camera.WorldToScreenPoint(MapModel.ToWorld(MapModel.Nodes[0]));
                // Releasing a swipe on the selected stage must not launch it.
                yield return MapTouch(phone, first - new Vector2(0.08f * camera.pixelWidth, 0), first);
                Assert.That(map.CameraX, Is.EqualTo(0).Within(0.01f));
                Assert.IsFalse(map.Entering);

                yield return MapTouch(phone, right, left);
                StringAssert.Contains("THE ROOTS REMEMBER", map.screen.act.text);
                for (int i = 0; i < 3; i++) yield return MapTouch(phone, right, left);
                float rightEdge = MapModel.MapWidth - MapModel.MapHeight * camera.aspect;
                yield return Seconds(0.3f);
                Assert.That(map.CameraX, Is.EqualTo(rightEdge).Within(0.01f));
                StringAssert.Contains("THE LAST BELL", map.screen.act.text);
                Assert.AreEqual(0, map.Model.Selected);
                Assert.AreEqual(1, _save.Data.unlocked);

                var last = (Vector2)camera.WorldToScreenPoint(MapModel.ToWorld(MapModel.Nodes[8]));
                yield return MapTouch(phone, last, last);
                Assert.AreEqual(8, map.Model.InfoNode);
                Assert.IsFalse(map.screen.enter.Interactable);
                Assert.IsFalse(map.Enter());

                for (int i = 0; i < 3; i++) yield return MapTouch(phone, left, right);
                Assert.That(map.CameraX, Is.EqualTo(0).Within(0.01f));
                StringAssert.Contains("THE HOUSE WAKES", map.screen.act.text);
                yield return MapTouch(phone, first, first);
                Assert.IsTrue(map.Entering, "the selected stage still responds to a tap");
            }
            finally { InputSystem.RemoveDevice(phone); }
        }

        static IEnumerator MapTouch(Touchscreen phone, Vector2 start, Vector2 finish)
        {
            InputSystem.QueueStateEvent(phone, new TouchState
                { touchId = 1, phase = UnityEngine.InputSystem.TouchPhase.Began, position = start });
            yield return null;
            if (finish != start)
            {
                InputSystem.QueueStateEvent(phone, new TouchState
                    { touchId = 1, phase = UnityEngine.InputSystem.TouchPhase.Moved, position = finish });
                yield return null;
            }
            InputSystem.QueueStateEvent(phone, new TouchState
                { touchId = 1, phase = UnityEngine.InputSystem.TouchPhase.Ended, position = finish });
            yield return null;
        }

        [UnityTest]
        public IEnumerator BackAndEscape_GoUpOneLevel_PauseInPlay_NeverQuit()
        {
            yield return Boot(SceneNames.Title);
            var flow = Object.FindAnyObjectByType<TitleFlow>();
            flow.title.settings.Press();
            Assert.IsTrue(flow.settings.IsOpen);
            yield return PressKey(Key.Escape);
            Assert.IsTrue(flow.title.IsOpen, "Escape: settings -> title");
            flow.title.howToPlay.Press();
            yield return PressKey(Key.Escape);
            Assert.IsTrue(flow.title.IsOpen, "Escape: how to play -> title");
            yield return PressKey(Key.Escape);
            Assert.IsTrue(flow.title.IsOpen, "Escape on the title does nothing");
            Assert.AreEqual(SceneNames.Title, SceneManager.GetActiveScene().name);

            _save.Data.metLola = true;
            yield return Load(SceneNames.Map);
            yield return PressKey(Key.Escape);
            yield return WaitFor(() => SceneManager.GetActiveScene().name == SceneNames.Title && !Root.Loader.IsBusy, 10, "map -> title");

            yield return StartLevel(0);
            var ui = Object.FindAnyObjectByType<LevelRunner>().ui;
            yield return PressKey(Key.Escape);
            Assert.IsTrue(ui.Paused && ui.pause.IsOpen, "Escape pauses play");
            Assert.AreEqual(0f, Time.timeScale);
            ui.pause.settings.Press();
            Assert.IsTrue(ui.settings.IsOpen);
            yield return PressKey(Key.Escape);
            Assert.IsTrue(ui.pause.IsOpen, "Escape: settings -> pause");
            yield return PressKey(Key.Escape);
            Assert.IsFalse(ui.Paused, "Escape resumes");
            Assert.AreEqual(1f, Time.timeScale);
            Assert.AreEqual(SceneNames.Level, SceneManager.GetActiveScene().name);
        }

        [UnityTest]
        public IEnumerator Wipes_BlockTapsKeysAndBack()
        {
            yield return Boot(SceneNames.Title);
            var flow = Object.FindAnyObjectByType<TitleFlow>();
            int clicks = 0;
            flow.title.credits.Clicked += () => clicks++;
            Assert.IsTrue(Root.Wipe.Run(null, new Vector2(0.5f, 0.5f)));
            Assert.IsTrue(UiGate.Blocked);
            Assert.IsTrue(Root.Input.Blocked);
            flow.title.credits.Press();
            Assert.AreEqual(0, clicks, "tap during a wipe ignored");
            Assert.IsFalse(UiNavigator.Back(), "Back during a wipe ignored");
            Assert.IsFalse(Root.Wipe.Run(null, Vector2.zero), "no second wipe on top");
            yield return WaitFor(() => !UiGate.Blocked, 3, "wipe end");
            flow.title.credits.Press();
            Assert.AreEqual(1, clicks);
            Assert.IsTrue(flow.credits.IsOpen);

            Assert.IsTrue(Root.Loader.Load(SceneNames.Map));
            Assert.IsTrue(UiGate.Blocked, "scene loads block too");
            Assert.IsFalse(Root.Loader.Load(SceneNames.Level));
            yield return WaitFor(() => !Root.Loader.IsBusy, 10, "load");
            Assert.AreEqual(SceneNames.Map, SceneManager.GetActiveScene().name);
        }

        [UnityTest]
        public IEnumerator GameplayRefresh_ShowsLiveStatsAndSavesFromPause()
        {
            yield return Boot(SceneNames.Title);
            yield return StartLevel(0);
            var runner = Object.FindAnyObjectByType<LevelRunner>();
            var ui = runner.ui;
            var sim = runner.Session.Sim;
            sim.Flame = sim.MaxFlame / 2;
            sim.Vitality = 1;
            sim.Score = 16777217;
            ui.hud.Show(runner.Session);
            Assert.AreEqual(Image.Type.Sliced, ui.hud.flameFill.type);
            Assert.AreEqual(0.5f, ui.hud.flameFill.rectTransform.anchorMax.x, 0.01f);
            Assert.AreEqual("GoldFill", ui.hud.flameFill.sprite.name);
            Assert.IsEmpty(ui.hud.flameBar.GetComponentsInChildren<TMPro.TMP_Text>(true));
            Assert.AreSame(ui.hud.score.font.material, ui.hud.score.fontSharedMaterial);
            Assert.AreEqual("Score 16777217", ui.hud.score.text);
            Assert.AreEqual("Heart_Full", ui.hud.hearts[0].sprite.name);
            Assert.AreEqual("Heart_Empty", ui.hud.hearts[1].sprite.name);

            var pickup = new Item { Rect = sim.Hitbox, Mask = sim.Dimension, Kind = ItemKind.Flame };
            sim.World.Items.Add(pickup);
            sim.Tick = 0;
            int beforePickup = sim.Flame;
            sim.Step(default);
            ui.hud.Show(runner.Session);
            Assert.IsTrue(pickup.Got);
            Assert.AreEqual(beforePickup + 15, sim.Flame);
            Assert.AreEqual("Score 16777227", ui.hud.score.text);
            Assert.AreEqual(sim.Flame / (float)sim.MaxFlame, ui.hud.flameFill.rectTransform.anchorMax.x, 0.001f);

            int beforeDash = sim.Flame;
            sim.Step(new PlayerInputFrame { DashPressed = true });
            ui.hud.Show(runner.Session);
            Assert.Less(sim.Flame, beforeDash);
            Assert.AreEqual(sim.Flame / (float)sim.MaxFlame, ui.hud.flameFill.rectTransform.anchorMax.x, 0.001f);
            sim.Flame = 0;
            ui.hud.Show(runner.Session);
            Assert.IsFalse(ui.hud.flameFill.enabled);

            var chip = ui.hud.chips.First(c => c.active);
            chip.Set(0.5f, false, false);
            Assert.AreEqual(chip.skillId, chip.border.sprite.name);
            Color disabledFrame = chip.border.color;
            Assert.IsTrue(chip.cooldown.enabled);
            chip.Set(0f, true, true);
            Assert.AreEqual(chip.skillId, chip.border.sprite.name);
            Assert.AreNotEqual(disabledFrame, chip.border.color);
            Assert.IsFalse(chip.cooldown.enabled);

            Assert.AreEqual("Pause", ui.hud.pause.frame.sprite.name);
            ui.hud.pause.Press();
            Assert.IsTrue(ui.Paused);
            var resume = ui.pause.resume;
            var settings = ui.pause.settings;
            Assert.AreEqual("Selected_Button_Blank_0", resume.frame.sprite.name);
            Assert.AreEqual(Color.white, resume.frame.color);
            Assert.AreEqual(Color.clear, settings.frame.color);
            EventSystem.current.SetSelectedGameObject(settings.gameObject);
            Assert.AreEqual(Color.white, settings.frame.color);
            Assert.AreEqual(Color.clear, resume.frame.color);
            EventSystem.current.SetSelectedGameObject(resume.gameObject);
            var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            resume.OnPointerDown(pointer);
            Assert.AreNotEqual(Color.white, resume.frame.color);
            Assert.AreEqual(1f, resume.frame.color.a);
            resume.OnPointerUp(pointer);
            Assert.AreEqual(Color.white, resume.frame.color);
            var pauseRows = new[] { resume, settings, ui.pause.toLantern, ui.pause.restart, ui.pause.quit };
            // A cancelled touch may never send pointer-up. Selecting another row must still
            // remove the old picker, rather than accumulating orange backgrounds on mobile.
            foreach (var row in pauseRows)
            {
                ExecuteEvents.Execute(row.gameObject, pointer, ExecuteEvents.pointerDownHandler);
                Assert.AreEqual(1, pauseRows.Count(b => b.frame.color.a > 0f), "one picker after touch on " + row.name);
                Assert.AreEqual(1, pauseRows.Count(b => b.Highlighted), "one selected row");
            }
            EventSystem.current.SetSelectedGameObject(settings.gameObject);
            Assert.AreEqual(1, pauseRows.Count(b => b.frame.color.a > 0f), "keyboard selection clears a cancelled touch");
            ui.pause.Close();
            ui.pause.Open();
            Assert.AreEqual(1, pauseRows.Count(b => b.frame.color.a > 0f), "reopening resets the picker");
            Assert.AreEqual(Color.white, resume.frame.color);
            resume.Interactable = false;
            Assert.AreEqual(Color.clear, resume.frame.color);
            Assert.Less(resume.GetComponent<CanvasGroup>().alpha, 1f);
            resume.Interactable = true;
            sim.Checkpoint = 1;
            ui.pause.quit.Press();
            yield return WaitFor(() => SceneManager.GetActiveScene().name == SceneNames.Title && !Root.Loader.IsBusy);
            Assert.AreEqual(1, new SaveService(_dir).Load().cont.cp);
        }

        [UnityTest]
        public IEnumerator DifficultyJournal_HandlesFocusPointerAndEndlessUnlock()
        {
            yield return Boot(SceneNames.Title);
            var title = Object.FindAnyObjectByType<TitleFlow>();
            title.Swap(title.difficulty);
            yield return WaitFor(() => title.difficulty.GetComponent<CanvasGroup>().alpha >= 1f);
            var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            title.difficulty.standard.OnPointerDown(pointer);
            Assert.AreEqual("JournalRowPressed", title.difficulty.standard.frame.sprite.name);
            title.difficulty.standard.OnPointerUp(pointer);
            Assert.AreEqual("JournalRowSelected", title.difficulty.standard.frame.sprite.name);
            Assert.IsTrue(title.difficulty.standard.highlight.enabled);
            Canvas.ForceUpdateCanvases();
            var story = (RectTransform)title.difficulty.story.transform;
            pointer.position = RectTransformUtility.WorldToScreenPoint(null, story.TransformPoint(story.rect.center));
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            Assert.AreSame(story.gameObject, hits.FirstOrDefault().gameObject, "The full journal row is a pointer target");
            EventSystem.current.SetSelectedGameObject(story.gameObject);
            Assert.IsTrue(title.difficulty.story.Highlighted);
            title.difficulty.back.Press();
            Assert.IsTrue(title.characters.IsOpen);
            title.Swap(title.difficulty);
            Assert.IsFalse(title.difficulty.story.Highlighted);
            Assert.IsTrue(title.difficulty.standard.Highlighted);
            Assert.IsFalse(title.difficulty.endless.Interactable);
            Assert.AreEqual(Loc.Get("diff.journal.endless.locked"), title.difficulty.endlessDesc.text);
            title.difficulty.Bind(true, 12345);
            Assert.IsTrue(title.difficulty.endless.Interactable);
            Assert.AreEqual(Loc.Format("diff.journal.best", 12345),
                title.difficulty.endless.transform.Find("Mode stats").GetComponent<TMPro.TMP_Text>().text);
        }

        [UnityTest]
        public IEnumerator MobileInterface_RefreshesTouchAndUsesButtonStates()
        {
            yield return Boot(SceneNames.Title);
            yield return StartLevel(0);
            var ui = Object.FindAnyObjectByType<LevelRunner>().ui;
            ui.touch.Apply(new GameSettings { touch = TouchMode.Off });
            Assert.IsFalse(ui.touch.buttons.activeSelf);
            var normal = ui.touch.slots.ToDictionary(slot => slot.rect.name,
                slot => (anchor: slot.rect.anchorMin, offset: slot.rect.anchoredPosition));
            ui.touch.Apply(new GameSettings { touch = TouchMode.Auto, leftHanded = true });
            var phone = InputSystem.AddDevice<Touchscreen>();
            try
            {
                yield return null;
                Assert.IsTrue(ui.touch.buttons.activeSelf);
                Assert.IsTrue(ui.touch.buttons.transform.Find("Dash").gameObject.activeInHierarchy);
                Assert.IsNull(ui.touch.buttons.transform.Find("Move Gesture"));
                foreach (var slot in ui.touch.slots)
                {
                    var source = slot.rect.name switch { "Left" => "Right", "Right" => "Left", _ => slot.rect.name };
                    var original = normal[source];
                    Assert.AreEqual(1f - original.anchor.x, slot.rect.anchorMin.x, slot.rect.name);
                    Assert.AreEqual(-original.offset.x, slot.rect.anchoredPosition.x, slot.rect.name);
                    Assert.AreEqual(original.offset.y, slot.rect.anchoredPosition.y, slot.rect.name);
                }
                ui.Pause();
                yield return null;
                Assert.IsFalse(ui.touch.buttons.activeSelf);
                ui.Resume();
                yield return null;
                Assert.IsTrue(ui.touch.buttons.activeSelf);
                ui.ShowGameOver();
                yield return null;
                Assert.IsTrue(ui.gameOver.IsOpen);
                Assert.IsFalse(ui.touch.buttons.activeSelf);
                Assert.IsFalse(ui.hud.gameObject.activeSelf);
                Assert.AreEqual("Button_Small_Selected", ui.gameOver.retry.frame.sprite.name);
            }
            finally { InputSystem.RemoveDevice(phone); }
        }

        [UnityTest]
        public IEnumerator BlackGoldHud_HintFitsItsTextAndKeepsTheStarCentered()
        {
            yield return Boot(SceneNames.Title);
            yield return StartLevel(0);
            var ui = Object.FindAnyObjectByType<LevelRunner>().ui;
            var toast = ui.toast;
            var box = toast.box.rectTransform;
            var star = (RectTransform)box.Find("HintStar");
            void Check(string message)
            {
                toast.Show(message);
                Canvas.ForceUpdateCanvases();
                toast.label.ForceMeshUpdate();
                Assert.AreEqual(box.rect.center.x, star.localPosition.x, 0.05f);
                Assert.IsFalse(toast.label.isTextOverflowing);
                Assert.GreaterOrEqual(box.rect.height, toast.label.preferredHeight + 15);
                Assert.GreaterOrEqual(-box.anchoredPosition.y, ui.hud.LaneBottom);
                var objective = ui.hud.objectiveBox;
                Assert.GreaterOrEqual(-box.anchoredPosition.y, -objective.anchoredPosition.y + objective.rect.height,
                    "the actual objective frame must clear the hint, including the star");
            }
            Check("Lantern lit");
            var small = box.rect.size;
            float starWidth = star.rect.width;
            Check(Loc.Get("hint.dj"));
            Assert.Greater(box.rect.width, small.x);
            Assert.AreEqual(small.y, box.rect.height, 1);
            Check(string.Join(" ", Enumerable.Repeat(Loc.Get("hint.dj"), 4)));
            Assert.Greater(box.rect.height, small.y);
            Assert.LessOrEqual(box.rect.width, 676.01f);
            Assert.AreEqual(starWidth, star.rect.width, 0.05f);
            Check("Lantern lit");
            Assert.AreEqual(small, box.rect.size);
        }

        [UnityTest]
        public IEnumerator BlackGoldHud_LoadsInEachAct()
        {
            yield return Boot(SceneNames.Title);
            _save.Data.skills = SkillIds.All;
            foreach (var (level, difficulty) in new[] { (0, "story"), (3, "standard"), (8, "nightmare") })
            {
                yield return StartLevel(level, difficulty);
                var runner = Object.FindAnyObjectByType<LevelRunner>();
                var hud = runner.ui.hud;
                Assert.IsFalse(hud.transform.Find("Left")?.gameObject.activeSelf ?? false);
                Assert.IsFalse(hud.score.transform.parent.Find("Level")?.gameObject.activeSelf ?? false);
                Assert.AreEqual("Score 0", hud.score.text);
                Assert.AreEqual(-HudView.SkillsTop, hud.skillsColumn.anchoredPosition.y, 0.01f);
                Assert.AreEqual(SkillIds.All.Length, hud.chips.Count(chip => chip.gameObject.activeSelf));
                Assert.AreEqual("Objective", hud.objectiveBox.GetComponent<Image>().sprite.name);
                Assert.AreEqual("Score", hud.score.transform.parent.Find("Score label ink").GetComponent<Image>().sprite.name);
                foreach (var badge in hud.chips)
                {
                    Assert.AreEqual(badge.skillId, badge.border.sprite.name);
                    Assert.AreEqual("BlackGoldHud", badge.border.sprite.texture.name);
                    if (badge.cooldown != null) Assert.AreEqual("Blank", badge.cooldown.sprite.name);
                }
                Assert.AreEqual("FlameFrame", hud.flameBar.Find("Back").GetComponent<Image>().sprite.name);
                Assert.IsEmpty(hud.flameBar.GetComponentsInChildren<TMPro.TMP_Text>(true));
            }
        }

        [UnityTest]
        public IEnumerator Pause_FreezesPlay_AndIsIgnoredDuringDialogsAndWipes()
        {
            yield return Boot(SceneNames.Title);
            yield return StartLevel(1);
            var runner = Object.FindAnyObjectByType<LevelRunner>();
            var ui = runner.ui;
            var sim = runner.Session.Sim;
            sim.Invulnerable = 100000;
            yield return Seconds(0.3f);
            ui.Pause();
            Assert.IsTrue(ui.Paused);
            long t0 = sim.Tick;
            var shadow = sim.Shadow.Active;
            yield return Seconds(0.6f);
            Assert.AreEqual(t0, sim.Tick, "simulation (player, Anino, creatures, timers) frozen");
            ui.Resume();
            yield return Seconds(0.4f);
            Assert.Greater(sim.Tick, t0);

            ui.ShowLetter();
            ui.Pause();
            Assert.IsFalse(ui.Paused, "no pause over a dialog");
            yield return Dismiss(ui.dialog);
            Root.Wipe.Run(null, new Vector2(0.5f, 0.5f));
            ui.Pause();
            Assert.IsFalse(ui.Paused, "no pause during a wipe");
            yield return WaitFor(() => !UiGate.Blocked, 3, "wipe");
        }

        [UnityTest]
        public IEnumerator GameOver_RetryRestartsFresh_AndMapReturns()
        {
            yield return Boot(SceneNames.Title);
            yield return StartLevel(0);
            var runner = Object.FindAnyObjectByType<LevelRunner>();
            var sim = runner.Session.Sim;
            sim.Lives = 0;
            sim.Die();
            yield return WaitFor(() => runner.ui.gameOver.IsOpen, 6, "game over");
            Assert.IsFalse(_save.Data.HasContinue, "out of lives clears Continue");

            runner.ui.gameOver.retry.Press();
            yield return WaitFor(() => SceneManager.GetActiveScene().name == SceneNames.Level && !Root.Loader.IsBusy && Object.FindAnyObjectByType<LevelRunner>() != runner, 10, "retry");
            runner = Object.FindAnyObjectByType<LevelRunner>();
            Assert.AreEqual(0, runner.Session.Level);
            Assert.AreEqual(0, runner.Session.Sim.Checkpoint, "restarts at the first lantern");
            Assert.AreEqual(4, runner.Session.Sim.Vitality, "Standard vitality");
            Assert.AreEqual(5, runner.Session.Sim.Lives, "Standard lives");
            Assert.IsTrue(runner.ui.dialog.IsOpen, "the level intro again");
            runner.ui.dialog.CompleteLine();
            runner.ui.dialog.next.Press();
            Assert.IsFalse(runner.ui.dialog.IsOpen, "a retry skips the completed realm guide");
            yield return WaitFor(() => runner.ui.Playing && !UiGate.Blocked, 5, "play");

            runner.Session.Sim.Lives = 0;
            runner.Session.Sim.Die();
            yield return WaitFor(() => runner.ui.gameOver.IsOpen, 6, "game over");
            runner.ui.gameOver.map.Press();
            yield return WaitFor(() => SceneManager.GetActiveScene().name == SceneNames.Map && !Root.Loader.IsBusy, 10, "map");
        }
    }
}
