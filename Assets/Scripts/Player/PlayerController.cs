using System;
using System.Linq;
using Skp.Core;
using Skp.Levels;
using UnityEngine;

namespace Skp.Player
{
    /// <summary>
    /// Runs <see cref="PlayerSim"/> on its own fixed 60 Hz clock (independent of frame rate and of
    /// Project Settings > Time), feeds it latched input, then draws it and moves the camera.
    /// Pausing (Time.timeScale = 0) stops the clock.
    /// </summary>
    public class PlayerController : MonoBehaviour
    {
        public PlayerTuning tuning;
        public DifficultyTable difficulties;
        [Tooltip("Empty = use the save file's difficulty (Standard if none).")]
        public string difficultyOverride = "";
        public LevelWorldAuthoring worldSource;
        public PlayerView view;
        public CameraFollow cameraFollow;

        public PlayerSim Sim { get; private set; }
        internal UI.TouchControls TouchInput { get; set; }
        bool SmoothMotion => view != null && view.SmoothMotion;
        internal float RenderAlpha => _clock.Alpha;
        internal float TicksBehind => (Sim.Tick - _previousTick) * (1f - RenderAlpha);
        internal float VisualTick => Sim.Tick - TicksBehind;
        internal event Action BeforeTick;

        /// <summary>Stops the simulation (dialogs, pause, level clear). Input pressed while frozen is dropped, never replayed.</summary>
        public bool Frozen
        {
            get => _frozen;
            set
            {
                if (_frozen && !value)
                {
                    _latch.Clear();
                    if (!SmoothMotion) _clock.Reset();
                }
                _frozen = value;
            }
        }
        bool _frozen;

        /// <summary>Tests replace live input with scripted input.</summary>
        public Func<PlayerInputFrame> InputOverride;

        /// <summary>Raised after every simulation tick.</summary>
        public event Action<PlayerSim> Ticked;

        readonly FixedTickClock _clock = new FixedTickClock();
        float _hitStop;

        /// <summary>Holds the simulation still for a moment (M8 game feel). The longest request wins; never stacks.</summary>
        public void HitStop(float seconds) { if (seconds > _hitStop) _hitStop = Mathf.Min(seconds, 0.25f); }
        public float HitStopLeft => _hitStop;
        readonly PlayerInputLatch _latch = new PlayerInputLatch();
        Vector2 _prevPos;
        long _previousTick;

        void Start()
        {
            // Dev rooms build their own world; in the Level scene the LevelRunner calls Attach (its Start may run later).
            if (Sim == null && worldSource != null) Initialize(worldSource.Build());
        }

        /// <summary>Builds the simulation for a world. Called by Start, the level loader or tests.</summary>
        public void Initialize(PlayerWorld world)
        {
            if (world == null) throw new InvalidOperationException("PlayerController needs a world (assign worldSource).");
            var table = difficulties != null ? difficulties : ScriptableObject.CreateInstance<DifficultyTable>();
            var save = GameRoot.Instance != null ? GameRoot.Instance.Save.Data : null;
            string key = !string.IsNullOrEmpty(difficultyOverride) ? difficultyOverride : save?.diff ?? "standard";
            Attach(new PlayerSim(tuning, table.Get(key), world));
            _latch.Clear();
            if (worldSource != null)
            {
                var lanterns = worldSource.GetComponentsInChildren<LanternMarker>().OrderBy(l => l.order).ToArray();
                for (int i = 0; i < lanterns.Length; i++) lanterns[i].SetLit(i == 0);
                Sim.LanternLit += k => { if (k < lanterns.Length) lanterns[k].SetLit(true); };
            }
            DebugOverlay.ExtraLines -= DebugLine;
            DebugOverlay.ExtraLines += DebugLine;
        }

