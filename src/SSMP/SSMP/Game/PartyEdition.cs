using System;
using SSMP.Api.Client;
using SSMP.Api.Server;

namespace SSMP.Game;

// 3.1 adds boss DPS reports. All networked channels and the package's VERSION.txt
// use this build-specific revision, independently of the release version.
internal static class PartyEdition {
    public const string Key = "SilkboundZH";
    public const string Revision = CoopLimit.Total == 5 ? "3.1-5" : "3.1-4";

    public static void Register() {
        Channel(Key, (addon, api) => {
            BossRallyWire.RegisterClient(addon, api);
            TravelRecord.Register(api);
        }, BossRallyWire.RegisterServer);
        Channel("SilkZH.Status", PartyStatusWire.RegisterClient, PartyStatusWire.RegisterServer);
        Channel("SilkZH.Signal", SignalWire.RegisterClient, SignalWire.RegisterServer);
        Channel("SilkZH.Dps", BossDpsWire.RegisterClient, BossDpsWire.RegisterServer);
    }

    // SSMP permits a single typed sender and receiver per addon.
    private static void Channel(string name, Action<ClientAddon, IClientApi> client, Action<ServerAddon, IServerApi> server) {
        ClientAddon.RegisterAddon(new Local(name, client));
        ServerAddon.RegisterAddon(new Host(name, server));
    }

    private sealed class Local(string name, Action<ClientAddon, IClientApi> register) : ClientAddon {
        protected override string Name => name;
        protected override string Version => Revision;
        public override uint ApiVersion => 1;
        public override bool NeedsNetwork => true;
        public override void Initialize(IClientApi clientApi) => register(this, clientApi);
    }

    private sealed class Host(string name, Action<ServerAddon, IServerApi> register) : ServerAddon {
        protected override string Name => name;
        protected override string Version => Revision;
        public override uint ApiVersion => 1;
        public override bool NeedsNetwork => true;
        public override void Initialize(IServerApi serverApi) => register(this, serverApi);
    }
}
