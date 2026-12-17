using System.IO;
using System.Linq;
using NUnit.Framework;
using Skp.Core;
using Skp.Dimensions;
using Skp.Levels;
using Skp.Player;
using Skp.Save;
using UnityEngine;

namespace Skp.Tests
{
    /// <summary>M4: level session (exit lock, checkpoints, resume, completion), level mechanics and the completability bot.</summary>
    public class LevelSessionTests
    {
        PlayerTuning _t;
        DifficultyTable _table;
        DifficultyCurve _curve;
        string _dir;
        SaveService _save;

        [SetUp]
        public void SetUp()
        {
            _t = ScriptableObject.CreateInstance<PlayerTuning>();
            _table = ScriptableObject.CreateInstance<DifficultyTable>();
            _curve = ScriptableObject.CreateInstance<DifficultyCurve>();
            _dir = Path.Combine(Path.GetTempPath(), "skp_level_tests_" + System.Guid.NewGuid().ToString("N"));
            _save = new SaveService(_dir);
            _save.Load();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_t); Object.DestroyImmediate(_table); Object.DestroyImmediate(_curve);
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        LevelSession Session(int lv, string df = "standard", ResumeState resume = null) =>
            new LevelSession(LevelCatalog.Defaults()[lv], new LevelRequest { Level = lv, Difficulty = df, Resume = resume }, _t, _table, _curve, _save);

        // ------------------------------------------------------------ session

        [Test]
        public void Start_AtSpawnLantern_WithDifficultyRamp()
        {
            var s = Session(2, "nightmare");
            Assert.AreEqual(15f, s.Sim.Center.x, 1e-4f);
            Assert.AreEqual(0f, s.Sim.Position.y, 1e-4f);
            Assert.AreEqual(60, s.Sim.Invulnerable, "60 ticks of grace at level start");
            Assert.IsTrue(s.Sim.Shadow.Resident, "stage 3 has no shadow spawn delay");
            Assert.AreEqual(1.2f * 1.2f, s.Sim.Hunt.SpeedMultiplier, 1e-5f);
            Assert.AreEqual(1.25f * 1.04f, s.Sim.EnemySpeedMult, 1e-5f);
            Assert.AreEqual(3, s.Sim.MaxVitality);
        }

        [Test]
        public void Tikbalang_PatrolsBothEdgesOfTheCurrentPlatform()
        {
            foreach (int width in new[] { 6, 32 })
            {
                var layout = new LevelLayout { W = 512, H = 400, Y0 = 352 };
                int x = width == 32 ? 0 : 12;
                layout.Plats.Add(new LPlat { x = 16 * x, y = 352, w = 16 * width, h = 8, m = 1, kind = width == 32 ? "floor" : "wood" });
                layout.Enemies.Add(new LEnemy { t = "tik", x = 240, y = 329, w = 14, h = 24, m = 1, min = 200, max = 260, spd = 0.5 });
                var world = LevelWorldFactory.Build(layout);
                var horse = world.Enemies.Single();
                Assert.AreEqual(x, horse.MinX);
                Assert.AreEqual(x + width, horse.MaxX);
                Assert.AreEqual(0, horse.Position.y);
                var sim = new PlayerSim(_t, _table.Get("standard"), world);
                bool left = false, right = false;
                sim.Invulnerable = 5000;
                for (int i = 0; i < 2000; i++)
                {
                    sim.Position = new Vector2(5, 10);
                    sim.Velocity = Vector2.zero;
                    sim.Step(default);
                    Assert.GreaterOrEqual(horse.Position.x, x);
                    Assert.LessOrEqual(horse.Position.x + horse.Size.x, x + width);
                    left |= horse.Position.x == x;
                    right |= horse.Position.x + horse.Size.x == x + width;
                }
                Assert.IsTrue(left && right);
            }
        }