        /// <summary>Drive an existing simulation (the Level scene builds it through LevelSession).</summary>
        public void Attach(PlayerSim sim)
        {
            Sim = sim ?? throw new ArgumentNullException(nameof(sim));
            var save = GameRoot.Instance != null ? GameRoot.Instance.Save.Data : null;
            if (view != null) { view.useBoy = save != null && save.@char == "boy"; view.Bind(Sim); }
            _prevPos = Sim.Position;
            _previousTick = Sim.Tick;
            _clock.Reset();
            _latch.Clear();
            if (cameraFollow != null)
            {
                cameraFollow.bounds = sim.World.Bounds;
                cameraFollow.LockTopY = null;
                cameraFollow.ExitFloorY = null;
                foreach (var door in sim.World.Doors)
                    if (door.Kind == DoorKind.Exit) cameraFollow.ExitFloorY = door.Rect.yMin;
                cameraFollow.SnapTo(Sim.Center, Sim.GravitySign);
            }
            DebugOverlay.ExtraLines -= DebugLine;
            DebugOverlay.ExtraLines += DebugLine;
        }

        void OnDestroy()
        {
            DebugOverlay.ExtraLines -= DebugLine;
            if (view != null) view.Animator.Unbind();
        }

        void Update()
        {
            if (Sim == null) return;
            if (_frozen) { DrawPlayer(true); return; }
            if (_hitStop > 0f)
            {
                // hit-stop: the world holds for a few frames; input is kept, the clock does not run
                _hitStop -= Time.deltaTime;
                _latch.Collect(ReadInput());
                DrawPlayer(true);
                return;
            }
            _latch.Collect(ReadInput());
            int n = _clock.Advance(Time.deltaTime);
            for (int i = 0; i < n; i++)
            {
                _prevPos = Sim.Position;
                _previousTick = Sim.Tick;
                var dimension = Sim.Dimension;
                var life = Sim.Life;
                BeforeTick?.Invoke();
                Sim.Step(_latch.Consume());
                // A portal or respawn is a cut, so never draw intermediate positions across rooms.
                if (SmoothMotion && (dimension != Sim.Dimension || life != Sim.Life ||
                    (Sim.Position - _prevPos).sqrMagnitude > 1f)) _prevPos = Sim.Position;
                if (view != null) view.Tick(Sim);
                if (cameraFollow != null) cameraFollow.Tick(Sim.Center, Sim.GravitySign);
                Ticked?.Invoke(Sim);
            }
            DrawPlayer(false);
        }

        void DrawPlayer(bool held)
        {
            if (SmoothMotion && cameraFollow != null) cameraFollow.Render(RenderAlpha);
            if (view == null) return;
            if (held && !SmoothMotion) view.Render(Sim, Sim.Position, 1f);
            else view.Render(Sim, _prevPos, RenderAlpha, VisualTick);
        }

        PlayerInputFrame ReadInput()
        {
            if (InputOverride != null) return InputOverride();
            var input = GameRoot.Instance != null ? GameRoot.Instance.Input : null;
            if (input == null || input.Blocked) return default;
            int dashDirection = TouchInput != null ? TouchInput.TakeDashDirection() : 0;
            return new PlayerInputFrame
            {
                MoveX = PlayerInputFrame.Digital(input.MoveX),
                JumpHeld = input.JumpHeld,
                JumpPressed = input.JumpPressed,
                DropPressed = input.DropPressed,
                DashPressed = input.DashPressed || dashDirection != 0,
                DashDirection = dashDirection,
                WardPressed = input.WardPressed,
                VeilPressed = input.VeilPressed,
                BoltPressed = input.BoltPressed,
                InteractPressed = input.InteractPressed,
            };
        }

        string DebugLine()
        {
            if (Sim == null) return "";
            return $"PLAYER {Sim.Dimension} shadow {(Sim.Shadow.Active ? "on" : "off")} stun {Sim.Shadow.StunTicks} pos {Sim.Position.x * 16:0},{Sim.Position.y * 16:0}px vel {Sim.Velocity.x * 16 / 60:0.00},{Sim.Velocity.y * 16 / 60:0.00}px/f " +
                   $"{(Sim.Grounded ? "ground" : "air")} vit {Sim.Vitality}/{Sim.MaxVitality} flame {Sim.Flame} lives {(Sim.InfiniteLives ? "inf" : Sim.Lives.ToString())} cp {Sim.Checkpoint}";
        }
    }
}
