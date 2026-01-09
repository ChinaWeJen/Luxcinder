using Terraria.ModLoader;

namespace Luxcinder.Common.Lifecycle;

internal sealed class LuxLifecycleSystem : ModSystem
{
    public override void OnModUnload()
    {
        LuxLifecycle.Unload();
    }
}
