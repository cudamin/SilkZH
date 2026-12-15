namespace SSMP.Game.Settings;

internal partial class ModSettings {
    /// <summary>
    /// The last used server settings in a hosted server.
    /// </summary>
    public ServerSettings? ServerSettings { get; set; }

    // Keep the old profile intact for four-player games and rollback. Copy other
    // options (including item sharing) once, then remember the host's own changes.
    public ServerSettings? FivePlayerRules { get; set; }

    internal ServerSettings HostRules() {
#if SILK_FIVE
        return FivePlayerRules ??= PartyRules.FirstFivePlayerRoom(ServerSettings);
#else
        return ServerSettings ??= new ServerSettings();
#endif
    }

    /// <summary>
    /// (coop, 0.3.37) Whether a saved Rebind window of the old default (12 s) was moved to the new one (0: a down lasts
    /// until a friend frees the player or they let go), once: a host's saved settings kept 12 s otherwise.
    /// </summary>
    public bool RebindNoWindowMoved { get; set; }
    // Only migrate the old compass-only default once. A host's later /set choice wins.
    public bool PartyMapDefaultsApplied { get; set; }
    // Five-player rooms created before scheme A defaulted to free exploration. Move only that
    // untouched preset once; customised rules and later /set choices are left alone.
    public bool FivePlayerSchemeAApplied { get; set; }

    internal bool MigrateHostRules() {
#if SILK_FIVE
        if (FivePlayerSchemeAApplied) return false;
        if (FivePlayerRules is { ConfirmRally: false } rules && PartyRules.Match(rules) == PlayStyle.Explore)
            PartyRules.Apply(rules, PlayStyle.Together);
        FivePlayerSchemeAApplied = true;
#else
        if (PartyMapDefaultsApplied && RebindNoWindowMoved) return false;
        if (!PartyMapDefaultsApplied && ServerSettings is { OnlyBroadcastMapIconWithCompass: true } settings)
            settings.AlwaysShowMapIcons = true;
        if (!RebindNoWindowMoved && ServerSettings is { RebindWindowSeconds: 12 } server)
            server.RebindWindowSeconds = 0;
        PartyMapDefaultsApplied = true;
        RebindNoWindowMoved = true;
#endif
        return true;
    }
}
