#nullable enable
using Terraria.ModLoader;
using Microsoft.Xna.Framework.Graphics;

namespace Luxcinder.Common.Rendering;

internal sealed class LuxDrawFrameCounterSystem : ModSystem
{
    public static ulong DrawFrameId { get; private set; }

    public override void PostDrawInterface(SpriteBatch spriteBatch)
    {
        DrawFrameId++;
    }

    public override void OnWorldUnload()
    {
        DrawFrameId = 0;
    }

    public override void Unload()
    {
        DrawFrameId = 0;
    }
}
