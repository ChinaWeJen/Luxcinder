using Microsoft.Xna.Framework.Graphics;
using SubworldLibrary;
using Terraria.GameContent.Generation;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.WorldBuilding;

namespace Luxcinder.Content.World.OlympusRange;

public sealed class OlympusNemoPoint : Subworld
{
    internal const int WaterTileY = 120;
    private const int TileSize = 16;
    private const int DeepWaterMargin = 96;

    internal static bool Active => SubworldSystem.IsActive<OlympusNemoPoint>();
    public override int Width => 840;
    public override int Height => 1200;
    public override bool NormalUpdates => true;
    public override LocalizedText DisplayName => Language.GetText("Mods.Luxcinder.Buffs.NemoPoint.DisplayName");

    public override List<GenPass> Tasks => [new PassLegacy("Nemo Point", (progress, _) =>
    {
        progress.Message = DisplayName.Value;
        Main.spawnTileX = Main.maxTilesX / 2;
        Main.spawnTileY = WaterTileY;
        Main.worldSurface = WaterTileY;
        Main.rockLayer = WaterTileY + 100;

        for (int x = 0; x < Main.maxTilesX; x++)
        {
            for (int y = WaterTileY; y < Main.maxTilesY; y++)
            {
                Tile tile = Main.tile[x, y];
                tile.LiquidType = LiquidID.Water;
                tile.LiquidAmount = byte.MaxValue;
            }
        }
        Liquid.ReInit();
        WorldGen.WaterCheck();
    })];

    // OlympusVoyage draws the water transition over the loading screen.
    public override void DrawMenu(GameTime gameTime)
    {
        if (!ModContent.GetInstance<OlympusVoyage>().Sailing) base.DrawMenu(gameTime);
    }

    internal static void StartDive(Player player)
    {
        player.RemoveAllGrapplingHooks();
        if (player.mount.Active) player.mount.Dismount(player);
        player.gravDir = 1f;
        player.Center = new Vector2((Main.spawnTileX + .5f) * TileSize, (WaterTileY + 4) * TileSize);
        player.fallStart = (int)(player.position.Y / TileSize);
        player.velocity = new Vector2(2f, 3f);
        player.wet = true;
        if (Main.netMode == NetmodeID.MultiplayerClient)
            NetMessage.SendData(MessageID.PlayerControls, number: player.whoAmI);
    }

    internal static void ContinueDive(Player player)
    {
        float limit = (Main.maxTilesY - DeepWaterMargin) * TileSize;
        if (player.Center.Y < limit) return;

        // Both positions are in dark, open water. Keep the descent and camera offset across the wrap.
        float distance = (Main.maxTilesY - WaterTileY - 2 * DeepWaterMargin) * TileSize;
        player.position.Y -= distance;
        player.fallStart -= (int)(distance / TileSize);
        Main.screenPosition.Y -= distance;
        if (Main.netMode == NetmodeID.MultiplayerClient)
            NetMessage.SendData(MessageID.PlayerControls, number: player.whoAmI);
    }

    internal static void DrawTransition(SpriteBatch batch, Texture2D pixel, Rectangle screen, float coverage)
    {
        if (coverage <= 0f) return;
        const int edge = 80;
        Rectangle source = new(0, 0, 1, 1);
        int surface = (int)MathHelper.Lerp(screen.Height, -edge, coverage);
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone);
        for (int y = Math.Max(0, surface); y < Math.Min(screen.Height, surface + edge); y++)
        {
            float depth = (y - surface) / (float)edge;
            Color water = Color.Lerp(new Color(39, 107, 138), new Color(4, 19, 35), depth);
            batch.Draw(pixel, new Rectangle(0, y, screen.Width, 1), source, water * depth);
        }
        int deep = Math.Max(0, surface + edge);
        if (deep < screen.Height)
            batch.Draw(pixel, new Rectangle(0, deep, screen.Width, screen.Height - deep), source, new Color(4, 19, 35));
        batch.End();
    }
}

public sealed class NemoPoint : ModBuff
{
    public override string Texture => "Luxcinder/Content/World/OlympusRange/DeepSeaFear";

    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        Main.buffNoSave[Type] = true;
        Main.buffNoTimeDisplay[Type] = true;
        BuffID.Sets.NurseCannotRemoveDebuff[Type] = true;
    }
}
