using Skp.Player;

public static class SkpTalaAnimSetup
{
    public const string DataDir = "Assets/Data/Player";
    public static string SetPath(string ch) => $"{DataDir}/TalaRecovered_{ch}.asset";

    // Clip timing in simulation ticks at 60 Hz.
    public static readonly (TalaAnim anim, int ticks, bool loop)[] Table =
    {
        (TalaAnim.Idle, 10, true),          // 6 fps
        (TalaAnim.Run, 6, true),             // 10 fps
        (TalaAnim.JumpRise, 5, false),
        (TalaAnim.Apex, 6, false),
        (TalaAnim.Fall, 8, true),
        (TalaAnim.Land, 4, false),          // PlayerAnimator.LandTicks = 2 x 4
        (TalaAnim.Dash, 4, false),
        (TalaAnim.Ward, 5, false),
        (TalaAnim.Hurt, 8, false),          // HurtTicks = 2 x 8
        (TalaAnim.Death, 9, false),
        (TalaAnim.Door, 6, false),          // DoorTicks = 4 x 6
        (TalaAnim.Glide, 10, true),
        (TalaAnim.Bolt, 5, false),          // BoltTicks = 2 x 5
    };
}
