using System.Linq;
using SSMP.Game;
using SSMP.Networking.Matchmaking.Protocol;
using SSMP.Ui.Component;
using SSMP.Ui.GameMenu;
using Xunit;

namespace SSMP.Tests;

public class MenuChoicesTests {
    [Fact]
    public void Menu_keys_are_localized_but_custom_names_are_unchanged() {
        Assert.Equal("多人游戏", MenuChoices.DisplayLabel("Multiplayer"));
        Assert.Equal("创建房间", MenuChoices.DisplayLabel("Host a Game"));
        Assert.Equal("加入房间", MenuChoices.DisplayLabel("Join a Game"));
        Assert.Equal("返回", MenuChoices.DisplayLabel("Back"));
        Assert.Equal("玩家（3/5）", MenuChoices.DisplayLabel("Players (3/5)"));
        Assert.Equal("玩家（3）", MenuChoices.DisplayLabel("Players (3)"));
        Assert.Equal("Hornet's game · Steam", MenuChoices.DisplayLabel("Hornet's game · Steam"));
    }

    [Fact]
    public void Outfit_hint_and_waiting_room_show_the_assignment() {
        Assert.Equal("入房时自动分配造型，每人独占一款", MenuChoices.DisplayLabel("Dress"));
        Assert.Equal(
            new[] { "霜冠", "绯印", "青藤", "流焰", "星月" },
            Enumerable.Range(248, 5).Select(id => PartyOutfits.Name((byte) id)).ToArray()
        );
        Assert.Equal("你的造型「霜冠」　人齐后，请按“开始”", MenuChoices.StatusLine(true, 248));
        Assert.Equal("你的造型「星月」　正在等待房主开始游戏……", MenuChoices.StatusLine(false, 252));
    }

    [Fact]
    public void Steam_is_offered_only_with_Steam() {
        Assert.Equal(new[] { HostVia.InviteCode, HostVia.Steam, HostVia.Ip }, MenuChoices.Connections(steam: true));
        Assert.Equal(new[] { HostVia.InviteCode, HostVia.Ip }, MenuChoices.Connections(steam: false));
    }

    [Fact]
    public void Connection_names() {
        Assert.Equal("邀请码", MenuChoices.Name(HostVia.InviteCode));
        Assert.Equal("Steam", MenuChoices.Name(HostVia.Steam));
        Assert.Equal("IP 直连", MenuChoices.Name(HostVia.Ip));
    }

    [Fact]
    public void Lobby_choices_per_connection() {
        Assert.Equal(new[] { LobbyVisibility.Private, LobbyVisibility.Public }, MenuChoices.Lobbies(HostVia.InviteCode));
        Assert.Equal(
            new[] { LobbyVisibility.Private, LobbyVisibility.FriendsOnly, LobbyVisibility.Public },
            MenuChoices.Lobbies(HostVia.Steam)
        );
        Assert.Empty(MenuChoices.Lobbies(HostVia.Ip));
    }

    [Fact]
    public void Lobby_defaults_are_todays() {
        Assert.Equal(
            LobbyVisibility.Private,
            MenuChoices.Lobbies(HostVia.InviteCode)[MenuChoices.DefaultLobby(HostVia.InviteCode)]
        );
        Assert.Equal(
            LobbyVisibility.FriendsOnly,
            MenuChoices.Lobbies(HostVia.Steam)[MenuChoices.DefaultLobby(HostVia.Steam)]
        );
    }

    [Fact]
    public void Lobby_names() {
        Assert.Equal("私密", MenuChoices.Name(LobbyVisibility.Private));
        Assert.Equal("仅好友", MenuChoices.Name(LobbyVisibility.FriendsOnly));
        Assert.Equal("公开", MenuChoices.Name(LobbyVisibility.Public));
    }

    [Fact]
    public void A_public_game_row_says_its_kind() {
        Assert.Equal(
            "Hornet's game · 邀请码",
            MenuChoices.LobbyRow(new PublicLobbyInfo("1.2.3.4:5", "Hornet's game", PublicLobbyType.Matchmaking, "K7QX"))
        );
        Assert.Equal(
            "Hornet's game · Steam",
            MenuChoices.LobbyRow(new PublicLobbyInfo("765", "Hornet's game", PublicLobbyType.Steam, ""))
        );
    }

    [Fact]
    public void Waiting_room_code_row() {
        Assert.Equal(("Invite code", "K7QX-82MD"), MenuChoices.WaitingRoomCode("K7QX-82MD", HostVia.InviteCode, 0, shown: true));
        Assert.Equal("邀请码", MenuChoices.DisplayLabel("Invite code"));
        // a friend who joined with the code
        Assert.Equal(("Invite code", "K7QX-82MD"), MenuChoices.WaitingRoomCode("K7QX-82MD", null, 0, shown: true));
        Assert.Equal(("Steam", "好友可通过 Steam 加入"), MenuChoices.WaitingRoomCode(null, HostVia.Steam, 0, shown: false));
        Assert.Equal(("Port", "26960"), MenuChoices.WaitingRoomCode(null, HostVia.Ip, 26960, shown: false));
        Assert.Equal("端口", MenuChoices.DisplayLabel("Port"));
        // a friend who joined by IP or through Steam
        Assert.Null(MenuChoices.WaitingRoomCode(null, null, 0, shown: true));
    }

    [Fact]
    public void Waiting_room_code_hidden_until_shown() =>
        Assert.Equal(("Invite code", "已隐藏"), MenuChoices.WaitingRoomCode("K7QX-82MD", HostVia.InviteCode, 0, shown: false));

    [Fact]
    public void Pause_code_row_for_an_invite_code_host_only() {
        Assert.Equal("邀请码：已隐藏", MenuChoices.PauseCode(HostVia.InviteCode, "K7QX-82MD", shown: false));
        Assert.Equal("邀请码：K7QX-82MD", MenuChoices.PauseCode(HostVia.InviteCode, "K7QX-82MD", shown: true));
        // a friend who joined with the code, a Steam or IP host, a lobby not made yet
        Assert.Null(MenuChoices.PauseCode(null, "K7QX-82MD", shown: true));
        Assert.Null(MenuChoices.PauseCode(HostVia.Steam, null, shown: true));
        Assert.Null(MenuChoices.PauseCode(HostVia.Ip, null, shown: true));
        Assert.Null(MenuChoices.PauseCode(HostVia.InviteCode, null, shown: true));
    }

    [Fact]
    public void Status_lines() {
        Assert.Equal("人齐后，请按“开始”", MenuChoices.StatusLine(isHost: true));
        Assert.Equal("正在等待房主开始游戏……", MenuChoices.StatusLine(isHost: false));
    }

    [Fact]
    public void Code_is_trimmed() => Assert.Equal("K7QX-82MD", MenuChoices.CleanCode(" K7QX-82MD\r\n"));

    [Fact]
    public void Name_and_port_characters() {
        Assert.True(MenuChoices.NameChar('a'));
        Assert.True(MenuChoices.NameChar('7'));
        Assert.False(MenuChoices.NameChar(' '));
        Assert.False(MenuChoices.NameChar('-'));
        Assert.True(MenuChoices.PortChar('2'));
        Assert.False(MenuChoices.PortChar('a'));
    }
}