        PlayerSim SpiritRoom(int stage, string difficulty = "standard")
        {
            var world = new PlayerWorld(new Rect(0, -3, 32, 70));
            for (int floor = 0; floor < 66; floor += LevelLayout.RoomTiles)
            {
                world.Ledges.Add(new Ledge(new Rect(0, floor - 1, 32, 1), Dim.All, LedgeKind.Floor));
                for (int y = 4; y < LevelLayout.RoomTiles; y += 4)
                    world.Ledges.Add(new Ledge(new Rect(9, floor + y - 1, 14, 1), Dim.Spirit, LedgeKind.Spirit));
            }
            var sim = new PlayerSim(_t, _table.Get(difficulty), world, stage, 3);
            sim.Position = new Vector2(10, 4);
            sim.SetDimension(Dim.Spirit);
            return sim;
        }

        [Test]
        public void Anino_SpeedCompoundsAndResidentsStartImmediately()
        {
            foreach (var (mode, rate) in new[] { ("story", 1.10f), ("standard", 1.15f), ("nightmare", 1.20f) })
            {
                var early = SpiritRoom(2, mode);
                Assert.IsFalse(early.Shadow.Active);
                Assert.AreEqual(rate, early.Hunt.SpeedMultiplier, 1e-5f);
                float prev = 0;
                for (int stage = 3; stage <= 9; stage++)
                {
                    var sim = SpiritRoom(stage, mode);
                    Assert.IsTrue(sim.Shadow.Pursuing);
                    var start = sim.Shadow.Current.Position;
                    sim.Step(default);
                    float moved = (sim.Shadow.Current.Position - start).magnitude;
                    Assert.Greater(moved, 0);
                    if (prev > 0) Assert.AreEqual(prev * rate, moved, 0.00001f);
                    prev = moved;
                }
            }
        }

        [Test]
        public void Anino_RunsToEdgeJumpsUnderGravityAndDropsThroughOneWayPlatforms()
        {
            var world = new PlayerWorld(new Rect(0, -3, 32, 30));
            var floor = new Ledge(new Rect(0, -1, 32, 1), Dim.All, LedgeKind.Floor);
            var first = new Ledge(new Rect(4, 3, 5, 1), Dim.Spirit, LedgeKind.Spirit);
            var second = new Ledge(new Rect(11, 6, 4, 1), Dim.Spirit, LedgeKind.Spirit);
            world.Ledges.AddRange(new[] { floor, first, second });
            var sim = new PlayerSim(_t, _table.Get("standard"), world, 3);
            sim.Invulnerable = 1000;
            sim.Position = new Vector2(13, 7);
            sim.SetDimension(Dim.Spirit);
            var shadow = sim.Shadow;
            sim.Step(default);
            Assert.AreSame(first, shadow.Standing);
            Assert.AreEqual(first.Rect.yMax, shadow.Current.Position.y);
            bool rose = false, fell = false;
            for (int i = 0; i < 150 && shadow.Standing != second; i++)
            {
                float vy = shadow.VerticalSpeed;
                bool airborne = shadow.Standing == null;
                sim.Step(default);
                if (shadow.Standing != null) continue;
                if (airborne) Assert.Less(shadow.VerticalSpeed, vy, "gravity applies every airborne tick");
                rose |= shadow.VerticalSpeed > 0;
                fell |= shadow.VerticalSpeed < 0;
            }
            Assert.IsTrue(rose && fell);
            Assert.AreSame(second, shadow.Standing);
            Assert.AreEqual(7, shadow.Current.Position.y);
            sim.Position = new Vector2(12, 0);
            sim.Step(default);
            Assert.Less(shadow.VerticalSpeed, 0);
            Assert.IsTrue(sim.StunShadow(90));
            for (int i = 0; i < 40; i++) sim.Step(default);
            Assert.AreSame(floor, shadow.Standing, "a stunned shadow must fall and land");
            Assert.AreEqual(0, shadow.Current.Position.y);
        }

