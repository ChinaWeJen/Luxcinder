#nullable enable
using Terraria.ModLoader;

namespace Luxcinder.Functions.Features.Dialogue.UI.Portraits;

/// <summary>
/// 确保热重载/卸载时清空静态注册表，避免残留 Profile 导致行为诡异。
/// </summary>
public sealed class PortraitProfileRegistrySystem : ModSystem
{
    public override void Unload()
    {
        PortraitProfileRegistry.Clear();
    }
}
