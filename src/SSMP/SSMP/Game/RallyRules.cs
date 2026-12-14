namespace SSMP.Game;

internal enum RallyStep { Wait, Cancel, EnterRoom, Position, Done }

internal static class RallyRules {
    // The same boss may appear in more than one scene, and a room may have multiple bosses.
    internal static string Key(string flag, string scene) => flag + "@" + scene;

    internal static RallyStep Decide(bool valid, bool ready, bool sameRoom, bool loadingRequested,
        bool inArena, bool sourceHere, float age) {
        if (!valid || age > 45f) return RallyStep.Cancel;
        if (!ready) return RallyStep.Wait;
        if (!sameRoom) return loadingRequested ? RallyStep.Wait : RallyStep.EnterRoom;
        if (inArena) return RallyStep.Done;
        return sourceHere ? RallyStep.Position : RallyStep.Wait;
    }
}
