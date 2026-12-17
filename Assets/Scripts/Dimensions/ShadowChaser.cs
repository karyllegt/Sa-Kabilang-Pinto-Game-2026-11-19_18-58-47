using Skp.Player;
using UnityEngine;

namespace Skp.Dimensions
{
    /// <summary>
    /// An early-stage shadow replays the player's trail. A resident shadow waits at a
    /// Spirit ledge and pursues the player across platforms once alerted.
    /// </summary>
    public class ShadowChaser
    {
        public struct Sample
        {
            public Vector2 Position; // bottom-left of the 10 x 14 px body
            public int Facing;
            public float Anim;
        }

        Sample[] _ring = new Sample[1];
        int _head, _count;
        float _advance;
        readonly Ledge _home;
        readonly float _halfWidth;
        float _airX, _airSpeed;
        Ledge _droppingThrough;
        public Ledge Standing { get; private set; }
        public float VerticalSpeed { get; private set; }
        Sample _body;
        public int HomeRoom { get; } = -1;
        public bool Resident => HomeRoom >= 0;
        public bool Pursuing { get; private set; }

        /// <summary>How many ticks the shadow lags behind.</summary>
        public int Delay { get; private set; }
        /// <summary>Ticks of stun left (ward 190, bolt 140). A stunned shadow cannot hurt.</summary>
        public int StunTicks { get; private set; }

        public ShadowChaser(int delayTicks) => SetDelay(delayTicks);

        internal ShadowChaser(int room, Ledge home, float width)
        {
            HomeRoom = room;
            _home = home;
            _halfWidth = width * 0.5f;
            Reset();
        }

        internal void Reset()
        {
            Clear();
            ClearStun();
            Pursuing = false;
            if (Resident) Place(_home);
        }

        internal void Place(Ledge ledge)
        {
            Standing = ledge;
            _droppingThrough = null;
            VerticalSpeed = _airSpeed = 0;
            Vector2 position = new Vector2(ledge.Rect.center.x - _halfWidth, ledge.Rect.yMax);
            Previous = _body = new Sample { Position = position, Facing = 1 };
        }

        internal void Alert() => Pursuing = true;

        float OnLedge(Rect r, float x) => Mathf.Clamp(x, r.xMin, r.xMax - 2f * _halfWidth);

        void Walk(float target, float distance)
        {
            if (Mathf.Abs(target - _body.Position.x) > 0.01f)
                _body.Facing = target < _body.Position.x ? -1 : 1;
            _body.Position.x = Mathf.MoveTowards(_body.Position.x, target, distance);
        }

        internal void Pursue(SpiritRoute route, float targetX, float distance, PlayerTuning tuning)
        {
            Previous = _body;
            if (Standing != null && Standing.IsGone) Standing = null;
            if (Standing != null)
            {
                Rect surface = Standing.Rect;
                _body.Position.x = OnLedge(surface, _body.Position.x + Standing.DeltaX);
                if (!Pursuing || StunTicks > 0) return;
                var next = route.Next(Standing);
                if (next == null || next == Standing)
                {
                    Walk(OnLedge(surface, targetX), distance);
                    return;
                }

                // Walk to the overlap or the takeoff edge before committing to a jump.
                Rect dest = next.Rect;
                // When the goal is directly underneath, drop straight down through the
                // one-way ledges. A sideways detour here can land us back on the same step.
                Rect goal = route.Goal.Rect;
                if (goal.yMax < surface.yMax && _body.Position.x >= goal.xMin &&
                    _body.Position.x + 2 * _halfWidth <= goal.xMax) dest = goal;
                float takeoff = OnLedge(surface, OnLedge(dest, _body.Position.x));
                Walk(takeoff, distance);
                if (_body.Position.x != takeoff) return;
                float rise = dest.yMax - surface.yMax;
                _airX = OnLedge(dest, takeoff);
                float gap = Mathf.Abs(_airX - takeoff);
                float g = tuning.gravity;
                float apex = rise < 0 ? 0 : rise + 0.45f;
                float time = Mathf.Sqrt(2f * apex / g) + Mathf.Sqrt(2f * (apex - rise) / g);
                time = Mathf.Max(time, gap / 12f);
                VerticalSpeed = rise / time + 0.5f * g * time;
                _airSpeed = gap / time;
                _droppingThrough = rise < 0 ? Standing : null;
                Standing = null;
            }

            // A stun stops steering, never gravity. Land on the first solid surface crossed.
            const float dt = PlayerSim.Dt;
            if (StunTicks == 0) Walk(_airX, _airSpeed * dt);
            float before = _body.Position.y;
            float vy = Mathf.Max(-tuning.terminalFall, VerticalSpeed - tuning.gravity * dt);
            _body.Position.y += (VerticalSpeed + vy) * 0.5f * dt;
            VerticalSpeed = vy;
            if (vy >= 0) return;
            Standing = route.Below(new Vector2(_body.Position.x + _halfWidth, before), _body.Position.y, _droppingThrough);
            if (Standing == null) return;
            _droppingThrough = null;
            _body.Position.y = Standing.Rect.yMax;
            VerticalSpeed = _airSpeed = 0;
        }

        public void SetDelay(int delayTicks)
        {
            Delay = Mathf.Max(1, delayTicks);
            _ring = new Sample[Delay + 1];
            Clear();
        }

        /// <summary>Forget the trail (dimension change, door, death).</summary>
        public void Clear() { _head = 0; _count = 0; _advance = 0; }

        public void ClearStun() => StunTicks = 0;

        /// <summary>Stuns for <paramref name="ticks"/> unless already stunned (prototype only stuns when chStun is 0).</summary>
        public bool Stun(int ticks)
        {
            if (!Active || StunTicks > 0) return false;
            StunTicks = ticks;
            return true;
        }

        /// <summary>Called once per tick in every dimension.</summary>
        public void TickStun() { if (StunTicks > 0) StunTicks--; }

        public void Record(Vector2 position, int facing, float anim, float speed = 1f)
        {
            bool hadSample = Active;
            if (hadSample) Previous = Current;
            _ring[_head] = new Sample { Position = position, Facing = facing, Anim = anim };
            _head = (_head + 1) % _ring.Length;
            if (_count < _ring.Length) _count++;
            // The ring already advances one sample per tick. Consume the extra fraction
            // of the trail as well, stopping at the latest recorded position.
            if (hadSample) _advance = Mathf.Min(Delay, _advance + speed - 1f);
            if (!hadSample && Active) Previous = Current;
        }

        /// <summary>True once the shadow has a sample from <see cref="Delay"/> ticks ago.</summary>
        public bool Active => Resident || _count > Delay;

        public Sample Current => Resident ? _body : _ring[(_head + (int)_advance) % _ring.Length];
        internal Sample Previous { get; private set; }

        public bool CanHurt => Active && (!Resident || Pursuing) && StunTicks == 0;
    }
}
