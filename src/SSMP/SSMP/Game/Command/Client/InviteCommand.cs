using SSMP.Api.Command;
using SSMP.Api.Command.Client;
using SSMP.Ui;

namespace SSMP.Game.Command.Client;

/// <summary>
/// Command to open Steam's invite dialog for sending lobby invites.
/// Primarily used for private lobbies where friends can't "Join Game".
/// </summary>
internal class InviteCommand : IClientCommand, ICommandWithDescription {
    /// <inheritdoc />
    public string Trigger => "/invite";

    /// <inheritdoc />
    public string[] Aliases => ["/inv"];
    
    /// <inheritdoc />
    public string Description => "打开 Steam 邀请窗口，邀请好友加入房间。";

    /// <inheritdoc />
    public void Execute(string[] arguments) {
        if (!SteamManager.IsInitialized) {
            UiManager.InternalChatBox.AddMessage("Steam 当前不可用。");
            return;
        }

        if (!SteamManager.IsHostingLobby) {
            UiManager.InternalChatBox.AddMessage("只有 Steam 房间的房主才能邀请玩家。");
            return;
        }

        SteamManager.OpenInviteDialog();
        UiManager.InternalChatBox.AddMessage("正在打开 Steam 邀请窗口……");
    }
}
