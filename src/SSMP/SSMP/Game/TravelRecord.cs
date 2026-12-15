using SSMP.Api.Client;
using SSMP.Api.Command;
using SSMP.Api.Command.Client;
using SSMP.Hooks;
using SSMP.Ui;
using UnityEngine;

namespace SSMP.Game;

// Local, in-memory observations only. Replays of peers' hits must not be attributed
// to this player. The server remains the authority for the actual battle outcome.
internal sealed class TravelRecord : IClientCommand, ICommandWithDescription {
    private static TravelRecord? _current;
    private int _hits, _falls;
    private long _healthLost;
    private float _start;

    internal static void Register(IClientApi api) {
        var record = new TravelRecord();
        api.CommandManager.RegisterCommand(record);
        api.ClientManager.ConnectEvent += record.Start;
        api.ClientManager.DisconnectEvent += record.Stop;
    }

    private void Start() {
        Stop();
        _current = this;
        _start = Time.realtimeSinceStartup;
        EventHooks.HeroControllerDie += CountDeath;
    }

    private void Stop() {
        EventHooks.HeroControllerDie -= CountDeath;
        _current = null;
        _healthLost = _hits = _falls = 0;
    }

    private void CountDeath(bool nonLethal, bool frostDeath) {
        if (!nonLethal) _falls++;
    }

    internal static void NoteHit(int before, int after) {
        if (_current is not { } record || before <= 0 || after >= before) return;
        record._hits++;
        record._healthLost += before - System.Math.Max(0, after);
    }

    public string Trigger => "/stats";
    public string[] Aliases => [];
    public string Description => "查看自己本次联机的战斗记录。";
    public void Execute(string[] arguments) {
        if (_current == null) return;
        int time = (int)(Time.realtimeSinceStartup - _start);
        UiManager.InternalChatBox.AddMessage($"同行 {time / 60} 分 {time % 60} 秒　命中 {_hits} 次　造成伤害约 {_healthLost}　阵亡 {_falls} 次");
    }
}
