using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using SSMP.Api.Client;
using SSMP.Serialization;
using SSMP.Ui.Menu;
using SSMP.Util;

namespace SSMP.Game.Settings;

/// <summary>
/// Settings class that stores user preferences.
/// </summary>
internal partial class ModSettings : IModSettings {
    /// <summary>
    /// The name of the file containing the mod settings.
    /// </summary>
    private const string ModSettingsFileName = "modsettings.json";

    /// <inheritdoc/>
    public event System.Action<string>? ChangedEvent;
    
    /// <summary>
    /// The authentication key for the user.
    /// </summary>
    public string? AuthKey { get; set; }

    /// <summary>
    /// The keybinds for SSMP.
    /// </summary>
    [JsonConverter(typeof(PlayerActionSetConverter))]
    public Keybinds Keybinds { get; } = new();

    /// <inheritdoc/>
    public string ConnectAddress {
        get;
        set {
            if (field == value) return;
            field = value;
            ChangedEvent?.Invoke(nameof(ConnectAddress));
        }
    } = "";

    /// <inheritdoc/>
    public int ConnectPort {
        get;
        set {
            if (field == value) return;
            field = value;
            ChangedEvent?.Invoke(nameof(ConnectPort));
        }
    } = -1;

    /// <inheritdoc/>
    public string Username {
        get;
        set {
            if (field == value) return;
            field = value;
            ChangedEvent?.Invoke(nameof(Username));
        }
    } = "";

    /// <inheritdoc/>
    public bool DisplayPing {
        get;
        init {
            if (field == value) return;
            field = value;
            ChangedEvent?.Invoke(nameof(DisplayPing));
        }
    } = true;

    /// <summary>
    /// Legacy preference kept for rollback. Joining a room never reads or overwrites it.
    /// </summary>
    public int DressColor { get; set; }

    // Keep PartyPanel and PartySignals in the settings file for rollback only.
    public byte PartyPanel { get; set; }
    public byte PartyFade { get; set; }
    public byte PartyEffects { get; set; }
    public bool PartyBossHide { get; set; } = true;
    public bool PartySignals { get; set; } = true;

    /// <summary>
    /// (Silkbound) Whether the invite code is shown in the waiting room and the pause menu (off: "Hidden", for streams).
    /// </summary>
    public bool ShowInviteCode { get; set; }

    /// <summary>
    /// Set of addon names for addons that are disabled by the user.
    /// </summary>
    // ReSharper disable once AutoPropertyCanBeMadeGetOnly.Global
    public HashSet<string> DisabledAddons { get; set; } = [];

    /// <inheritdoc/>
    // ReSharper disable once AutoPropertyCanBeMadeGetOnly.Global
    public bool FullSynchronisation {
        get;
        set {
            if (field == value) return;
            field = value;
            ChangedEvent?.Invoke(nameof(FullSynchronisation));
        }
    } = true;

    /// <summary>
    /// The settings for the MatchMaking Server (MMS).
    /// </summary>
    public MmsSettings MmsSettings { get; set; } = new();
    
    /// <summary>
    /// Load the mod settings from file or create a new instance.
    /// </summary>
    /// <returns>The mod settings instance.</returns>
    public static ModSettings Load() {
        var path = FileUtil.GetConfigPath();
        var filePath = Path.Combine(path, ModSettingsFileName);
        if (!Directory.Exists(path)) {
            return New();
        }

        // Both builds save the same JSON. Run migrations only for the active host profile.
        var modSettings = FileUtil.LoadObjectFromJsonFile<ModSettings>(filePath);
        if (modSettings != null && modSettings.MigrateHostRules()) modSettings.Save();

        return modSettings ?? New();

        ModSettings New() {
            var newModSettings = new ModSettings {
                RebindNoWindowMoved = true, PartyMapDefaultsApplied = true, FivePlayerSchemeAApplied = CoopLimit.Total == 5
            };
            newModSettings.Save();
            return newModSettings;
        }
    }

    /// <summary>
    /// Save the mod settings to file.
    /// </summary>
    public void Save() {
        var path = FileUtil.GetConfigPath();
        var filePath = Path.Combine(path, ModSettingsFileName);

        if (!Directory.Exists(path)) {
            Directory.CreateDirectory(path);
        }

        FileUtil.WriteObjectToJsonFile(this, filePath);
    }
}
