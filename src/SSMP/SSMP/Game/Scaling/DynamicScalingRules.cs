namespace SSMP.Game.Scaling;

internal static class DynamicScalingRules {
    // Null delegates to BossRule, including any explicit fixed-health override.
    internal static float? BossMultiplier(bool enabled, bool sceneHost, int fixedPercent, int participants) {
        if (!enabled || !sceneHost || fixedPercent != 0 || participants > CoopLimit.Total) return null;
        return participants switch {
            1 => 1f,
            2 => 1.7f,
            3 => 2.5f,
            4 => 3.3f,
            5 => 4f,
            _ => null
        };
    }
}
