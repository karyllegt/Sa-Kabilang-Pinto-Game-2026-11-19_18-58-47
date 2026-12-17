using System.Collections.Generic;
using Skp.Player;
using UnityEngine;

namespace Skp.Dimensions
{
    /// <summary>All pursuers share a route to the player's most recent landing.</summary>
    internal sealed class SpiritRoute
    {
        readonly List<Ledge> _ledges = new();
        readonly Dictionary<Ledge, Ledge> _next = new();
        readonly Queue<Ledge> _frontier = new();
        readonly bool _dynamic;
        public Ledge Goal { get; private set; }

        public SpiritRoute(PlayerWorld world)
        {
            foreach (var l in world.Ledges)
            {
                if (!DimensionRules.Active(l.Mask, Dim.Spirit)) continue;
                _ledges.Add(l);
                if (l.Kind == LedgeKind.Moving || l.Kind == LedgeKind.Crumble) _dynamic = true;
            }
        }

        public Ledge Below(Vector2 feet, float minY, Ledge ignore = null)
        {
            Ledge best = null;
            foreach (var l in _ledges)
            {
                Rect r = l.Rect;
                if (l == ignore || l.IsGone || r.yMax < minY || r.yMax > feet.y || feet.x < r.xMin || feet.x > r.xMax) continue;
                best = l;
                minY = r.yMax;
            }
            return best;
        }

        public void Target(PlayerSim sim, bool entering = false)
        {
            var goal = sim.Standing;
            if (goal == null || goal.IsGone || !DimensionRules.Active(goal.Mask, Dim.Spirit))
            {
                // Don't change destinations in the middle of the player's jump.
                if (!entering && Goal != null && !Goal.IsGone && !sim.Grounded) return;
                goal = Below(new Vector2(sim.Center.x, sim.Position.y + 0.01f), sim.World.Bounds.yMin);
            }
            if (goal == Goal && (!_dynamic || sim.Tick % 15 != 0)) return;
            Goal = goal;
            _next.Clear();
            if (goal == null) return;
            _next.Add(goal, goal);
            _frontier.Enqueue(goal);
            while (_frontier.Count > 0)
            {
                var to = _frontier.Dequeue();
                foreach (var from in _ledges)
                {
                    if (from.IsGone || _next.ContainsKey(from)) continue;
                    var a = from.Rect;
                    var b = to.Rect;
                    float rise = b.yMax - a.yMax;
                    if (rise > 4.25f || rise < -6f) continue;
                    float gap = Mathf.Max(a.xMin - b.xMax, b.xMin - a.xMax);
                    if (gap > 4.25f) continue;
                    _next.Add(from, to);
                    _frontier.Enqueue(from);
                }
            }
        }

        public Ledge Next(Ledge from) => _next.TryGetValue(from, out var next) && !next.IsGone ? next : null;
    }
}
