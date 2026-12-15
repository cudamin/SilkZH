using System.Linq;
using System.Reflection;
using SSMP.Api.Command.Server;
using SSMP.Game.Server;
using SSMP.Game.Server.Save;
using SSMP.Game.Settings;
using SSMP.Game.Client.Entity;
using SSMP.Api.Command;

namespace SSMP.Game.Command.Server;

/// <summary>
/// Command for managing server settings.
/// </summary>
internal class SettingsCommand : IServerCommand, ICommandWithDescription {
    /// <inheritdoc />
    public string Trigger => "/set";

    /// <inheritdoc />
    public string[] Aliases => [];

    /// <inheritdoc />
    public string Description => "房间预设 /set preset B、A、C 或 relax。单独调整 mobhp、bosswarp、bosswait、bossconfirm、dynamic 或 ladders。";

    /// <inheritdoc />
    public bool AuthorizedOnly => true;

    /// <summary>
    /// The server manager instance.
    /// </summary>
    private readonly ServerManager _serverManager;

    /// <summary>
    /// The server settings.
    /// </summary>
    protected readonly ServerSettings ServerSettings;

    public SettingsCommand(ServerManager serverManager, ServerSettings serverSettings) {
        _serverManager = serverManager;
        ServerSettings = serverSettings;
    }

    /// <inheritdoc />
    public virtual void Execute(ICommandSender commandSender, string[] args) {
        if (args.Length < 2) {
            commandSender.SendMessage($"用法：{Trigger} <名称> [值]");
            return;
        }

        var settingName = args[1].ToLower().Replace("_", "").Replace("-", "");

        if (settingName == "preset") {
            if (args.Length < 3) {
                commandSender.SendMessage(PartyRules.Match(ServerSettings) switch {
                    PlayStyle.Explore => "B · 自由探索", PlayStyle.Together => "A · 结伴同行",
                    PlayStyle.Challenge => "C · 挑战", PlayStyle.Relaxed => "休闲", _ => "自定义规则"
                });
                return;
            }
            PlayStyle? style = args[2].ToLowerInvariant() switch {
                "b" => PlayStyle.Explore, "a" => PlayStyle.Together, "c" => PlayStyle.Challenge,
                "relax" => PlayStyle.Relaxed, _ => null
            };
            if (!style.HasValue) {
                commandSender.SendMessage("请选择 B（自由探索）、A（结伴同行）、C（挑战）或 relax（休闲）。");
                return;
            }
            PartyRules.Apply(ServerSettings, style.Value);
            _serverManager.OnUpdateServerSettings();
            commandSender.SendMessage("已更新房间预设。小怪和首领生命从下个房间和下一场战斗起生效。");
            return;
        }

        var propertyInfos = typeof(ServerSettings).GetProperties();

        PropertyInfo? settingProperty = null;
        foreach (var prop in propertyInfos) {
            // Check if the property name in lower case equals the argument
            if (prop.Name.ToLower().Equals(settingName)) {
                settingProperty = prop;
                break;
            }
            
            // Alternatively check for the alias attribute and all aliases
            var aliasAttribute = prop.GetCustomAttribute<SettingAliasAttribute>();
            if (aliasAttribute != null) {
                if (aliasAttribute.Aliases.Contains(settingName)) {
                    settingProperty = prop;
                    break;
                }
            }
        }

        if (settingProperty == null || !settingProperty.CanRead) {
            commandSender.SendMessage($"找不到名称为“{settingName}”的设置。");
            return;
        }
        
        var propName = settingProperty.Name;

        if (propName == nameof(ServerSettings.AllowSkins)) {
            commandSender.SendMessage("联机造型由系统自动分配，每人独占一款，无法手动更换或关闭。");
            return;
        }

        if (propName == nameof(ServerSettings.DoubleMobHealth)) {
            if (args.Length < 3) {
                commandSender.SendMessage($"当前小怪血量为 {(ServerSettings.DoubleMobHealth ? "2" : "1.5")} 倍。");
            } else if (PatrolRules.ParseMultiplier(args[2]) is { } twice) {
                ServerSettings.DoubleMobHealth = twice;
                _serverManager.OnUpdateServerSettings();
                commandSender.SendMessage($"小怪血量已设为 {(twice ? "2" : "1.5")} 倍，进入新房间时生效。");
            } else {
                commandSender.SendMessage("可输入 /set mobhp 1.5 或 /set mobhp 2。");
            }
            return;
        }

        if (args.Length < 3) {
            // The user only supplied the name of the setting, so we print its value
            var currentValue = settingProperty.GetValue(ServerSettings, null);

            commandSender.SendMessage($"设置“{propName}”当前值为：{currentValue}");
            return;
        }

        var newValueString = args[2];

        if (!settingProperty.CanWrite) {
            commandSender.SendMessage($"无法修改设置“{propName}”（该设置不可写）。");
            return;
        }

        object newValueObject;

        if (settingProperty.PropertyType == typeof(bool)) {
            if (!TryParseBool(newValueString, out var newValueBool)) {
                commandSender.SendMessage("请为此设置提供布尔值（true/false 或 on/off）。");
                return;
            }

            newValueObject = newValueBool;
        } else if (settingProperty.PropertyType == typeof(byte)) {
            if (!byte.TryParse(newValueString, out var newValueByte)) {
                commandSender.SendMessage("请为此设置提供字节值（范围为 0 至 255）。");
                return;
            }

            newValueObject = newValueByte;
        } else {
            commandSender.SendMessage(
                $"无法修改设置“{propName}”（不支持此类型）。");
            return;
        }

        if (propName == nameof(ServerSettings.ConfirmRally) && newValueObject is true) {
            PartyRules.SetAssembly(ServerSettings, AssemblyMode.Invite);
            _serverManager.OnUpdateServerSettings();
            commandSender.SendMessage("已启用集合邀请，关闭全员等待。队友可自行决定是否前往。");
            return;
        }
        if (settingProperty.GetValue(ServerSettings).Equals(newValueObject)) {
            commandSender.SendMessage($"设置“{propName}”已经是该值：{newValueObject}");
            return;
        }

        if (propName == nameof(ServerSettings.ItemSharing)) {
            var refusal = ModSaveLifecycle.LockRefusal(
                _serverManager.ItemSharingLocked,
                ServerSettings.ItemSharing,
                (bool) newValueObject
            );
            if (refusal != null) {
                commandSender.SendMessage(
                    $"此存档的物品共享已锁定为{(ServerSettings.ItemSharing ? "开启" : "关闭")}。" +
                    "如需为新存档更改设置，请在创建房间前修改 ssmp\\modsettings.json 中的 ItemSharing。"
                );
                return;
            }
        }

        settingProperty.SetValue(ServerSettings, newValueObject, null);
        if (!ServerSettings.RallyAtBoss || ServerSettings.BossWaitRule) ServerSettings.ConfirmRally = false;

        commandSender.SendMessage(propName == nameof(ServerSettings.RallyAtBoss)
            ? $"首领战自动集合已{((bool)newValueObject ? "开启" : "关闭")}。"
            : $"已将设置“{propName}”修改为：{newValueObject}");

        _serverManager.OnUpdateServerSettings();
    }

    /// <summary>
    /// Parse "true"/"false" or "on"/"off", ignoring case.
    /// </summary>
    private static bool TryParseBool(string value, out bool result) {
        switch (value.ToLower()) {
            case "on":
                result = true;
                return true;
            case "off":
                result = false;
                return true;
            default:
                return bool.TryParse(value, out result);
        }
    }
}
