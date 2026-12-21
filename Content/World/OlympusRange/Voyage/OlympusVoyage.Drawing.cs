using System.Diagnostics;
using System.IO;
using Luxcinder.Content.Items.Vehicles;
using Luxcinder.Content.Vehicles.Boats;
using Luxcinder.Functions.Networking;
using ReLogic.Graphics;
using SubworldLibrary;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;
using SpoutStage = Luxcinder.Content.World.OlympusRange.OlympusWaterspoutBoatMotion.Stage;

namespace Luxcinder.Content.World.OlympusRange;

public sealed partial class OlympusVoyage
{
    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int cursor = layers.FindIndex(layer => layer.Name == "Vanilla: Mouse Text");
        if (cursor < 0) return;
        layers.Insert(cursor, new LegacyGameInterfaceLayer("Luxcinder: Olympus Passage", () =>
        {
            if (Sailing) return true;
            Player player = Main.LocalPlayer;
            OlympusVoyagePlayer traveler = player.GetModPlayer<OlympusVoyagePlayer>();
            if (player.active && !Main.mapFullscreen && (!Main.playerInventory || !player.mouseInterface) &&
                traveler.TryGetRecoverableBoat(out Vector2 recoverableDeck))
            {
                string instruction = OlympusDarkSea.Text("RecoverBoat");
                if (traveler.CanBoardParkedBoat)
                    instruction = OlympusDarkSea.Text("BoardBoat") + "    " + instruction;
                DrawMooringPrompt(recoverableDeck, instruction, traveler.BoatRecoveryProgress);
                return true;
            }
            if (OlympusDarkSea.LegacyActive) return true;
            if (OlympusIsland.At(player.Center.X))
            {
                if (player.active && traveler.AtHelm && !Main.mapFullscreen && !Main.playerInventory)
                    DrawCaption(OlympusDarkSea.Text("DisembarkBoat"),
                        new Vector2(Main.screenWidth, Main.screenHeight) / Main.UIScale, .82f);
                else if (player.active && !traveler.AtHelm && !Main.mapFullscreen && (!Main.playerInventory || !player.mouseInterface) &&
                    traveler.TryGetRightClickBoardingDeck(out Vector2 deck, out _) && deck.X == OlympusIsland.MooredBoatX)
                    DrawMooringPrompt(deck, OlympusDarkSea.Text("BoardBoat"));
                return true;
            }

            string caption = null;
            if (traveler.Afloat)
            {
                caption = OlympusDarkSea.Text("Boost") + "    " + OlympusDarkSea.Text("LeaveBoat");
                if (OlympusMainlandSea.IsNearEastOcean(player))
                    caption = OlympusDarkSea.Text("MainlandDirections") + "    " + caption;
                if (!OlympusMainWorld.Active && Main.netMode == NetmodeID.MultiplayerClient && SubworldSystem.Current == null &&
                    OlympusMainlandSea.NearGate(player) && !PassagePrepared)
                    caption = OlympusDarkSea.Text("PreparingPassage") + "    " + caption;
            }
            else if (traveler.AtHelm)
                caption = OlympusDarkSea.Text("LeaveBoat");
            else if (traveler.TryGetBoardingDeck(out _, out _))
            {
                string board = OlympusDarkSea.Text("BoardBoat");
                caption = caption == null ? board : caption + "    " + board;
            }
            if (caption != null)
                DrawCaption(caption, new Vector2(Main.screenWidth, Main.screenHeight) / Main.UIScale, .82f);
            return true;
        }, InterfaceScaleType.UI));
    }

    private void DrawVoyage(On_Main.orig_Draw orig, Main game, GameTime time)
    {
        if (Sailing && RetainsDepartureView)
        {
            DrawRetainedTransfer(orig, game, time);
            return;
        }

        orig(game, time);
        if (Main.gameMenu && (!_coveredFrame || _transferAt == 0 || Main.menuMode == 0))
        {
            if (Sailing) Stop();
            return;
        }
        if (!Sailing) return;

        var viewport = Main.instance.GraphicsDevice.Viewport;
        Rectangle screen = new(0, 0, viewport.Width, viewport.Height);

        if (!Main.gameMenu && _landedAt != 0 && _arrival == 0)
            _landingFrames = LandingInView(screen) ? _landingFrames + 1 : 0;

        double seconds = Stopwatch.GetElapsedTime(_departure).TotalSeconds;
        double? reveal = _arrival == 0 ? null : Stopwatch.GetElapsedTime(_arrival).TotalSeconds;
        float coverage = PassageCoverage(seconds, reveal);
        OlympusNemoPoint.DrawTransition(Main.spriteBatch, TextureAssets.MagicPixel.Value, screen, coverage);
        if (coverage >= 1f && !screen.IsEmpty) _coveredFrame = true;
    }

    private static void DrawParkedBoatBeforePlayers(On_Main.orig_DrawPlayers_BehindNPCs orig, Main game)
    {
        if (!Main.gameMenu && !Main.mapFullscreen)
            OlympusVoyageBoat.DrawParkedBoat(Main.spriteBatch, TextureAssets.MagicPixel.Value, inCrossing: false);
        orig(game);
    }

    private static void DrawVoyageBoatEffects(On_Main.orig_DrawPlayers_AfterProjectiles orig, Main game)
    {
        bool draw = !Main.gameMenu && !Main.mapFullscreen;
        if (draw && OlympusDarkSea.Local)
            GetInstance<OlympusDarkSeaRain>().DrawSeaBeforePlayers(Main.spriteBatch);
        if (draw && Main.LocalPlayer.active)
        {
            var voyage = GetInstance<OlympusVoyage>();
            if (voyage.Sailing && voyage.RetainsDepartureView)
                voyage._passageWorldDrawn = true;
            voyage.DrawPassageBuoys(Main.spriteBatch);
        }
        if (draw && (Main.LocalPlayer.GetModPlayer<OlympusVoyagePlayer>().InVoyageWorld || Main.LocalPlayer.GetModPlayer<OlympusVoyagePlayer>().WaterWake != null))
            OlympusVoyageBoat.DrawWorldEffects(Main.spriteBatch);
        orig(game);
        if (draw && OlympusDarkSea.Active)
            OlympusVoyageBoat.DrawParkedBoat(Main.spriteBatch, TextureAssets.MagicPixel.Value, inCrossing: true);
    }

    private static void DrawPlayerAtWaterspoutDepth(On_PlayerDrawLayers.orig_DrawPlayer_TransformDrawData orig,
        ref PlayerDrawSet drawInfo)
    {
        orig(ref drawInfo);
        if (!OlympusDarkSea.At(drawInfo.drawPlayer.Center.X)) return;
        float depth = drawInfo.drawPlayer.GetModPlayer<OlympusVoyagePlayer>().WaterspoutDrawDepth;
        if (depth == 0f) return;

        PlayerDrawLayers.DrawPlayer_ScaleDrawData(ref drawInfo, OlympusWaterspoutBoatMotion.ScaleAtDepth(depth));
        float opacity = OlympusWaterspoutBoatMotion.OpacityAtDepth(depth);
        if (opacity >= 1f) return;

        for (int i = 0; i < drawInfo.DrawDataCache.Count; i++)
        {
            DrawData draw = drawInfo.DrawDataCache[i];
            draw.color *= opacity;
            drawInfo.DrawDataCache[i] = draw;
        }
    }

    private static float? FindSeaHorizon(Rectangle screen)
    {
        if (screen.Height <= 0) return null;
        Player player = Main.LocalPlayer;
        float? water = player.GetModPlayer<OlympusVoyagePlayer>().MainlandWaterline;
        if (water == null)
        {
            int? tileWater = OlympusDarkSea.Active ? OlympusDarkSea.WaterY
                : OlympusIsland.Active ? OlympusIsland.SeaLevel
                : NearbyWaterSurface(player.Center.ToTileCoordinates());
            if (tileWater is not int row) return null;
            water = row * 16f;
        }
        Vector2 surface = new(player.Center.X, water.Value);
        float y = Vector2.Transform(surface - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix).Y;
        return Math.Clamp(y / screen.Height, 0f, 1f);
    }

    private static int? NearbyWaterSurface(Point player)
    {
        ReadOnlySpan<int> offsets = [0, -5, 5, -12, 12];
        foreach (int offset in offsets)
        {
            int x = player.X + offset;
            for (int y = player.Y - 8; y <= player.Y + 14; y++)
            {
                if (!WorldGen.InWorld(x, y, 2)) continue;
                Tile tile = Main.tile[x, y];
                if (tile.LiquidType == LiquidID.Water && tile.LiquidAmount >= 128 &&
                    Main.tile[x, y - 1].LiquidAmount < 128 && Main.tile[x, y + 1].LiquidAmount >= 128)
                    return y;
            }
        }
        return null;
    }

    private static bool LandingInView(Rectangle screen)
    {
        Player player = Main.LocalPlayer;
        Vector2 camera = Main.screenPosition;
        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        Vector2 position = Vector2.Transform(player.Center - camera, view);
        if (!player.active || player.dead || !screen.Contains((int)position.X, (int)position.Y))
            return false;
        if (Main.netMode != NetmodeID.MultiplayerClient) return true;

        var (first, last) = OlympusDarkSeaRain.WorldBounds(new Viewport(screen), view, camera);
        Point topLeft = (first + new Vector2(8f)).ToTileCoordinates();
        Point bottomRight = (last - new Vector2(8f)).ToTileCoordinates();
        return Main.sectionManager?.TilesLoaded(
            Math.Clamp(topLeft.X, 0, Main.maxTilesX - 1), Math.Clamp(topLeft.Y, 0, Main.maxTilesY - 1),
            Math.Clamp(bottomRight.X, 0, Main.maxTilesX - 1), Math.Clamp(bottomRight.Y, 0, Main.maxTilesY - 1)) == true;
    }

    private static void DrawMooringPrompt(Vector2 deck, string text, float progress = 0f)
    {
        Vector2 anchor = Vector2.Transform(deck - new Vector2(0f, BoatMount.DeckHeightAboveWater + 6f) -
            Main.screenPosition, Main.GameViewMatrix.TransformationMatrix) / Main.UIScale;
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        Vector2 textSize = font.MeasureString(text);
        Utils.DrawBorderStringFourWay(Main.spriteBatch, font, text, anchor.X, anchor.Y - 10f,
            Color.White, Color.Black, new Vector2(textSize.X * .5f, textSize.Y));

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Rectangle source = new Rectangle(0, 0, 1, 1);
        if (progress > 0f)
        {
            const int width = 72;
            Rectangle bar = new((int)anchor.X - width / 2, (int)anchor.Y - 6, width, 4);
            Main.spriteBatch.Draw(pixel, bar, source, Color.Black);
            bar.Inflate(-1, -1);
            bar.Width = (int)(bar.Width * progress);
            Main.spriteBatch.Draw(pixel, bar, source, Color.LightSkyBlue);
            return;
        }

        Vector2 left = anchor + new Vector2(-6f, -6f);
        Vector2 right = anchor + new Vector2(6f, -6f);
        Vector2 stroke = new(9f, 2f);
        Main.spriteBatch.Draw(pixel, left + Vector2.UnitY, source, Color.Black, MathHelper.PiOver4,
            Vector2.Zero, stroke, SpriteEffects.None, 0f);
        Main.spriteBatch.Draw(pixel, right + Vector2.UnitY, source, Color.Black, MathHelper.PiOver4 * 3f,
            Vector2.Zero, stroke, SpriteEffects.None, 0f);
        Main.spriteBatch.Draw(pixel, left, source, Color.White, MathHelper.PiOver4,
            Vector2.Zero, stroke, SpriteEffects.None, 0f);
        Main.spriteBatch.Draw(pixel, right, source, Color.White, MathHelper.PiOver4 * 3f,
            Vector2.Zero, stroke, SpriteEffects.None, 0f);
    }

    private static void DrawCaption(string text, Vector2 view, float opacity)
    {
        var font = FontAssets.MouseText.Value;
        Vector2 origin = new(font.MeasureString(text).X * .5f, 0f);
        Main.spriteBatch.DrawString(font, text, new Vector2(view.X * .5f, view.Y * .78f) + new Vector2(1, 2),
            Color.Black * opacity, 0f, origin, 1f, SpriteEffects.None, 0f);
        Main.spriteBatch.DrawString(font, text, new Vector2(view.X * .5f, view.Y * .78f),
            Color.White * opacity, 0f, origin, 1f, SpriteEffects.None, 0f);
    }
}
