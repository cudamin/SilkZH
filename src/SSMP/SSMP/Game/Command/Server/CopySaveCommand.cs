using System.Collections.Generic;
using SSMP.Api.Command.Server;
using SSMP.Game.Server;
using SSMP.Game.Server.Save;
using SSMP.Networking.Packet.Data;
using SSMP.Util;
using SSMP.Api.Command;

namespace SSMP.Game.Command.Server;

/// <summary>
/// Command for allowing players to copy player-specific save data from another player. This is used to catch up
/// to another player's progression by transferring the save data.
/// </summary>
internal class CopySaveCommand : IServerCommand, ICommandWithDescription {
    /// <inheritdoc />
    public string Trigger => "/copysave";

    /// <inheritdoc />
    public string[] Aliases => [];

    /// <inheritdoc />
    public string Description => "将一名玩家的个人存档复制给另一名玩家，接收方需重新连接。";

    /// <inheritdoc />
    public bool AuthorizedOnly => true;

    /// <summary>
    /// The server manager instance to access players.
    /// </summary>
    private readonly ServerManager _serverManager;

    /// <summary>
    /// The server save data instance for accessing save data to copy.
    /// </summary>
    private readonly ServerSaveData _serverSaveData;

    public CopySaveCommand(ServerManager serverManager, ServerSaveData serverSaveData) {
        _serverManager = serverManager;
        _serverSaveData = serverSaveData;
    }

    /// <inheritdoc />
    public void Execute(ICommandSender commandSender, string[] args) {
        if (args.Length < 3) {
            commandSender.SendMessage($"用法：{Trigger} <来源用户名> <目标用户名>");
            return;
        }

        var fromUsername = args[1];
        if (!CommandUtil.TryGetPlayerByName(_serverManager.Players, fromUsername, out var fromPlayer)) {
            commandSender.SendMessage($"找不到玩家“{fromUsername}”。");
            return;
        }

        var toUsername = args[2];
        if (!CommandUtil.TryGetPlayerByName(_serverManager.Players, toUsername, out var toPlayer)) {
            commandSender.SendMessage($"找不到玩家“{toUsername}”。");
            return;
        }

        lock (_serverSaveData) {
            if (!_serverSaveData.PlayerSaveData.TryGetValue(fromPlayer.AuthKey, out var sourceData)) {
                commandSender.SendMessage(
                    $"找不到玩家“{fromUsername}”的存档。请确认该玩家至少已连接并同步过一次。"
                );
                return;
            }

            _serverSaveData.PlayerSaveData[toPlayer.AuthKey] = new Dictionary<ushort, byte[]>(sourceData);
        }

        _serverManager.DisconnectPlayer(toPlayer.Id, DisconnectReason.SaveCopy);

        commandSender.SendMessage($"已将“{fromUsername}”的个人存档复制给“{toUsername}”。");
    }
}
