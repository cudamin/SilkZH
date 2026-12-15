using System;
using SSMP.Game.Settings;
using UnityEngine;

namespace SSMP.Ui.GameMenu;

// All rows come from the game's Game Options template, including its cursors,
// left/right keyboard and gamepad controls, sounds, focus and fade transitions.
internal sealed class PartyOptions {
    private readonly ModSettings _settings;
    private readonly ServerSettings _host;
    private readonly GameScreen _rules;
    private readonly GameObject _style, _assembly, _scaling, _aid, _ladders, _map;
    private static readonly string[] Styles = ["自由探索", "结伴同行", "挑战", "休闲"];
    private static readonly string[] Meetings = ["各自行动", "询问队友", "集合并等待", "直接集合", "只等待"];
    private static readonly string[] Difficulty = ["常规加成", "参战人数"];
    private static readonly string[] AidOptions = ["关闭", "一次", "两次", "三次"];
    private static readonly string[] LadderOptions = ["原有时长", "延长停留"];
    private static readonly string[] MapOptions = ["罗盘规则", "始终显示"];

    internal PartyOptions(ModSettings settings, GameScreen view, GameScreen rules) {
        _settings = settings;
        _host = settings.HostRules();
        _rules = rules;
        void Personal(string key, string[] names, int current, Action<int> change) =>
            view.AddChoice(key, names, current, i => { change(i); settings.Save(); });
        Personal("Party Panel", ["自动", "完整", "隐藏"], settings.PartyPanel, i => settings.PartyPanel = (byte)i);
        Personal("Party Fade", ["动态淡化", "仅重叠时", "不淡化"], settings.PartyFade, i => settings.PartyFade = (byte)i);
        Personal("Party Effects", ["简化", "完整", "极简"], settings.PartyEffects, i => settings.PartyEffects = (byte)i);
        Personal("Party Signals", ["关", "开"], settings.PartySignals ? 1 : 0, i => settings.PartySignals = i == 1);

        GameObject Option(string key, string[] names, Action<int> change) => rules.AddChoice(key, names, 0, i => {
            change(i);
            _settings.Save();
            Refresh();
            rules.SetMessage(Summary());
        });
        _style = Option("Play Style", Styles, i => {
            if (i < Styles.Length) PartyRules.Apply(_host, (PlayStyle)i);
        });
        _assembly = Option("Assembly", Meetings, i => PartyRules.SetAssembly(_host, (AssemblyMode)i));
        _scaling = Option("Scaling", Difficulty, i => {
            if (i >= Difficulty.Length) return;
            _host.BossHealthFixed = 0;
            _host.DynamicDifficulty = i == 1;
        });
        _aid = Option("Aid", AidOptions, i => {
            _host.RebindEnabled = i != 0;
            if (i > 0 && i < AidOptions.Length) _host.RebindsPerFight = (byte)i;
        });
        _ladders = Option("Ladders", LadderOptions, i => _host.KeepLadders = i == 1);
        _map = Option("Map Icons", MapOptions, i => _host.AlwaysShowMapIcons = i == 1);
        Refresh();
    }

    internal void Refresh() {
        var style = PartyRules.Match(_host);
        _rules.SetChoices(_style, style.HasValue ? Styles : [.. Styles, "自定义"], style.HasValue ? (int)style.Value : Styles.Length);
        _rules.SetChoices(_assembly, Meetings, (int)PartyRules.Assembly(_host));
        if (_host.BossHealthFixed > 0)
            _rules.SetChoices(_scaling, [.. Difficulty, $"固定 {_host.BossHealthFixed}%"], Difficulty.Length);
        else
            _rules.SetChoices(_scaling, Difficulty, _host.DynamicDifficulty ? 1 : 0);
        int count = _host.RebindEnabled ? _host.RebindsPerFight : 0;
        var custom = _host.RebindEnabled && (count == 0 || count >= AidOptions.Length);
        _rules.SetChoices(_aid, custom ? [.. AidOptions, $"{count} 次"] : AidOptions, custom ? AidOptions.Length : count);
        _rules.SetChoices(_ladders, LadderOptions, _host.KeepLadders ? 1 : 0);
        _rules.SetChoices(_map, MapOptions, _host.AlwaysShowMapIcons ? 1 : 0);
    }

    internal string Summary() {
        var boss = PartyRules.BossHealth(_host);
        if (_host.DynamicDifficulty && _host.BossHealthFixed == 0)
            return boss + (CoopLimit.Total == 5 ? "，一至五人分别为 1、1.7、2.5、3.3、4 倍。" : "，一至四人分别为 1、1.7、2.5、3.3 倍。");
        var hint = PartyRules.Assembly(_host) switch {
            AssemblyMode.Free => "可分头探索",
            AssemblyMode.Invite => "队友可拒绝邀请",
            AssemblyMode.WaitOnly => "需自行到场",
            AssemblyMode.RallyOnly => "开战时自动集合",
            _ => "全员到齐后开战"
        };
        return $"{hint}。小怪生命 {(_host.DoubleMobHealth ? "2" : "1.5")} 倍，{boss}。";
    }
}
