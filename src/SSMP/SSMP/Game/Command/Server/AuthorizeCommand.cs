using SSMP.Api.Command.Server;
using SSMP.Game.Server;
using SSMP.Game.Server.Auth;
using SSMP.Util;
using SSMP.Api.Command;

namespace SSMP.Game.Command.Server;

/// <summary>
/// Command for managing authorization of users.
/// </summary>
internal class AuthorizeCommand : IServerCommand, ICommandWithDescription {
    /// <inheritdoc />
    public string Trigger => "/auth";

    /// <inheritdoc />
    public string[] Aliases => ["/deauth", "/authorize", "/deauthorize"];

    /// <inheritdoc />
    public string Description => "通过用户名或认证密钥授予或撤销玩家的管理权限。";

    /// <inheritdoc />
    public bool AuthorizedOnly => true;

    /// <summary>
    /// The authorized list instance.
    /// </summary>
    private readonly AuthKeyList _authorizedList;

    /// <summary>
    /// The server manager instance.
    /// </summary>
    private readonly ServerManager _serverManager;

    public AuthorizeCommand(AuthKeyList authorizedList, ServerManager serverManager) {
        _authorizedList = authorizedList;
        _serverManager = serverManager;
    }

    /// <inheritdoc />
    public void Execute(ICommandSender commandSender, string[] args) {
        if (args.Length < 2) {
            SendUsage(commandSender);
            return;
        }

        // Store whether the action is to authorize or whether to de-authorize
        var authAction = !args[0].Contains("deauth");
        var identifier = args[1];

        if (AuthUtil.IsValidAuthKey(identifier)) {
            if (authAction) {
                _authorizedList.Add(identifier);
                commandSender.SendMessage("已授予该认证密钥管理权限。");
            } else {
                _authorizedList.Remove(identifier);
                commandSender.SendMessage("已撤销该认证密钥的管理权限。");
            }
        } else {
            // Since the given argument was not a valid auth key, we try player names instead
            if (!CommandUtil.TryGetPlayerByName(_serverManager.Players, identifier, out var player)) {
                commandSender.SendMessage($"找不到玩家“{identifier}”。");
                return;
            }

            var playerData = (ServerPlayerData) player;

            if (authAction) {
                _authorizedList.Add(playerData.AuthKey);
                commandSender.SendMessage($"已授予玩家“{player.Username}”管理权限。");
            } else {
                _authorizedList.Remove(playerData.AuthKey);
                commandSender.SendMessage($"已撤销玩家“{player.Username}”的管理权限。");
            }
        }
    }

    /// <summary>
    /// Sends the command usage to the given command sender.
    /// </summary>
    /// <param name="commandSender">The command sender to send to.</param>
    private void SendUsage(ICommandSender commandSender) {
        commandSender.SendMessage($"用法：<{Trigger}|{Aliases[0]}> <认证密钥|用户名>");
    }
}