        [Test]
        public void Anino_ResidentsAccumulateOnlyInSpiritAndResetOnDeath()
        {
            var sim = SpiritRoom(5);
            Assert.AreEqual(3, sim.Shadows.Length);
            sim.Position = new Vector2(16, 21);
            sim.Step(default);
            Assert.IsFalse(sim.Shadows[1].Pursuing, "stage 5 requires entry");
            sim.Position = new Vector2(16, 22);
            sim.Step(default);
            Assert.AreEqual(2, sim.Shadows.Count(s => s.Pursuing));
            var paused = sim.Shadow.Current.Position;
            sim.SetDimension(Dim.Ordinary);
            sim.Step(default);
            Assert.AreEqual(paused, sim.Shadow.Current.Position);
            sim.SetDimension(Dim.Spirit);
            sim.Step(default);
            Assert.AreNotEqual(paused, sim.Shadow.Current.Position);
            Assert.AreEqual(2, sim.Shadows.Count(s => s.Pursuing));
            sim.World.Lanterns.Add(Vector2.zero);
            sim.Die();
            sim.Respawn();
            Assert.IsFalse(sim.Shadows.Any(s => s.Pursuing));
        }

        [Test]
        public void Anino_ResidentWaitsAtUpperCheckpointAndBoltOnlyStunsTheShadowHit()
        {
            var single = SpiritRoom(3);
            single.SetDimension(Dim.Ordinary);
            single.Position = new Vector2(13, 22);
            single.SetDimension(Dim.Spirit);
            Assert.Greater(single.Shadow.Current.Position.y, 22);

            var sim = SpiritRoom(5);
            var second = sim.Shadows[1];
            sim.Position = second.Current.Position;
            sim.Step(default);
            Assert.AreEqual(DamageSource.Shadow, sim.LastDamageSource);
            Assert.AreEqual(sim.MaxVitality - 1, sim.Vitality);
            sim.Bolts.Add(new Bolt { Position = second.Current.Position + sim.Size * 0.5f, Life = 10 });
            sim.Step(default);
            Assert.Greater(second.StunTicks, 0);
            Assert.AreEqual(0, sim.Shadow.StunTicks);
            Assert.AreEqual(0, sim.Bolts.Count);
        }

        [Test]
        public void Anino_StageSevenCanWakeTheRoomAboveAndWardStunsBoth()
        {
            var sim = SpiritRoom(7);
            sim.Position = new Vector2(2, 20);
            sim.Step(default);
            Assert.IsFalse(sim.Shadows[1].Pursuing);
            sim.Invulnerable = 1000;
            for (int i = 0; i < 165; i++)
            {
                sim.Position = new Vector2(16, 20);
                sim.Velocity = Vector2.zero;
                sim.Step(default);
            }
            Assert.AreEqual(2, sim.Shadows.Count(s => s.Pursuing));
            sim.Step(new PlayerInputFrame { WardPressed = true });
            Assert.AreEqual(2, sim.Shadows.Count(s => s.StunTicks > 0));
            Assert.IsFalse(sim.Shadows.Any(s => s.CanHurt));
        }

        [Test]
        public void Exit_StaysLocked_UntilTheLetter_ThenCompletes()
        {
            var s = Session(0);
            int locked = 0; string msg = null; bool done = false;
            s.LockedExit += () => locked++;
            s.Message += m => msg = m;
            s.LevelCompleted += () => done = true;
            s.TryExit();
            Assert.AreEqual(1, locked);
            Assert.AreEqual(LevelSession.LockedMessage, msg);
            Assert.IsFalse(done);
            Assert.AreEqual(1, _save.Data.unlocked);

            // pick up the letter (any route) by standing on it
            var clue = s.World.Items.First(i => i.Kind == ItemKind.Clue && i.Mask == Dim.Ordinary);
            s.Sim.Position = new Vector2(clue.Rect.center.x - s.Sim.Size.x / 2, clue.Rect.y);
            s.Sim.Step(new PlayerInputFrame());
            Assert.IsTrue(s.Sim.HasClue);
            Assert.IsTrue(s.World.Items.Where(i => i.Kind == ItemKind.Clue).All(i => i.Got), "every copy of the letter is taken");

            int scoreBefore = s.Sim.Score;
            s.TryExit();
            Assert.IsTrue(done);
            Assert.AreEqual(scoreBefore + 500 + 5 * 50, s.Sim.Score, "completion bonus: 500 + 50 per life left");
            Assert.AreEqual(2, _save.Data.unlocked, "next node unlocked");
            Assert.IsFalse(_save.Data.cleared);
            Assert.IsTrue(_save.Data.HasContinue);
            Assert.AreEqual(1, _save.Data.cont.lv, "Continue starts level 2");
            Assert.AreEqual(0, _save.Data.cont.cp);
            Assert.AreEqual(2, new SaveService(_dir).Load().unlocked, "persisted: a fresh service reads the unlock");
        }

