using SSMP.Api.Command.Server;
using SSMP.Game.Server;
using SSMP.Game.Server.Auth;
using SSMP.Util;
using SSMP.Api.Command;

namespace SSMP.Game.Command.Server;

/// <summary>
/// Command for managing the white-list.
/// </summary>
internal class WhiteListCommand : IServerCommand, ICommandWithDescription {
    /// <inheritdoc />
    public string Trigger => "/whitelist";

    /// <inheritdoc />
    public string[] Aliases => [];

    /// <inheritdoc />
    public string Description => "管理白名单：启用/禁用、添加/移除用户名或认证密钥、列出预登记用户名及清除条目。";

    /// <inheritdoc />
    public bool AuthorizedOnly => true;

    /// <summary>
    /// The white-list instance.
    /// </summary>
    private readonly WhiteList _whiteList;

    /// <summary>
    /// The server manager instance.
    /// </summary>
    private readonly ServerManager _serverManager;

    public WhiteListCommand(WhiteList whiteList, ServerManager serverManager) {
        _whiteList = whiteList;
        _serverManager = serverManager;
    }

    /// <inheritdoc />
    public void Execute(ICommandSender commandSender, string[] args) {
        if (args.Length < 2) {
            SendUsage(commandSender);
            return;
        }

        var action = args[1].ToLower();

        if (action == "on") {
            if (_whiteList.IsEnabled) {
                commandSender.SendMessage("白名单已经启用。");
                return;
            }

            _whiteList.IsEnabled = true;
            commandSender.SendMessage("白名单已启用。");
        } else if (action == "off") {
            if (!_whiteList.IsEnabled) {
                commandSender.SendMessage("白名单已经禁用。");
                return;
            }

            _whiteList.IsEnabled = false;
            commandSender.SendMessage("白名单已禁用。");
        } else if (action == "add" || action == "remove") {
            if (args.Length < 3) {
                commandSender.SendMessage($"用法：{Trigger} <add|remove> <认证密钥|用户名>");
                return;
            }

            // Store whether the action is to add or whether to remove
            var addAction = action == "add";

            var identifier = args[2];
            if (AuthUtil.IsValidAuthKey(identifier)) {
                if (addAction) {
                    _whiteList.Add(identifier);
                    commandSender.SendMessage("认证密钥已加入白名单。");
                } else {
                    _whiteList.Remove(identifier);
                    commandSender.SendMessage("认证密钥已从白名单移除。");
                }
            } else {
                // Since the given argument was not a valid auth key, we try player names instead
                if (!CommandUtil.TryGetPlayerByName(_serverManager.Players, identifier, out var player)) {
                    if (addAction) {
                        _whiteList.AddPreList(identifier);
                        commandSender.SendMessage(
                            $"已将玩家名“{identifier}”加入预登记列表。下一个使用该用户名登录的玩家将自动加入白名单。");
                    } else {
                        _whiteList.RemovePreList(identifier);
                        commandSender.SendMessage(
                            $"已将玩家名“{identifier}”从预登记列表移除。下一个使用该用户名登录的玩家将不再自动加入白名单。");
                    }

                    return;
                }

                var playerData = (ServerPlayerData) player;

                if (addAction) {
                    _whiteList.Add(playerData.AuthKey);
                    commandSender.SendMessage(
                        $"玩家“{player.Username}”的认证密钥已加入白名单。");
                } else {
                    _whiteList.Remove(playerData.AuthKey);
                    commandSender.SendMessage(
                        $"玩家“{player.Username}”的认证密钥已从白名单移除。");
                }
            }
        } else if (action == "prelist") {
            commandSender.SendMessage($"预登记的玩家名：{_whiteList.GetPreListed()}");
        } else if (action == "clear") {
            if (args.Length < 3) {
                _whiteList.Clear();
                commandSender.SendMessage("白名单已清空。");
                return;
            }

            if (args[2] == "prelist") {
                _whiteList.ClearPreList();
                commandSender.SendMessage("白名单预登记列表已清空。");
            } else {
                commandSender.SendMessage($"用法错误：使用“{Trigger} clear prelist”清空预登记列表。");
            }
        } else {
            SendUsage(commandSender);
        }
    }

    /// <summary>
    /// Send the general command usage to the given command sender.
    /// </summary>
    /// <param name="commandSender">The command sender to send to.</param>
    private void SendUsage(ICommandSender commandSender) {
        commandSender.SendMessage($"用法：{Trigger} <on|off|add|remove|prelist|clear> [参数]");
    }
}
