using SSMP.Api.Command.Server;
using SSMP.Game.Server;
using SSMP.Api.Command;

namespace SSMP.Game.Command.Server;

/// <summary>
/// Shows the outfit assigned at admission. The legacy ID argument cannot change it.
/// </summary>
internal class SkinCommand : IServerCommand, ICommandWithDescription {
    /// <inheritdoc />
    public string Trigger => "/skin";

    /// <inheritdoc />
    public string[] Aliases => [];

    /// <inheritdoc />
    public string Description => "查看自动分配给你的造型。";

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
            commandSender.SendMessage("玩家入房时自动分配造型，每人独占一款。");
            return;
        }

        var sender = (PlayerCommandSender) commandSender;

        if (_serverManager.TryGetPlayer(sender.Id, out var player)) {
            sender.SendMessage($"你的造型是「{PartyOutfits.Name(player.SkinId)}」。入房时自动分配，无法手动更换。");
        }
    }
}