        [Test]
        public void Lantern_SavesCheckpoint_AndContinueResumesThere()
        {
            var s = Session(1);
            var lantern = s.World.Lanterns[2];
            s.Sim.Position = new Vector2(lantern.x - s.Sim.Size.x / 2, lantern.y);
            s.Sim.Vitality = 2; s.Sim.Score = 777;
            s.Sim.Step(new PlayerInputFrame());
            Assert.AreEqual(2, s.Sim.Checkpoint);
            var cont = new SaveService(_dir).Load().cont;
            Assert.IsTrue(cont.active);
            Assert.AreEqual(1, cont.lv);
            Assert.AreEqual(2, cont.cp);
            Assert.AreEqual(3, cont.vit, "lantern +1 vitality is saved");
            Assert.AreEqual(877, cont.score, "lantern +100 score is saved");

            var resumed = Session(1, "standard", cont);
            Assert.AreEqual(2, resumed.Sim.Checkpoint);
            Assert.AreEqual(lantern.x, resumed.Sim.Center.x, 1e-4f);
            Assert.AreEqual(lantern.y, resumed.Sim.Position.y, 1e-4f);
            Assert.AreEqual(3, resumed.Sim.Vitality);
            Assert.AreEqual(877, resumed.Sim.Score);
            Assert.AreEqual(GameSession.FromSave(_save.Data).Level, 1, "Continue picks the saved level");
        }

        [Test]
        public void Death_RespawnsAtTheLastLantern()
        {
            var s = Session(0);
            var lantern = s.World.Lanterns[1];
            s.Sim.Position = new Vector2(lantern.x - s.Sim.Size.x / 2, lantern.y);
            s.Sim.Step(new PlayerInputFrame());
            s.Sim.Die();
            for (int i = 0; i < 75; i++) s.Sim.Step(new PlayerInputFrame());
            Assert.AreEqual(PlayerLife.Playing, s.Sim.Life);
            Assert.AreEqual(lantern.x, s.Sim.Center.x, 1e-4f);
            Assert.AreEqual(4, s.Sim.Lives);
        }

        [Test]
        public void GameOver_ClearsTheResumePoint()
        {
            var s = Session(0, "nightmare");
            s.SaveCheckpoint();
            Assert.IsTrue(_save.Data.HasContinue);
            bool over = false;
            s.GameOver += () => over = true;
            for (int d = 0; d < 4; d++) { s.Sim.Die(); for (int i = 0; i < 75; i++) s.Sim.Step(new PlayerInputFrame()); }
            Assert.IsTrue(over);
            Assert.IsFalse(new SaveService(_dir).Load().HasContinue);
        }

        [Test]
        public void FinalLevel_SetsCleared_AndClearsContinue()
        {
            var spec = LevelCatalog.Defaults()[8];
            var s = new LevelSession(spec, new LevelRequest { Level = 8, Difficulty = "standard" }, _t, _table, _curve, _save);
            ProgressRules.Unlock(_save.Data, 9);
            s.TryExit(); // the boss level has no letter to find
            Assert.IsTrue(s.Completed);
            Assert.IsTrue(_save.Data.cleared);
            Assert.IsFalse(_save.Data.HasContinue);
        }

        // ------------------------------------------------------------ mechanics

        static PlayerWorld Flat()
        {
            var w = new PlayerWorld(new Rect(-50, -50, 200, 200));
            w.Ledges.Add(new Ledge(new Rect(-50, -1, 200, 1), Dim.All, LedgeKind.Floor));
            w.Lanterns.Add(new Vector2(-40, 0));
            return w;
        }

