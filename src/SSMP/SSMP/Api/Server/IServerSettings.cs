using System;

namespace SSMP.Api.Server;

/// <summary>
/// Settings related to gameplay that is shared between server and clients.
/// </summary>
public interface IServerSettings {
    /// <summary>
    /// Event triggered whenever any of the server settings are changed.
    /// </summary>
    event Action<string>? ChangeEvent;

    /// <summary>
    /// Whether player vs. player damage is enabled.
    /// </summary>
    bool IsPvpEnabled { get; }

    /// <summary>
    /// Whether to always show map icons.
    /// </summary>
    bool AlwaysShowMapIcons { get; }

    /// <summary>
    /// Whether to only broadcast the map icon of a player if they have wayward compass equipped.
    /// </summary>
    bool OnlyBroadcastMapIconWithCompass { get; }

    /// <summary>
    /// Whether to display player names above the player objects.
    /// </summary>
    bool DisplayNames { get; }

    /// <summary>
    /// Whether teams are enabled.
    /// </summary>
    bool TeamsEnabled { get; }

    /// <summary>
    /// Whether skins are allowed.
    /// </summary>
    bool AllowSkins { get; }

    /// <summary>
    /// The number of masks of damage that a player's needle swing deals.
    /// </summary>
    byte NeedleDamage { get; }

    /// <summary>
    /// The number of masks of damage that Needle Strikes deal.
    /// </summary>
    byte NeedleStrikeDamage { get; }

    /// <summary>
    /// The number of extra half-masks of damage that silk skills with volt filament should deal.
    /// </summary>
    byte VoltFilamentDamage { get; }

    /// <summary>
    /// The number of extra half-masks of damage that silk skills on shaman crest should deal.
    /// </summary>
    byte ShamanDamage { get; }

    /// <summary>
    /// The number of masks of damage that Cross Stitch deals.
    /// </summary>
    byte CrossStitchDamage { get; }

    /// <summary>
    /// The number of masks of damage that Pale Nails deals.
    /// </summary>
    byte PaleNailsDamage { get; }

    /// <summary>
    /// The number of masks of damage that Rune Rage deals.
    /// </summary>
    byte RuneRageDamage { get; }

    /// <summary>
    /// The number of masks of damage that Sharpdart deals.
    /// </summary>
    byte SharpDartDamage { get; }

    /// <summary>
    /// The number of masks of damage that Silk Spear deals.
    /// </summary>
    byte SilkSpearDamage { get; }

    /// <summary>
    /// The number of masks of damage that Thread Storm deals.
    /// </summary>
    byte ThreadStormDamage { get; }

    /// <summary>
    /// The number of masks of damage that the Warding Bell deals.
    /// </summary>
    byte WardingBellDamage { get; }

    /// <summary>
    /// The number of masks of damage that the base Claw Mirror deals.
    /// </summary>
    byte ClawMirrorDamage { get; }

    /// <summary>
    /// The number of masks of damage that the upgraded Claw Mirror deals.
    /// </summary>
    byte ClawMirrorUpgradedDamage { get; }

    /// <summary>
    /// The number of masks of damage that Sawtooth Circlet deals.
    /// </summary>
    byte SawtoothCircletDamage { get; }

    /// <summary>
    /// The number of masks of damage that a cloud from the poisoned Flea Brew deals.
    /// </summary>
    byte PoisonBrewDamage { get; }

    /// <summary>
    /// The number of masks of damage that a Straight Pin deals.
    /// </summary>
    byte StraightPinDamage { get; }

    /// <summary>
    /// The number of masks of damage that a Threefold Pin deals.
    /// </summary>
    byte ThreefoldPinDamage { get; }

    /// <summary>
    /// The number of masks of damage that a Longpin deals.
    /// </summary>
    byte LongpinDamage { get; }
    
    /// <summary>
    /// The number of masks of damage that Tacks deal.
    /// </summary>
    byte TacksDamage { get; }

    /// <summary>
    /// Whether every player gets a copy of the items one player finds. A hosted save keeps the value it was first
    /// hosted with.
    /// </summary>
    bool ItemSharing { get; }

    /// <summary>
    /// How many percent more health a boss gets for each extra player in its arena when the fight starts.
    /// </summary>
    byte BossHealthPerPlayer { get; }

    /// <summary>
    /// When above 0, a boss's health in percent whatever the player count (200 is double).
    /// </summary>
    byte BossHealthFixed { get; }

    /// <summary>
    /// Whether a boss fight waits until every player is in the arena.
    /// </summary>
    bool BossWaitRule { get; }

    /// <summary>
    /// (Silkbound) Whether a player who runs out of masks with a friend in the room is bound in their cocoon for a
    /// while, for the friend to free by Binding at it, instead of dying.
    /// </summary>
    bool RebindEnabled { get; }

    /// <summary>(Silkbound) How many seconds a downed player waits to be freed.</summary>
    byte RebindWindowSeconds { get; }

    /// <summary>(Silkbound) How often one player can be freed in one boss fight, or outside one per room visit.</summary>
    byte RebindsPerFight { get; }
}
