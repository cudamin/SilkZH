using SSMP.Api.Client;
using SSMP.Api.Server;

namespace SSMP.Game;

// Use the normal addon compatibility check. An older client has no scene objects for
// reinforcements and cannot apply their updates. No change to the game/save version.
internal static class PartyEdition {
    public const string Key = "SilkboundZH";
    public const string Revision = "2.0";

    public static void Register() {
        ClientAddon.RegisterAddon(new Local());
        ServerAddon.RegisterAddon(new Host());
    }

    private sealed class Local : ClientAddon {
        protected override string Name => Key;
        protected override string Version => Revision;
        public override uint ApiVersion => 1;
        public override bool NeedsNetwork => true;
        public override void Initialize(IClientApi clientApi) => BossRallyWire.RegisterClient(this, clientApi);
    }

    private sealed class Host : ServerAddon {
        protected override string Name => Key;
        protected override string Version => Revision;
        public override uint ApiVersion => 1;
        public override bool NeedsNetwork => true;
        public override void Initialize(IServerApi serverApi) => BossRallyWire.RegisterServer(this, serverApi);
    }
}
