using Terraria.ModLoader;

namespace LuxcinderDevTools;

public sealed class LuxcinderDevTools : Mod
{
    public override void Unload() => Adapters.BridgeClient.Reset();
}
