using System.Linq;
using SSMP.Api.Command.Server;
using SSMP.Api.Server;
using SSMP.Game.Server;
using SSMP.Networking.Packet.Data;
using SSMP.Util;
using SSMP.Api.Command;

namespace SSMP.Game.Command.Server;

/// <summary>
/// Command for kicking users.
/// </summary>
internal class KickCommand : IServerCommand, ICommandWithDescription {
    /// <inheritdoc />
    public string Trigger => "/kick";

    /// <inheritdoc />
    public string[] Aliases => [];

    /// <inheritdoc />
    public string Description => "通过认证密钥、用户名或 IP 地址踢出玩家。";

    /// <inheritdoc />
    public bool AuthorizedOnly => true;

    /// <summary>
    /// The server manager instance.
    /// </summary>
    private readonly ServerManager _serverManager;

    public KickCommand(ServerManager serverManager) {
        _serverManager = serverManager;
    }

    /// <inheritdoc />
    public void Execute(ICommandSender commandSender, string[] args) {
        if (args.Length < 2) {
            commandSender.SendMessage($"用法：{Trigger} <认证密钥|用户名|IP 地址>");
            return;
        }

        var identifier = args[1];

        // Cast each element in the collection of players to ServerPlayerData
        var players = _serverManager.Players.Select(p => (ServerPlayerData) p).ToList();

        // Check if the identifier argument is an authentication key, which by definition means that it can't
        // be a player name or IP address
        if (AuthUtil.IsValidAuthKey(identifier)) {
            if (!CommandUtil.TryGetPlayerByAuthKey(players, identifier, out var playerWithAuthKey)) {
                commandSender.SendMessage("找不到使用该认证密钥的玩家。");
                return;
            }

            commandSender.SendMessage("已踢出使用该认证密钥的玩家。");
            KickPlayer(playerWithAuthKey);
            return;
        }

        // Check if a player is connected that has the same IP as the given argument
        if (CommandUtil.TryGetPlayerByIpAddress(players, identifier, out var playerWithIp)) {
            commandSender.SendMessage($"已踢出 IP 为“{identifier}”的玩家。");
            KickPlayer(playerWithIp);
            return;
        }

        // Check if a player is connected with the same name as the given argument
        if (CommandUtil.TryGetPlayerByName(_serverManager.Players, identifier, out var playerWithName)) {
            commandSender.SendMessage($"已踢出玩家“{playerWithName.Username}”。");
            KickPlayer(playerWithName);
            return;
        }

        commandSender.SendMessage($"找不到用户名、认证密钥或 IP 地址为“{identifier}”的玩家。");
    }

    /// <summary>
    /// Disconnects the player with the given player data by kicking them.
    /// </summary>
    /// <param name="player">The server player data instance for the player.</param>
    private void KickPlayer(IServerPlayer player) {
        _serverManager.InternalDisconnectPlayer(player.Id, DisconnectReason.Kicked);
    }
}
