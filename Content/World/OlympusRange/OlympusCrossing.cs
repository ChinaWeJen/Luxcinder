using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using SubworldLibrary;
using Terraria;
using Terraria.GameContent;
using Terraria.GameContent.Generation;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.WorldBuilding;

namespace Luxcinder.Content.World.OlympusRange;

public sealed class OlympusCrossing : Subworld
{
    private const string CrossingClockKey = "Luxcinder:OlympusCrossingClock";
    private const string CrossingMoonKey = "Luxcinder:OlympusCrossingMoonPhase";
    internal const int SeaWidth = 600;
    internal const int SeaHeight = 768;
    internal const int DeckY = 120;
    internal const int WaterY = 121;
    private const int WestExit = 36;
    private const int EastExit = 564;
    private const int WestMooring = 82;
    private const int EastMooring = 518;

    internal static bool Active => SubworldSystem.Current is OlympusCrossing;
    internal static string Text(string key) => Language.GetTextValue("Mods.Luxcinder.OlympusVoyage." + key);
    internal static int ExitSide(Player player)
    {
        int x = player.Center.ToTileCoordinates().X;
        return x <= WestExit ? -1 : x >= EastExit ? 1 : 0;
    }

    internal static bool AtWestBoat(Player player) =>
        Math.Abs(player.Center.X / 16f - WestMooring) <= 8f &&
        Math.Abs(player.Bottom.Y / 16f - DeckY) <= 6f;

    internal static Vector2 EastBoatPosition(Player player) =>
        new(EastMooring * 16f - player.width * .5f, BoatDeckWorldY(EastMooring * 16f) - player.height);

    internal static float BoatDeckWorldY(float worldX) =>
        DeckY * 16f + MathF.Sin(Main.GlobalTimeWrappedHourly * 1.15f + worldX * .0045f) * 2f;

    public override int Width => SeaWidth;
    public override int Height => SeaHeight;
    public override bool ShouldSave => false;
    public override bool NormalUpdates => true;
    public override LocalizedText DisplayName => Language.GetText("Mods.Luxcinder.OlympusVoyage.Crossing");

    public override void DrawMenu(GameTime gameTime)
    {
        if (SubworldSystem.Current == this)
            ModContent.GetInstance<OlympusVoyage>().DrawLoading();
        else
            base.DrawMenu(gameTime);
    }

    public override List<GenPass> Tasks => [new PassLegacy("Olympus Sea Crossing", (progress, _) =>
    {
        progress.Message = Text("Crossing");
        BuildRoute();
    })];

    public override void CopyMainWorldData()
    {
        SubworldSystem.CopyWorldData(CrossingClockKey, Main.time + (Main.dayTime ? 0d : Main.dayLength));
        SubworldSystem.CopyWorldData(CrossingMoonKey, Main.moonPhase);
    }

    public override void ReadCopiedMainWorldData()
    {
        if (!Active || Main.netMode == NetmodeID.MultiplayerClient) return;

        double clock = SubworldSystem.ReadCopiedWorldData<double>(CrossingClockKey);
        Main.dayTime = clock < Main.dayLength;
        Main.time = Main.dayTime ? clock : clock - Main.dayLength;
        Main.moonPhase = SubworldSystem.ReadCopiedWorldData<int>(CrossingMoonKey);
    }

    public override void OnLoad()
    {
        Main.raining = false;
        Main.cloudAlpha = 0f;
    }

    private static void BuildRoute()
    {
        Main.spawnTileX = WestMooring;
        Main.spawnTileY = DeckY;
        Main.worldSurface = 151;
        Main.rockLayer = 590;

        for (int x = 0; x < SeaWidth; x++)
        {
            float broadRidge = MathF.Sin(x * .012f + 1.1f);
            float shelf = MathF.Sin(x * .031f + MathF.Sin(x * .006f) * 1.4f);
            float detail = MathF.Sin(x * .097f + .8f);
            int bed = (int)MathF.Round(654f + broadRidge * 24f + shelf * 12f + detail * 5f);
            for (int y = WaterY; y < SeaHeight; y++)
            {
                if (y >= bed)
                    SetTile(x, y, y < bed + 12 ? TileID.Sand : TileID.Stone);
                else
                {
                    Tile tile = Main.tile[x, y];
                    tile.LiquidType = LiquidID.Water;
                    tile.LiquidAmount = byte.MaxValue;
                }
            }
        }

        WorldGen.RangeFrame(1, 590, SeaWidth - 2, SeaHeight - 2);
    }

