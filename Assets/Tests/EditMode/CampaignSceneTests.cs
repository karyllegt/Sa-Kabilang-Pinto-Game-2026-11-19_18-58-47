using System.Linq;
using NUnit.Framework;
using Skp.Core;
using Skp.Dimensions;
using Skp.Levels;
using Skp.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Skp.Tests
{
    public class CampaignSceneTests
    {
        [Test]
        public void DoorsAndTrapsMeetTheirContactEdgeInEveryStagePreview()
        {
            for (int i = 0; i < 9; i++)
            {
                var scene = EditorSceneManager.OpenPreviewScene(CampaignScenes.PathFor(i));
                try
                {
                    var rooms = CampaignScenes.Rooms(scene);
                    CampaignScenes.AlignRootPreviews(rooms);
                    Assert.AreEqual(0, CampaignScenes.AlignRootPreviews(rooms), "Opening a stage twice must not shift roots");
                    var layout = SkpObstacleReport.Layout(i, "standard", Skp.Skills.SkillIds.All.Take(i).ToArray());
                    foreach (var p in rooms.SelectMany(r => r.GetComponentsInChildren<CampaignPiece>()))
                    {
                        if (p.category != CampaignPiece.Category.Hazard && p.category != CampaignPiece.Category.Door) continue;
                        var data = new RoomLayout();
                        p.AddTo(data);
                        var hazard = data.hazards.FirstOrDefault();
                        if (hazard?.kind == "curtain") continue;
                        var door = data.doors.FirstOrDefault();
                        bool hanging = hazard?.up ?? door.up;
                        double y = hazard?.y ?? door.y;
                        double height = hazard?.h ?? door.h;
                        float surface = LevelWorldFactory.Y(layout, hanging ? y : y + height);
                        var bounds = p.GetComponent<SpriteRenderer>().bounds;
                        float gap = hanging ? surface - bounds.max.y : bounds.min.y - surface;
                        Assert.That(gap, Is.InRange(-0.09f, 0.001f), scene.name + " " + p.name);
                    }
                }
                finally { EditorSceneManager.ClosePreviewScene(scene); }
            }
        }

        [Test]
        public void SavedStagesMatchTheRuntimeLayouts()
        {
            for (int i = 0; i < 9; i++)
            {
                var scene = EditorSceneManager.OpenPreviewScene(CampaignScenes.PathFor(i));
                try
                {
                    var config = CampaignScenes.Config(i);
                    var rooms = CampaignScenes.Rooms(scene);
                    var baked = CampaignScenes.Bake(rooms, config);
                    CollectionAssert.AreEqual(config.spec.editedRooms.Select(room => JsonUtility.ToJson(room)),
                        baked.Select(room => JsonUtility.ToJson(room)), config.name);
                    foreach (var piece in rooms.SelectMany(room => room.GetComponentsInChildren<CampaignPiece>(true)))
                        Assert.IsNotNull(piece.GetComponent<SpriteRenderer>().sprite, piece.name);
                }
                finally { EditorSceneManager.ClosePreviewScene(scene); }
            }
        }

        [Test]
        public void PastedEnemyUsesDestinationStageHeightAndAppearsOnlyOnce()
        {
            var scene = EditorSceneManager.OpenPreviewScene(CampaignScenes.PathFor(8));
            try
            {
                var config = CampaignScenes.Config(8);
                var rooms = CampaignScenes.Rooms(scene);
                var go = new GameObject("Pasted Tikbalang");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, scene);
                var marker = go.AddComponent<CampaignPiece>();
                marker.category = CampaignPiece.Category.Enemy;
                marker.dimension = Dim.Ordinary;
                marker.origin = new Vector2(11, 19);
                marker.source = JsonUtility.ToJson(new LEnemy
                {
                    t = "tik", x = 169, y = LevelLayout.GroundY(CampaignScenes.Config(7).spec) - 19 * 16 - 24,
                    w = 14, h = 24, m = 1, min = 132, max = 220, hp = 3, spd = 0.5
                });
                go.transform.position = new Vector3(15.25f, 28.5f, 0);
                void Check(int count)
                {
                    var baked = CampaignScenes.Bake(rooms, config);
                    var matches = baked.SelectMany(r => r.enemies).Where(e => e.t == "tik" &&
                        (e.x + e.w / 2) / LevelLayout.T == 15.25 &&
                        (LevelLayout.GroundY(config.spec) - e.y - e.h) / LevelLayout.T == 28.5).ToArray();
                    Assert.AreEqual(count, matches.Length);
                    if (count > 0) CollectionAssert.Contains(baked.Single(r => r.index == 1).enemies, matches[0]);
                }
                Check(1);
                go.SetActive(false);
                Check(0);
                go.SetActive(true);
                go.transform.SetParent(rooms[1].transform, true);
                Check(1);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void PastedBellKeepsItsScenePositionDropAndTimingOnTheBossStage()
        {
            var scene = EditorSceneManager.OpenPreviewScene(CampaignScenes.PathFor(8));
            try
            {
                var config = CampaignScenes.Config(8);
                var rooms = CampaignScenes.Rooms(scene);
                var go = new GameObject("Pasted bell");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, scene);
                var marker = go.AddComponent<CampaignPiece>();
                marker.category = CampaignPiece.Category.Bell;
                marker.dimension = Dim.Ordinary;
                marker.origin = new Vector2(5.5f, 53.5f);
                marker.source = JsonUtility.ToJson(new LBell
                    { x = 88, top = 1992, ground = 2064, period = 230, phase = 71 });
                go.transform.position = new Vector3(15.25f, 31.5f, 0);
                void Check(int count)
                {
                    var spec = JsonUtility.FromJson<LevelSpec>(JsonUtility.ToJson(config.spec));
                    spec.editedRooms = CampaignScenes.Bake(rooms, config);
                    var world = LevelWorldFactory.Build(LevelGenerator.Build(spec, 8, 1, 1, 1, _ => true));
                    var matches = world.Bells.Where(b => b.X == 15.25f && b.TopY == 31.5f).ToArray();
                    Assert.AreEqual(count, matches.Length);
                    if (count == 0) return;
                    Assert.AreEqual(27, matches[0].GroundY);
                    Assert.AreEqual(230, matches[0].Period);
                    Assert.AreEqual(71, matches[0].Phase);
                }
                Check(1);
                go.SetActive(false);
                Check(0);
                go.SetActive(true);
                go.transform.SetParent(rooms[1].transform, true);
                Check(1);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void ResizedThorns_KeepTheirVisibleBoundsAndOnlyHurtOnContact()
        {
            var scene = EditorSceneManager.OpenPreviewScene(CampaignScenes.PathFor(4));
            var view = new GameObject("Thorn test").AddComponent<LevelView>();
            try
            {
                var rooms = CampaignScenes.Rooms(scene);
                var config = rooms[0].config;
                var marker = rooms.SelectMany(r => r.GetComponentsInChildren<CampaignPiece>())
                    .First(p => p.category == CampaignPiece.Category.Hazard &&
                        JsonUtility.FromJson<LHaz>(p.source).kind == "thorns");
                marker.transform.localScale = Vector3.Scale(marker.transform.localScale, new Vector3(0.75f, 0.4072f, 1));
                var bounds = marker.GetComponent<SpriteRenderer>().bounds;
                var spec = JsonUtility.FromJson<LevelSpec>(JsonUtility.ToJson(config.spec));
                spec.editedRooms = CampaignScenes.Bake(rooms, config);
                var world = LevelWorldFactory.Build(LevelGenerator.Build(spec, config.index, 1, 1, 1, _ => false));
                var thorn = world.Hazards.Single(h => h.Kind == HazardKind.Thorns &&
                    Vector2.Distance(h.Rect.center, bounds.center) < 0.001f);
                Assert.Less(Vector2.Distance(thorn.Rect.size, bounds.size), 0.001f);

                var isolated = new PlayerWorld(world.Bounds);
                isolated.Hazards.Add(thorn);
                view.catalog = AssetDatabase.LoadAssetAtPath<LevelPrefabCatalog>("Assets/Art/Smooth/Interactions/WellCatalog.asset");
                view.Build(isolated, null);
                var piece = view.Root.GetChild(0).GetComponent<LevelPiece>();
                foreach (int state in new[] { 0, 1, 0 })
                {
                    piece.SetState(state);
                    Assert.Less(Vector2.Distance(piece.main.bounds.center, bounds.center), 0.001f);
                    Assert.Less(Vector2.Distance(piece.main.bounds.size, bounds.size), 0.001f);
                }

                var tuning = AssetDatabase.LoadAssetAtPath<PlayerTuning>("Assets/Data/PlayerTuning.asset");
                var difficulty = AssetDatabase.LoadAssetAtPath<DifficultyTable>("Assets/Data/DifficultyTable.asset").Get("standard");
                void CheckAt(float feet, bool hurt)
                {
                    var sim = new PlayerSim(tuning, difficulty, isolated);
                    sim.Position = new Vector2(bounds.center.x - sim.Size.x / 2, feet);
                    sim.Step(default);
                    Assert.AreEqual(sim.MaxVitality - (hurt ? 1 : 0), sim.Vitality, "feet at " + feet);
                }
                CheckAt(bounds.min.y - tuning.hitbox.y - 0.1f, false);
                CheckAt(bounds.min.y - tuning.hitbox.y + 0.1f, true);
                CheckAt(bounds.max.y - 0.1f, true);
                CheckAt(bounds.max.y + 0.1f, false);
                thorn.BurnTicks = 5;
                CheckAt(bounds.center.y, false);
            }
            finally
            {
                Object.DestroyImmediate(view.gameObject);
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [Test]
        public void MovingPiecesChangesWhereTalaLandsAndTakesDamage()
        {
            var scene = EditorSceneManager.OpenPreviewScene(CampaignScenes.PathFor(0));
            try
            {
                var rooms = CampaignScenes.Rooms(scene);
                var config = CampaignScenes.Config(0);
                var pieces = rooms.SelectMany(r => r.GetComponentsInChildren<CampaignPiece>()).ToArray();
                var ledge = pieces.First(p => p.category == CampaignPiece.Category.Platform && p.dimension == Dim.Ordinary);
                var spike = pieces.First(p => p.category == CampaignPiece.Category.Hazard && p.dimension == Dim.Ordinary);
                var oldSurface = (Vector2)ledge.transform.position + Vector2.up * 0.5f;
                var oldTrap = (Vector2)spike.transform.position;
                var delta = new Vector3(0, 2.5f);
                ledge.transform.position += delta;
                spike.transform.position += delta;
                var spec = JsonUtility.FromJson<LevelSpec>(JsonUtility.ToJson(config.spec));
                spec.editedRooms = CampaignScenes.Bake(rooms, config);
                // Round-trip the serialized placement data as a build would read it.
                spec = JsonUtility.FromJson<LevelSpec>(JsonUtility.ToJson(spec));
                var layout = LevelGenerator.Build(spec, 0, 1, 1, 1, _ => false);
                var world = LevelWorldFactory.Build(layout);
                var surface = oldSurface + (Vector2)delta;
                var trap = oldTrap + (Vector2)delta;
                var platform = world.Ledges.First(p => p.Rect.center.x == surface.x && p.Rect.yMax == surface.y);
                var hazard = world.Hazards.First(h => h.Rect.center == trap);
                Assert.IsFalse(world.Ledges.Any(p => p.Rect.center.x == oldSurface.x && p.Rect.yMax == oldSurface.y && p.Mask == Dim.Ordinary));
                Assert.IsFalse(world.Hazards.Any(h => h.Rect.center == oldTrap && h.Mask == Dim.Ordinary));

                var tuning = AssetDatabase.LoadAssetAtPath<PlayerTuning>("Assets/Data/PlayerTuning.asset");
                var difficulty = AssetDatabase.LoadAssetAtPath<DifficultyTable>("Assets/Data/DifficultyTable.asset").Get("standard");
                var isolated = new PlayerWorld(world.Bounds);
                isolated.Ledges.Add(platform);
                var sim = new PlayerSim(tuning, difficulty, isolated);
                foreach (var point in new[] { oldSurface, surface })
                {
                    sim.Position = point - Vector2.right * sim.Size.x / 2;
                    sim.Velocity = Vector2.down;
                    sim.Step(default);
                    Assert.AreEqual(point == surface, sim.Grounded);
                }
                isolated.Ledges.Clear();
                isolated.Hazards.Add(hazard);
                foreach (var point in new[] { oldTrap, trap })
                {
                    sim.Position = point - sim.Size / 2;
                    sim.Velocity = Vector2.zero;
                    sim.Step(default);
                    Assert.AreEqual(point == trap ? sim.MaxVitality - 1 : sim.MaxVitality, sim.Vitality);
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
