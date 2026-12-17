using System;
using System.Collections.Generic;

namespace Skp.Levels
{
    // A room owns its upper floor and checkpoint. Room zero also owns the starting floor.
    [Serializable]
    public sealed class RoomLayout
    {
        public int index;
        public List<LPlat> platforms = new();
        public List<LHaz> hazards = new();
        public List<LDoor> doors = new();
        public List<LItem> items = new();
        public List<LEnemy> enemies = new();
        public List<LLantern> lanterns = new();
        public List<LBell> bells = new();

        public readonly struct Boundary
        {
            public readonly int platforms, hazards, doors, items, enemies, lanterns, bells;
            public Boundary(LevelLayout layout)
            {
                platforms = layout.Plats.Count;
                hazards = layout.Haz.Count;
                doors = layout.Doors.Count;
                items = layout.Items.Count;
                enemies = layout.Enemies.Count;
                lanterns = layout.Lanterns.Count;
                bells = layout.Bells.Count;
            }
        }

        // Replace complete room slices backwards so object counts in later rooms cannot shift earlier indices.
        public static void Apply(LevelLayout level, RoomLayout[] rooms)
        {
            if (rooms == null || rooms.Length == 0) return;
            for (int i = level.Rooms - 1; i >= 0; i--)
            {
                var room = Array.Find(rooms, entry => entry.index == i);
                if (room == null) continue;
                var start = level.Boundaries[i];
                var end = level.Boundaries[i + 1];
                Replace(level.Plats, start.platforms, end.platforms, room.platforms);
                Replace(level.Haz, start.hazards, end.hazards, room.hazards);
                Replace(level.Doors, start.doors, end.doors, room.doors);
                Replace(level.Items, start.items, end.items, room.items);
                Replace(level.Enemies, start.enemies, end.enemies, room.enemies);
                Replace(level.Lanterns, start.lanterns, end.lanterns, room.lanterns);
                Replace(level.Bells, start.bells, end.bells, room.bells);
                level.Obstacles.RemoveAll(obstacle => obstacle.room == i);
            }
        }

        static void Replace<T>(List<T> list, int first, int end, List<T> replacement)
        {
            list.RemoveRange(first, end - first);
            list.InsertRange(first, replacement);
        }
    }
}