        PlayerSim Sim(PlayerWorld w) => new PlayerSim(_t, _table.Get(DifficultyId.Standard), w);
        static PlayerSim At(PlayerSim s, float cx, float y) { s.Position = new Vector2(cx - s.Size.x / 2, y); s.Grounded = false; return s; }

        [Test]
        public void CrumblingLedge_Falls42TicksAfterLanding_ReturnsAfter220()
        {
            var w = Flat();
            var c = new Ledge(new Rect(0, 2, 3, 0.5f), Dim.Ordinary, LedgeKind.Crumble);
            w.Ledges.Add(c);
            var s = At(Sim(w), 1.5f, 2.5f);
            int fell = 0; s.LedgeCrumbled += _ => fell++;
            s.Step(new PlayerInputFrame());
            Assert.AreSame(c, s.Standing);
            Assert.AreEqual(42, c.CrumbleTimer);
            for (int i = 0; i < 41; i++) s.Step(new PlayerInputFrame());
            Assert.IsFalse(c.IsGone);
            s.Step(new PlayerInputFrame());
            Assert.IsTrue(c.IsGone);
            Assert.AreEqual(1, fell);
            for (int i = 0; i < 30; i++) s.Step(new PlayerInputFrame());
            Assert.AreEqual(0f, s.Position.y, 1e-4f, "fell through to the floor");
            for (int i = 0; i < 220; i++) s.Step(new PlayerInputFrame());
            Assert.IsFalse(c.IsGone, "back after 220 ticks");
        }

        [Test]
        public void MovingLedge_CarriesTala()
        {
            var w = Flat();
            var m = new Ledge(new Rect(5, 3, 5, 0.5f), Dim.Ordinary, LedgeKind.Moving) { BaseX = 5, Amplitude = 8.4f, Speed = .015f, Phase = 0 };
            w.Ledges.Add(m);
            var s = At(Sim(w), 7.5f, 3.5f);
            s.Step(new PlayerInputFrame());
            Assert.AreSame(m, s.Standing);
            float offset = s.Position.x - m.Rect.x;
            for (int i = 0; i < 60; i++) s.Step(new PlayerInputFrame());
            Assert.AreSame(m, s.Standing, "still on board");
            Assert.AreEqual(offset, s.Position.x - m.Rect.x, 0.02f, "moved with the ledge");
            Assert.Greater(Mathf.Abs(m.Rect.x - 5f), 0.5f, "the ledge did move");
        }

        [Test]
        public void Pickups_Flame_Fragment_Letter()
        {
            var w = Flat();
            w.Items.Add(new Item { Rect = new Rect(0, 0, 0.9f, 0.9f), Mask = Dim.Ordinary, Kind = ItemKind.Flame });
            w.Items.Add(new Item { Rect = new Rect(2, 0, 0.9f, 0.9f), Mask = Dim.Ordinary, Kind = ItemKind.Shard });
            w.Items.Add(new Item { Rect = new Rect(4, 0, 0.9f, 0.9f), Mask = Dim.Spirit, Kind = ItemKind.Clue });
            var s = At(Sim(w), 0.4f, 0);
            s.Flame = 50;
            s.Step(new PlayerInputFrame());
            Assert.AreEqual(65, s.Flame, "+15 flame");
            Assert.AreEqual(10, s.Score);
            At(s, 2.4f, 0); s.Step(new PlayerInputFrame());
            Assert.AreEqual(1, s.Shards);
            Assert.AreEqual(105, s.MaxFlame, "max flame +5");
            Assert.AreEqual(105, s.Flame, "refilled");
            At(s, 4.4f, 0); s.Step(new PlayerInputFrame());
            Assert.IsFalse(s.HasClue, "the Spirit letter cannot be taken from the Waking World");
            s.SetDimension(Dim.Spirit); s.Step(new PlayerInputFrame());
            Assert.IsTrue(s.HasClue);
            Assert.AreEqual(10 + 200 + 150, s.Score);
        }

