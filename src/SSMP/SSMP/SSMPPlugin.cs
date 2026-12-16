using BepInEx;
using SSMP.Hooks;
using SSMP.Logging;
using SSMP.Util;

namespace SSMP;

/// <summary>
/// BepInEx Plugin class for SSMP.
/// </summary>
/// (Silkbound) Its own id: sharing the official SSMP's "ssmp", BepInEx loaded only one of the two when both were
/// installed, and SSMP addons loaded against this copy. With the official SSMP installed, this copy stays off.
#if LOCAL_ZH
[BepInPlugin("silkbound.ssmp", "SSMP", "3.2.0.0")]
#else
[BepInAutoPlugin(id: "silkbound.ssmp")]
#endif
[BepInIncompatibility("ssmp")]
public partial class SSMPPlugin : BaseUnityPlugin {
#if LOCAL_ZH
    // Same public API as the upstream source generator, without requiring its NuGet feed.
    public const string Id = "silkbound.ssmp";
    public static string Name => "SSMP";
    public static string Version => "3.2.0.0";
#endif
    /// <summary>
    /// The game manager instance for the mod.
    /// </summary>
    private Game.GameManager? _gameManager;

    /// <summary>
    /// Plugin constructor that initializes the static classes with hooks.
    /// </summary>
    public SSMPPlugin() {
        Logging.Logger.AddLogger(new BepInExLogger());

        EventHooks.Initialize();
        CustomHooks.Initialize();
    }

    private void Awake() {
        Logging.Logger.Info($"Plugin {Name} ({Id}) has loaded!");
        Game.PartyEdition.Register();

        // Register the event to initialize SSMP once we enter the main menu.
        EventHooks.UIManagerUIGoToMainMenu += Initialize;
    }

    /// <summary>
    /// Initializes the mod by initializing the <see cref="GameManager"/>.
    /// </summary>
    private void Initialize() {
        Logging.Logger.Info("Initializing SSMP");

        EventHooks.UIManagerUIGoToMainMenu -= Initialize;

        // Add the MonoBehaviourUtil to the game object associated with this plugin
        gameObject.AddComponent<MonoBehaviourUtil>();

        _gameManager = new Game.GameManager();
        _gameManager.Initialize();
        Ui.BossTextZh.Install();
    }

    private void OnApplicationQuit() {
        _gameManager?.Shutdown();
    }
}
