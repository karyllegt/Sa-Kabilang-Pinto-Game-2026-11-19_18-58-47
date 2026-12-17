using System;
using Skp.Core;
using Skp.Enemies;
using Skp.Player;
using Skp.Save;
using Skp.Skills;
using UnityEngine;

namespace Skp.Levels
{
    /// <summary>
    /// One run of one level, without any scene: generates the layout, builds the world and the player,
    /// applies the difficulty ramp, saves a checkpoint at every lantern, keeps the exit locked until the
    /// letter is found, completes the level (score bonus, unlock, next-level resume point) and handles
    /// game over. The Level scene's <see cref="LevelRunner"/> drives it; tests drive it directly.
    /// </summary>
    public class LevelSession
    {
        public const string LockedMessage = "LOCKED - find the clue hidden in this tower first";

        public readonly LevelSpec Spec;
        public readonly int Level;
        public readonly int Loop;
        public readonly string DifficultyKey;
        public readonly DifficultyMode Difficulty;
        public readonly LevelLayout Layout;
        public readonly PlayerWorld World;
        public readonly PlayerSim Sim;
        readonly SaveService _save;
        /// <summary>The learned skills (saved in the save file).</summary>
        public readonly SkillService Skills;
        public readonly SkillTuning SkillTuning;
        /// <summary>The Bellkeeper on the boss level, else null.</summary>
        public readonly Bellkeeper Boss;
        public readonly DifficultyCurve Curve;

        /// <summary>The skill this level's letter teaches (empty on the boss level and in Endless).</summary>
        public string LetterSkill => Spec.endless ? "" : Spec.skill ?? "";
        /// <summary>The skill learned in this run (shown on the Level Clear box), or null.</summary>
        public string LearnedThisRun { get; private set; }
        /// <summary>The letter was read this run and its skill was new (NEW SKILL) or already known (SKILL KNOWN).</summary>
        public bool LetterSkillWasNew { get; private set; }

        public bool Completed { get; private set; }
        public bool Over { get; private set; }

        public event Action<string> Message;
        public event Action LockedExit;
        public event Action LevelCompleted;
        public event Action GameOver;
        /// <summary>The letter was picked up: skill id (may be empty) and whether it was newly learned. Raised before the letter dialog.</summary>
        public event Action<string, bool> LetterRead;

        public LevelSession(LevelSpec spec, LevelRequest req, PlayerTuning tuning, DifficultyTable table, DifficultyCurve curve, SaveService save,
                            SkillTuning skillTuning = null)
        {
            Spec = spec;
            Level = req.Level;
            Loop = req.Loop;
            DifficultyKey = req.Difficulty;
            Difficulty = table.Get(req.Difficulty);
            _save = save;
            Skills = new SkillService(save);
            SkillTuning = skillTuning != null ? skillTuning : SkillLibrary.Tuning;
            var data = save.Data;
            Layout = LevelGenerator.Build(spec, Level, Exact(Difficulty.hazardMult), Exact(Difficulty.enemyMult), Exact(Difficulty.floodMult),
                                          id => ProgressRules.HasSkill(data, id), Loop, GenOptions.From(curve, curve != null ? curve.obstacles : null));
            World = LevelWorldFactory.Build(Layout);
            Sim = new PlayerSim(tuning, Difficulty, World, Mathf.Max(1, Level + 1), Layout.Rooms)
                { Skills = Skills, SkillTuning = SkillTuning };
            // Heart Charm: one more heart on every level start
            if (Skills.Has(SkillIds.Heart)) { Sim.MaxVitality += SkillTuning.heartBonus; Sim.Vitality = Sim.MaxVitality; }

            int ramp = Mathf.Max(0, Level);
            if (!Sim.Shadow.Resident && curve != null)
                Sim.SetChaseDelay(curve.ChaseFrames(Difficulty.chaseFrames, ramp));
            Sim.EnemySpeedMult = curve != null ? curve.EnemySpeed(Difficulty.speedMult, ramp) : Difficulty.speedMult * (1f + 0.02f * ramp);
            Curve = curve;
            // the flood rises 5 percent faster per level (the prototype builds it from the base difficulty)
            if (World.Flood != null) World.Flood.Speed *= curve != null ? curve.FloodFactor(ramp) : 1f + 0.05f * ramp;
            // the Bellkeeper wakes when Tala lights the arena lantern (or at once when she continues from it)
            if (World.Arena != null)
            {
                Boss = new Bellkeeper(World.Arena, Difficulty.bossHp, World.Bounds.width, Difficulty.bossCooldown);
                Sim.Boss = Boss;
                Sim.LanternLit += k => { if (k >= Layout.Rooms) Boss.Activate(); };
            }

            var resume = req.Resume;
            if (resume != null && resume.active)
            {
                Sim.BeginAt(resume.cp);
                Sim.Vitality = Mathf.Clamp(resume.vit, 1, Sim.MaxVitality);
                Sim.Flame = Mathf.Clamp(resume.flame, 0, Sim.MaxFlame);
                if (!Sim.InfiniteLives && resume.lives >= 0) Sim.Lives = resume.lives;
                Sim.Score = resume.score;
                Sim.Shards = resume.shards;
                if (resume.clue)
                {
                    Sim.HasClue = true;
                    foreach (var it in World.Items) if (it.Kind == ItemKind.Clue) it.Got = true;
                }
            }
            else Sim.BeginAt(0);
            if (Boss != null && Sim.Checkpoint >= Layout.Rooms) Boss.Activate();

            Sim.LanternLit += _ => SaveCheckpoint();
            Sim.ExitRequested += _ => TryExit();
            Sim.OutOfLives += OnGameOver;
            Sim.ClueFound += OnLetter;
        }

