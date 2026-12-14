using SSMP.Api.Command.Server;
using SSMP.Game.Server;
using SSMP.Api.Command;

namespace SSMP.Game.Command.Server;

/// <summary>
/// Command for changing the skin of the player.
/// </summary>
internal class SkinCommand : IServerCommand, ICommandWithDescription {
    /// <inheritdoc />
    public string Trigger => "/skin";

    /// <inheritdoc />
    public string[] Aliases => [];

    /// <inheritdoc />
    public string Description => "修改玩家当前使用的外观 ID。";

    /// <inheritdoc />
    public bool AuthorizedOnly => false;

    /// <summary>
    /// The server manager instance.
    /// </summary>
    private readonly ServerManager _serverManager;

    public SkinCommand(ServerManager serverManager) {
        _serverManager = serverManager;
    }

    /// <inheritdoc />
    public void Execute(ICommandSender commandSender, string[] arguments) {
        if (commandSender.Type == CommandSenderType.Console) {
            commandSender.SendMessage("控制台无法修改外观。");
            return;
        }

        var sender = (PlayerCommandSender) commandSender;

        if (arguments.Length != 2) {
            sender.SendMessage($"用法：{Trigger} <外观 ID>");
            return;
        }

        var skinIdArg = arguments[1];
        if (!byte.TryParse(skinIdArg, out var skinId)) {
            sender.SendMessage($"未知的外观 ID“{skinIdArg}”，请输入 0 至 255 之间的值。");
            return;
        }

        if (_serverManager.TryUpdatePlayerSkin(sender.Id, skinId, out var reason)) {
            sender.SendMessage($"外观 ID 已修改为“{skinId}”。");
        } else {
            sender.SendMessage(reason);
        }
    }
}
