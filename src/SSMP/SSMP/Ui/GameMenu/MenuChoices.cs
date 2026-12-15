using System;
using System.Linq;
using SSMP.Game;
using SSMP.Networking.Matchmaking.Protocol;
using SSMP.Ui.Component;

namespace SSMP.Ui.GameMenu;

/// <summary>(Silkbound) How a host lets the others in: the multiplayer menu's Connection choice.</summary>
internal enum HostVia {
    InviteCode,
    Steam,
    Ip
}

/// <summary>
/// (Silkbound) The game-style multiplayer menu's choices and texts, apart from Unity so they are unit tested.
/// </summary>
internal static class MenuChoices {
    // Screen titles and row labels also identify Unity objects and probe actions. Translate only the displayed text.
    public static string DisplayLabel(string key) => key switch {
        "Multiplayer" => "多人游戏",
        "Host a Game" => "创建房间",
        "Join a Game" => "加入房间",
        "Public Games" => "公开房间",
        "Join by IP" => "IP 直连",
        "Waiting Room" => "等候室",
        "Party View" => "同行设置",
        "Room Rules" => "房间规则",
        "Party Panel" => "队伍状态",
        "Party Fade" => "队友身影",
        "Party Effects" => "队友特效",
        "Party Signals" => "同行标记",
        "Play Style" => "玩法预设",
        "Assembly" => "首领集合",
        "Scaling" => "首领生命",
        "Aid" => "每场救援",
        "Ladders" => "临时梯子",
        "Map Icons" => "地图标记",
        "Name" => "用户名",
        "Dress" => "入房时自动分配造型，每人独占一款",
        "Connection" => "连接方式",
        "Lobby" => "房间可见性",
        "Port" => "端口",
        "Host" => "创建",
        "Invite code" => "邀请码",
        "Join" => "加入",
        "Browse public games" => "浏览公开房间",
        "Join a Steam friend" => "加入 Steam 好友的游戏",
        "Refresh" => "刷新",
        "Address" => "服务器地址",
        "Show code" => "显示邀请码",
        "Players" => "玩家",
        _ when key.StartsWith("Players (", StringComparison.Ordinal) && key.EndsWith(")", StringComparison.Ordinal) =>
            $"玩家（{key[9..^1]}）",
        "Start" => "开始",
        "Leave" => "离开",
        "Back" => "返回",
        _ => key
    };

    /// <summary>The Connection choices: Steam only when Steam is up.</summary>
    public static HostVia[] Connections(bool steam) =>
        steam ? [HostVia.InviteCode, HostVia.Steam, HostVia.Ip] : [HostVia.InviteCode, HostVia.Ip];

    public static string Name(HostVia via) => via switch {
        HostVia.InviteCode => "邀请码",
        HostVia.Steam => "Steam",
        _ => "IP 直连"
    };

    /// <summary>The Lobby choices for a connection: Friends is Steam's alone; an IP host has none.</summary>
    public static LobbyVisibility[] Lobbies(HostVia via) => via switch {
        HostVia.InviteCode => [LobbyVisibility.Private, LobbyVisibility.Public],
        HostVia.Steam => [LobbyVisibility.Private, LobbyVisibility.FriendsOnly, LobbyVisibility.Public],
        _ => []
    };

    /// <summary>Where the Lobby choice starts: the old panel's default for that kind of lobby.</summary>
    public static int DefaultLobby(HostVia via) => via switch {
        HostVia.InviteCode => System.Array.IndexOf(Lobbies(via), LobbyVisibilityDefault.For(PublicLobbyType.Matchmaking)),
        HostVia.Steam => System.Array.IndexOf(Lobbies(via), LobbyVisibilityDefault.For(PublicLobbyType.Steam)),
        _ => 0
    };

    public static string Name(LobbyVisibility visibility) => visibility switch {
        LobbyVisibility.Private => "私密",
        LobbyVisibility.FriendsOnly => "仅好友",
        _ => "公开"
    };

    /// <summary>A row of the public games list: the lobby's name and how it is joined.</summary>
    public static string LobbyRow(PublicLobbyInfo lobby) =>
        $"{lobby.Name} · {(lobby.LobbyType == PublicLobbyType.Steam ? "Steam" : "邀请码")}";

    /// <summary>
    /// The waiting room's code row: the invite code for whoever has it (the host, or a friend who joined with it), how
    /// a Steam host's friends get in, an IP host's port; none for a friend who joined by IP or through Steam. (Silkbound)
    /// The invite code reads "Hidden" until shown (a stream should not show it).
    /// </summary>
    public static (string Label, string Value)? WaitingRoomCode(string? inviteCode, HostVia? hostedVia, int hostedPort, bool shown) {
        if (!string.IsNullOrEmpty(inviteCode)) return ("Invite code", shown ? inviteCode! : HiddenCode);
        return hostedVia switch {
            HostVia.Steam => ("Steam", "好友可通过 Steam 加入"),
            HostVia.Ip => ("Port", hostedPort.ToString()),
            _ => null
        };
    }

    /// <summary>(Silkbound) The pause menu's code row for a host by invite code ("Hidden" until shown), else none.</summary>
    public static string? PauseCode(HostVia? hostedVia, string? inviteCode, bool shown) =>
        hostedVia == HostVia.InviteCode && !string.IsNullOrEmpty(inviteCode)
            ? $"邀请码：{(shown ? inviteCode : HiddenCode)}"
            : null;

    private const string HiddenCode = "已隐藏";

    public static string StatusLine(bool isHost, byte outfit = 0) {
        var status = isHost ? "人齐后，请按“开始”" : "正在等待房主开始游戏……";
        return PartyOutfits.Contains(outfit) ? $"你的造型「{PartyOutfits.Name(outfit)}」　{status}" : status;
    }

    /// <summary>A typed or pasted invite code without the spaces and line breaks a chat app adds around it.</summary>
    public static string CleanCode(string typed) => typed.Trim();

    /// <summary>A name is letters and digits (as the old panel took it).</summary>
    public static bool NameChar(char c) => char.IsLetterOrDigit(c);

    public static bool PortChar(char c) => c is >= '0' and <= '9';
}