    private static void SetTile(int x, int y, ushort type)
    {
        Tile tile = Main.tile[x, y];
        tile.HasTile = true;
        tile.TileType = type;
        tile.LiquidAmount = 0;
    }

    internal static void DrawBoat(SpriteBatch batch, Texture2D pixel)
    {
        Player player = Main.LocalPlayer;
        if (!Active || !player.active || player.dead) return;

        Matrix transform = Main.GameViewMatrix.TransformationMatrix;
        Vector2 world = new(player.Center.X, BoatDeckWorldY(player.Center.X));
        Vector2 screen = Vector2.Transform(world - Main.screenPosition, transform);
        float scaleX = MathF.Abs(transform.M11);
        float scaleY = MathF.Abs(transform.M22);
        if (scaleX <= 0f || scaleY <= 0f) return;

        int centerX = (int)MathF.Round(screen.X);
        int deckY = (int)MathF.Round(screen.Y);
        Color outline = new(27, 35, 39);
        Color hull = new(73, 48, 37);
        Color hullLight = new(129, 86, 55);
        Color deck = new(172, 127, 78);
        Color seam = new(92, 62, 43);
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone);
        try
        {
            DrawBoatPart(batch, pixel, centerX, deckY, scaleX, scaleY, -77, 6, 154, 11, outline);
            DrawBoatPart(batch, pixel, centerX, deckY, scaleX, scaleY, -87, 9, 10, 7, outline);
            DrawBoatPart(batch, pixel, centerX, deckY, scaleX, scaleY, 77, 9, 10, 7, outline);
            DrawBoatPart(batch, pixel, centerX, deckY, scaleX, scaleY, -78, 5, 156, 8, hull);
            DrawBoatPart(batch, pixel, centerX, deckY, scaleX, scaleY, -85, 8, 7, 5, hull);
            DrawBoatPart(batch, pixel, centerX, deckY, scaleX, scaleY, 78, 8, 7, 5, hull);
            DrawBoatPart(batch, pixel, centerX, deckY, scaleX, scaleY, -71, 2, 142, 4, hullLight);
            DrawBoatPart(batch, pixel, centerX, deckY, scaleX, scaleY, -64, 2, 128, 2, deck);
            DrawBoatPart(batch, pixel, centerX, deckY, scaleX, scaleY, -72, 11, 144, 2, seam);
            DrawBoatPart(batch, pixel, centerX, deckY, scaleX, scaleY, -48, 1, 2, 4, deck);
            DrawBoatPart(batch, pixel, centerX, deckY, scaleX, scaleY, 46, 1, 2, 4, deck);
        }
        finally
        {
            batch.End();
        }
    }

    private static void DrawBoatPart(SpriteBatch batch, Texture2D pixel, int centerX, int deckY,
        float scaleX, float scaleY, int offsetX, int offsetY, int width, int height, Color color)
    {
        Rectangle destination = new(
            centerX + (int)MathF.Round(offsetX * scaleX),
            deckY + (int)MathF.Round(offsetY * scaleY),
            Math.Max(1, (int)MathF.Round(width * scaleX)),
            Math.Max(1, (int)MathF.Round(height * scaleY)));
        batch.Draw(pixel, destination, new Rectangle(0, 0, 1, 1), color);
    }
}

public sealed class OlympusCrossingSpawns : GlobalNPC
{
    public override void EditSpawnRate(Player player, ref int spawnRate, ref int maxSpawns)
    {
        if (OlympusCrossing.Active)
            maxSpawns = 0;
    }
}
