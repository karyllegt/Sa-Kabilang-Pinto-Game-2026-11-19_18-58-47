#if UNITY_EDITOR
using Skp.Dimensions;
using UnityEngine;

namespace Skp.Levels
{
    public sealed class CampaignPiece : MonoBehaviour
    {
        public enum Category { Platform, Hazard, Door, Pickup, Enemy, Lantern, Bell }
        [HideInInspector] public Category category;
        [HideInInspector] public int order;
        [HideInInspector] public Dim dimension;
        [HideInInspector] public Vector2 origin;
        [HideInInspector] public string source;

        public Vector2 Offset => (Vector2)transform.position - origin;

        // A change in scale can be the only edit in an otherwise untouched room.
        public bool HasResizedThorns => category == Category.Hazard &&
            TryResizedThornBounds(JsonUtility.FromJson<LHaz>(source), out _);

        bool TryResizedThornBounds(LHaz hazard, out Bounds bounds)
        {
            bounds = default;
            if (hazard.kind != "thorns" || !TryGetComponent(out SpriteRenderer renderer) || !renderer.sprite)
                return false;
            bounds = renderer.bounds;
            return System.Math.Abs(bounds.size.x * LevelLayout.T - hazard.w) > 0.001 ||
                   System.Math.Abs(bounds.size.y * LevelLayout.T - hazard.h) > 0.001;
        }

        public void AddTo(RoomLayout room, LevelSpec stage = null)
        {
            double dx = Offset.x * LevelLayout.T;
            double dy = -Offset.y * LevelLayout.T;
            switch (category)
            {
                case Category.Platform:
                    var platform = JsonUtility.FromJson<LPlat>(source);
                    platform.x += dx;
                    platform.y += dy;
                    if (platform.kind == "moving") platform.bx += dx;
                    room.platforms.Add(platform);
                    break;
                case Category.Hazard:
                    var hazard = JsonUtility.FromJson<LHaz>(source);
                    if (TryResizedThornBounds(hazard, out var bounds))
                    {
                        // The sprite pivot is offset from the wall's centre. Use both
                        // visible edges and convert from world units to top-down pixels.
                        double ground = stage != null ? LevelLayout.GroundY(stage)
                            : hazard.y + hazard.h * 0.5 + origin.y * LevelLayout.T;
                        hazard.x = bounds.min.x * LevelLayout.T;
                        hazard.y = ground - bounds.max.y * LevelLayout.T;
                        hazard.w = bounds.size.x * LevelLayout.T;
                        hazard.h = bounds.size.y * LevelLayout.T;
                    }
                    else
                    {
                        hazard.x += dx;
                        hazard.y += dy;
                    }
                    room.hazards.Add(hazard);
                    break;
                case Category.Door:
                    var door = JsonUtility.FromJson<LDoor>(source);
                    door.x += dx;
                    door.y += dy;
                    room.doors.Add(door);
                    break;
                case Category.Pickup:
                    var item = JsonUtility.FromJson<LItem>(source);
                    item.x += dx;
                    item.y += dy;
                    room.items.Add(item);
                    break;
                case Category.Enemy:
                    var enemy = JsonUtility.FromJson<LEnemy>(source);
                    // A pasted enemy retains the source tower's pixel coordinates. Its
                    // transform marks its feet, so recover the original stage origin.
                    if (stage != null)
                    {
                        double sourceGround = enemy.y + enemy.h + origin.y * LevelLayout.T;
                        double shift = LevelLayout.GroundY(stage) - sourceGround;
                        if (System.Math.Abs(shift) > 0.01) dy += shift;
                    }
                    enemy.x += dx;
                    enemy.y += dy;
                    enemy.min += dx;
                    enemy.max += dx;
                    enemy.cx += dx;
                    enemy.cy += dy;
                    room.enemies.Add(enemy);
                    break;
                case Category.Lantern:
                    var lantern = JsonUtility.FromJson<LLantern>(source);
                    lantern.x += dx;
                    lantern.y += dy;
                    room.lanterns.Add(lantern);
                    break;
                case Category.Bell:
                    var bell = JsonUtility.FromJson<LBell>(source);
                    // The scene marker is the start of the fall. Translate both endpoints
                    // together so a bell copied from a taller tower keeps its drop length.
                    if (stage != null)
                        dy += LevelLayout.GroundY(stage) - (bell.top + origin.y * LevelLayout.T);
                    bell.x += dx;
                    bell.top += dy;
                    bell.ground += dy;
                    room.bells.Add(bell);
                    break;
            }
        }
    }
}
#endif
