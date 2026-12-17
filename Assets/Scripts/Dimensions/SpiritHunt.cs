using Skp.Core;
using Skp.Levels;
using Skp.Player;
using UnityEngine;

namespace Skp.Dimensions
{
    /// <summary>One Spirit Realm encounter per life. Leaving the realm pauses alerted residents.</summary>
    public sealed class SpiritHunt
    {
        public const float AlertRadius = 8f;
        const float BaseSpeed = 2.6f; // tiles per second before stage scaling
        readonly int _stage;
        readonly Ledge[] _posts;
        readonly SpiritRoute _route;
        public readonly ShadowChaser[] Shadows;
        public float SpeedMultiplier { get; }

        internal SpiritHunt(PlayerSim sim, DifficultyMode difficulty, int stage, int rooms)
        {
            _stage = stage;
            float growth = difficulty.id switch
            {
                DifficultyId.Story => 1.10f,
                DifficultyId.Standard => 1.15f,
                _ => 1.20f
            };
            SpeedMultiplier = Mathf.Pow(growth, stage - 1);
            if (stage < 3 || !sim.World.Ledges.Exists(l => DimensionRules.Active(l.Mask, Dim.Spirit)))
            {
                Shadows = new[] { new ShadowChaser(difficulty.chaseFrames) };
                return;
            }

            _route = new SpiritRoute(sim.World);
            _posts = new Ledge[Mathf.Max(1, rooms)];
            for (int i = 0; i < _posts.Length; i++) _posts[i] = FindPost(sim, i);
            Shadows = new ShadowChaser[stage < 5 ? 1 : _posts.Length];
            for (int i = 0; i < Shadows.Length; i++) Shadows[i] = new ShadowChaser(i, _posts[i], sim.Size.x);
        }

        static Ledge FindPost(PlayerSim sim, int room)
        {
            float floor = LevelWorldFactory.RoomBottom(room);
            float target = floor + 4f;
            Ledge post = null;
            float best = float.MaxValue;
            foreach (var ledge in sim.World.Ledges)
            {
                var r = ledge.Rect;
                if (!DimensionRules.Active(ledge.Mask, Dim.Spirit)) continue;
                float score = Mathf.Abs(r.yMax - target);
                if (ledge.Kind != LedgeKind.Spirit) score += 5f;
                if (r.yMax < floor || r.yMax >= floor + LevelLayout.RoomTiles) score += LevelLayout.RoomTiles;
                if (score >= best) continue;
                best = score;
                post = ledge;
            }
            return post;
        }

        int Room(PlayerSim sim) => Mathf.Clamp(Mathf.FloorToInt(sim.Center.y / LevelLayout.RoomTiles), 0, _posts.Length - 1);

        internal void Enter(PlayerSim sim)
        {
            if (_route == null) return;
            int room = Room(sim);
            // A single roaming shadow must also be present when continuing at a high checkpoint.
            if (_stage < 5 && Mathf.FloorToInt(Shadows[0].Current.Position.y / LevelLayout.RoomTiles) != room)
                Shadows[0].Place(_posts[room]);
            _route.Target(sim, true);
            AlertResidents(sim.Position, room);
        }

        internal void Step(PlayerSim sim)
        {
            if (_route == null)
            {
                Shadows[0].Record(sim.Position, sim.Facing, sim.Anim, SpeedMultiplier);
                return;
            }
            _route.Target(sim);
            AlertResidents(sim.Position, Room(sim));
            float step = BaseSpeed * SpeedMultiplier * PlayerSim.Dt;
            foreach (var shadow in Shadows)
            {
                float x = sim.Position.x;
                foreach (var other in Shadows)
                {
                    if (other == shadow || !other.Pursuing || other.Standing != shadow.Standing) continue;
                    float dx = shadow.Current.Position.x - other.Current.Position.x;
                    if (Mathf.Abs(dx) < 1f)
                        x += (dx == 0 ? Mathf.Sign(shadow.HomeRoom - other.HomeRoom) : Mathf.Sign(dx)) * (1f - Mathf.Abs(dx));
                }
                shadow.Pursue(_route, x, step, sim.Tuning);
            }
        }

        void AlertResidents(Vector2 player, int room)
        {
            foreach (var shadow in Shadows)
            {
                Vector2 pos = shadow.Current.Position;
                bool alert = _stage < 5 || shadow.HomeRoom == room ||
                    (_stage >= 7 && shadow.HomeRoom == room + 1 && (pos - player).sqrMagnitude <= AlertRadius * AlertRadius);
                if (alert) shadow.Alert();
            }
        }
    }
}
