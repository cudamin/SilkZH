using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop) When an enemy's parts have moved within it (ChildPlacesComponent): the Rhino's Shell, its hurt box, which
/// its FSM moves with SetPositionTemp and which also comes back after a jump without any FSM action, stayed where it
/// started in the other games, up to 2.5 units off for over a second (enemies Task 6, NOTES 333). (Silkbound, DLC prep)
/// Any part an enemy's own FSMs move, turn or flip is followed too: a copy's FSMs are off and only its root's place is
/// sent, so a Swamp Barnacle's tendril, a MossBone Cocoon's sway or a Mitefly's sprite stood still in the other games
/// (the room scan's users of Translate, Animate*, SetPosition*, RandomlyFlipScale). Unity-free, so it is tested
/// without the game.
/// </summary>
internal static class ChildPlaces {
    /// <summary>Units (or degrees) a part must move (any value sent, within its parent) to be sent again.</summary>
    public const float Step = 0.01f;

    /// <summary>Values sent per part: x, y, turn (z degrees), scale x, scale y.</summary>
    public const int PerPart = 5;

    /// <summary>Whether the parts' places differ from those last sent.</summary>
    public static bool Moved(float[]? before, float[] after) {
        if (before == null || before.Length != after.Length) return true;
        for (var i = 0; i < after.Length; i++) {
            // a part gone (NaN) is no change once sent
            if (float.IsNaN(after[i]) && float.IsNaN(before[i])) continue;
            if (!(System.Math.Abs(after[i] - before[i]) <= Step)) return true;
        }

        return false;
    }

    /// <summary>
    /// An action type that sets where an object is, its turn or its scale (a read or a test does not); a Face* turns its
    /// object to face another by flipping its scale (FaceObjectV3: the Dragonfly Large's Sprite).
    /// </summary>
    private static readonly Regex Mover = new("Position|Rotat|Scale|Translate|Flip|Face", RegexOptions.Compiled);

    /// <summary>One that reads or tests, or pushes (a speed, a gravity: the body moves itself), not a place set.</summary>
    private static readonly Regex Reader = new("^(Get|Check|Compare|Is|Watch|Store|Send)|Velocity|Gravity|Accelerate|Decelerate|ByScale",
        RegexOptions.Compiled);

    /// <summary>Whether an FSM action of this type moves, turns or flips the object it names.</summary>
    public static bool MovesItsTarget(string actionType) => Mover.IsMatch(actionType) && !Reader.IsMatch(actionType);

    /// <summary>The parts' places are sent. Not inlined: rhino_shell's twin skips it.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Follows() => true;
}
