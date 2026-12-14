using System.Linq;
using SSMP.Api.Command;
using SSMP.Api.Client;
using SSMP.Api.Command.Client;
using SSMP.Networking.Client;
using SSMP.Ui;

namespace SSMP.Game.Command.Client;

/// <summary>
/// Command for managing client-side addons, such as enabling and disabling them.
/// </summary>
internal class AddonCommand : IClientCommand, ICommandWithDescription {
    /// <inheritdoc />
    public string Trigger => "/addon";

    /// <inheritdoc />
    public string[] Aliases => [];

    /// <inheritdoc />
    public string Description => "启用、禁用或列出客户端插件。";

    /// <summary>
    /// The client addon manager instance.
    /// </summary>
    private readonly ClientAddonManager _addonManager;

    /// <summary>
    /// The net client instance.
    /// </summary>
    private readonly NetClient _netClient;

    public AddonCommand(ClientAddonManager addonManager, NetClient netClient) {
        _addonManager = addonManager;
        _netClient = netClient;
    }

    /// <inheritdoc />
    public void Execute(string[] arguments) {
        if (arguments.Length < 2) {
            SendUsage();
            return;
        }

        var action = arguments[1];

        if (action == "list") {
            string message;
            var addons = _addonManager.GetLoadedAddons();
            if (addons.Count == 0) {
                message = "尚未加载任何插件。";
            } else {
                message = "已加载的插件：";
                message += string.Join(
                    "、",
                    addons.Select(addon => {
                        var msg = $"{addon.GetName()} {addon.GetVersion()}";
                        if (addon is TogglableClientAddon { Disabled: true }) {
                            msg += "（已禁用）";
                        }

                        return msg;
                    })
                );
            }

            UiManager.InternalChatBox.AddMessage(message);
            return;
        }

        if ((action != "enable" && action != "disable") || arguments.Length < 3) {
            SendUsage();
            return;
        }

        if (_netClient.ConnectionStatus != ClientConnectionStatus.NotConnected) {
            UiManager.InternalChatBox.AddMessage("正在连接或已连接到服务器时，无法启用或禁用插件。");
            return;
        }

        if (action == "enable") {
            for (var i = 2; i < arguments.Length; i++) {
                var addonName = arguments[i];

                if (_addonManager.TryEnableAddon(addonName)) {
                    UiManager.InternalChatBox.AddMessage($"已启用插件“{addonName}”。");
                } else {
                    UiManager.InternalChatBox.AddMessage($"无法启用插件“{addonName}”。");
                }
            }
        } else if (action == "disable") {
            for (var i = 2; i < arguments.Length; i++) {
                var addonName = arguments[i];

                if (_addonManager.TryDisableAddon(addonName)) {
                    UiManager.InternalChatBox.AddMessage($"已禁用插件“{addonName}”。");
                } else {
                    UiManager.InternalChatBox.AddMessage($"无法禁用插件“{addonName}”。");
                }
            }
        }
    }

    /// <summary>
    /// Sends the command usage to the chat box.
    /// </summary>
    private void SendUsage() {
        UiManager.InternalChatBox.AddMessage($"用法：{Trigger} <enable|disable|list> [插件名，可填多个]");
    }
}