        [Test]
        public void Anino_Patrols_BouncesAtEdges_HurtsOnContact_WardKillsIt()
        {
            var w = Flat();
            var e = new Enemy { Kind = EnemyKind.Anino, Position = new Vector2(2, 0), Size = new Vector2(10 / 16f, 11 / 16f), Mask = Dim.Ordinary, Hp = 1, Speed = .55f, Dir = 1, MinX = 1.25f, MaxX = 4.75f };
            w.Enemies.Add(e);
            var s = At(Sim(w), 10, 0);
            bool turned = false;
            for (int i = 0; i < 200; i++) { s.Step(new PlayerInputFrame()); if (e.Dir < 0) turned = true; }
            Assert.IsTrue(turned, "turns at the patrol edge");
            Assert.GreaterOrEqual(e.Position.x, e.MinX - 1e-4f);
            Assert.LessOrEqual(e.Position.x + e.Size.x, e.MaxX + 1e-4f);

            At(s, e.Center.x, 0);
            s.Step(new PlayerInputFrame());
            Assert.AreEqual(3, s.Vitality, "contact hurts through CanBeHurt");
            s.Invulnerable = 1000;
            At(s, e.Center.x + 1, 0);
            s.Step(new PlayerInputFrame { WardPressed = true });
            Assert.IsTrue(e.Dead, "a ward kills an Anino");
            Assert.AreEqual(1, s.Kills);
        }

        [Test]
        public void Root_StrikesOnlyInItsWindow_Thorns_BlockUntilBurnt()
        {
            var w = Flat();
            var root = new Hazard(new Rect(0, 0, 0.75f, 1), Dim.Ordinary, HazardKind.Root) { Phase = 0 };
            w.Hazards.Add(root);
            var s = At(Sim(w), 0.375f, 0);
            s.Invulnerable = 0;
            int hits = 0; s.Hurt += _ => hits++;
            for (int i = 0; i < 108; i++) { s.Step(new PlayerInputFrame()); s.Position = new Vector2(0.375f - s.Size.x / 2, 0); }
            Assert.AreEqual(0, hits, "dormant and warning phases are safe");
            for (int i = 0; i < 4; i++) { s.Step(new PlayerInputFrame()); s.Position = new Vector2(0.375f - s.Size.x / 2, 0); }
            Assert.AreEqual(1, hits, "strikes at tick 110 of 150");

            var w2 = Flat();
            var thorns = new Hazard(new Rect(3, 0, 1, 130 / 16f), Dim.Ordinary, HazardKind.Thorns);
            w2.Hazards.Add(thorns);
            var t = At(Sim(w2), 3.5f, 0);
            t.Step(new PlayerInputFrame());
            Assert.AreEqual(3, t.Vitality);
            thorns.BurnTicks = 600; t.Invulnerable = 0;
            t.Step(new PlayerInputFrame());
            Assert.AreEqual(3, t.Vitality, "burnt thorns let her through");
        }

        // ------------------------------------------------------------ the completability bot

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void Bot_CompletesLevel_FromSpawn_OnStandard_WithTheBaseKit(int lv)
        {
            var d = _table.Get("standard");
            var layout = LevelGenerator.Build(LevelCatalog.Defaults()[lv], lv, LevelSession.Exact(d.hazardMult), LevelSession.Exact(d.enemyMult), LevelSession.Exact(d.floodMult), _ => false);
            var bot = new LevelBot(layout, _t, d);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var r = bot.Run();
            TestContext.WriteLine($"Level {lv + 1}: {r} in {sw.ElapsedMilliseconds} ms");
            Assert.IsTrue(r.ClueReachable, "letter reachable: " + r);
            Assert.IsTrue(r.ExitReachableAfterClue, "exit reachable after the letter: " + r);
            for (int i = 0; i < r.LanternReachable.Length; i++) Assert.IsTrue(r.LanternReachable[i], $"lantern {i} (room {i - 1} top) unreachable: {r}");
            // survivable: hits on the gentlest run stay below starting vitality plus one heart per lantern lit on the way
            Assert.Less(r.HitsOnExitPath, d.vitality + layout.Rooms, "too many unavoidable hits: " + r);
        }
    }
}