        /// <summary>The letter teaches its skill once, saved at once; on a replay it is already known.</summary>
        void OnLetter()
        {
            string id = LetterSkill;
            bool fresh = false;
            if (!string.IsNullOrEmpty(id))
            {
                fresh = Skills.Learn(id);
                if (fresh) { LearnedThisRun = id; Sim.OnSkillLearned(id); }
            }
            LetterSkillWasNew = fresh;
            LetterRead?.Invoke(id, fresh);
        }

        /// <summary>Recovers the exact decimal behind a float multiplier (0.6f -> 0.6) so generation matches the prototype's doubles.</summary>
        public static double Exact(float f) => Math.Round(f, 6);

        public void SaveCheckpoint()
        {
            _save.Data.cont = Snapshot(Level, Sim.Checkpoint, Sim.Vitality, Sim.Flame, Sim.HasClue, Sim.Shards);
            _save.Save();
        }

        ResumeState Snapshot(int lv, int cp, int vit, int flame, bool clue, int shards) => new ResumeState
        {
            active = true, lv = lv, dfKey = DifficultyKey, loop = Loop, cp = cp, vit = vit, flame = flame,
            lives = Sim.InfiniteLives ? -1 : Sim.Lives, score = Sim.Score, clue = clue, shards = shards,
        };

        public void TryExit()
        {
            if (Completed || Over) return;
            if (World.NeedClue && !Sim.HasClue)
            {
                LockedExit?.Invoke();
                Message?.Invoke(LockedMessage);
                return;
            }
            Complete();
        }

        void Complete()
        {
            Completed = true;
            Sim.Score += 500 + (Sim.InfiniteLives ? 0 : Mathf.Max(0, Sim.Lives) * 50);
            var data = _save.Data;
            if (Spec.endless)
            {
                if (Sim.Score > data.best) data.best = Sim.Score;
                data.cont = new ResumeState { active = true, lv = -1, dfKey = DifficultyKey, loop = Loop + 1, vit = Sim.Vitality, flame = Sim.Flame,
                                              lives = Sim.Lives, score = Sim.Score };
            }
            else
            {
                ProgressRules.CompleteLevel(data, Level);
                data.cont = Level >= ProgressRules.FinalLevelIndex
                    ? new ResumeState()
                    : Snapshot(Level + 1, 0, Sim.MaxVitality, 100, false, 0);
            }
            _save.Save();
            LevelCompleted?.Invoke();
        }

        void OnGameOver()
        {
            if (Over) return;
            Over = true;
            var data = _save.Data;
            if (Spec.endless && Sim.Score > data.best) data.best = Sim.Score;
            // Out of lives: the night starts over; there is nothing to continue.
            data.cont = new ResumeState();
            _save.Save();
            GameOver?.Invoke();
        }
    }
}
