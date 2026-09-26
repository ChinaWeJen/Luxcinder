#nullable enable
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Luxcinder.Content.Tiles.Building.DimLightStoneTabletA.UI;
using Luxcinder.Functions.UI.Runtime;
using Terraria;
using Terraria.DataStructures;
using Terraria.Enums;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;
using Luxcinder.Functions.Features.WorldInteraction;
using Luxcinder.Functions.Features.Blueprints;

namespace Luxcinder.Content.Tiles.Building.DimLightStoneTabletA
{

    public sealed class DimLightStoneTablet : ModTile
    {
        internal const int TileWidth = 15;
        internal const int TileHeight = 26;
        internal const float InteractionRangePixels = 720f;

        private const int FrameStep = 18;

        private const float BeamWidthPixels = 72f * 3f;
        private const float BeamScreenHeightFactor = 0.86f;
        private const float BeamTopMarginScreenPixels = 40f;

        private const int BeamTextureWidth = 512;
        private const int BeamTextureHeight = 512;
        private const int BeamSliceCount = 28;

        private static Texture2D? _beamTexture;
        private static GraphicsDevice? _beamTextureDevice;

        public override void SetStaticDefaults()
        {
            Main.tileFrameImportant[Type] = true;
            Main.tileNoAttach[Type] = true;
            Main.tileLavaDeath[Type] = false;

            TileObjectData.newTile.CopyFrom(TileObjectData.Style3x3);
            TileObjectData.newTile.Width = TileWidth;
            TileObjectData.newTile.Height = TileHeight;

            TileObjectData.newTile.CoordinateHeights = new int[TileHeight];
            for (int i = 0; i < TileHeight; i++)
                TileObjectData.newTile.CoordinateHeights[i] = 16;

            TileObjectData.newTile.CoordinateWidth = 16;
            TileObjectData.newTile.CoordinatePadding = 2;
            TileObjectData.newTile.Origin = new Point16(7, 23);
            TileObjectData.newTile.AnchorBottom = new AnchorData(
                AnchorType.SolidTile | AnchorType.SolidWithTop | AnchorType.SolidSide,
                TileObjectData.newTile.Width,
                0);

            Main.tileSolid[Type] = false;
            Main.tileSolidTop[Type] = false;
            Main.tileBlockLight[Type] = false;
            TileID.Sets.PreventsTileRemovalIfOnTopOfIt[Type] = true;

            TileObjectData.addTile(Type);
            AddMapEntry(new Color(120, 120, 130), CreateMapEntryName());

            WorldBuildingInteractionRegistry.Register(new WorldBuildingInteractionDefinition
            {
                TileType = Type,
                WidthTiles = TileWidth,
                HeightTiles = TileHeight,
                ResolveTopLeft = (x, y) => TryGetTopLeft(x, y, out Point topLeft) ? topLeft : null,
                HoverDelaySeconds = 2f,
                InteractionRangePixels = InteractionRangePixels,
                HighlightStrength = 0.20f,
            });
        }

        public override bool RightClick(int i, int j)
        {
            Player player = Main.LocalPlayer;
            if (player == null || !player.active)
                return false;

            if (!TryGetTopLeft(i, j, out Point topLeft))
                return true;

            if (DistanceToBounds(topLeft, player.Center) > InteractionRangePixels)
                return true;

            LuxUIManagerSystem.GetUI<StoneTabletMemoryLayer>().OpenAt(topLeft);
            return true;
        }

        public override void MouseOver(int i, int j)
        {
            Player player = Main.LocalPlayer;
            if (player == null || !player.active || !TryGetTopLeft(i, j, out Point topLeft))
                return;

            if (DistanceToBounds(topLeft, player.Center) > InteractionRangePixels)
                return;

            player.noThrow = 2;
            player.cursorItemIconEnabled = true;
            player.cursorItemIconID = ModContent.ItemType<global::Luxcinder.Content.Items.Placement.DimLightStoneTabletItem>();
        }

        public override bool PreDraw(int i, int j, SpriteBatch spriteBatch)
        {

            if (IsTopLeft(i, j))
                DrawHolyBeam(spriteBatch, new Point(i, j));

            return true;
        }

        internal static void UnloadRuntimeResources()
        {
            Texture2D? tex = _beamTexture;
            _beamTexture = null;
            _beamTextureDevice = null;
            if (tex == null)
                return;

            try
            {
                Main.RunOnMainThread(() =>
                {
                    try
                    {
                        if (!tex.IsDisposed)
                            tex.Dispose();
                    }
                    catch
                    {
                    }
                }).GetAwaiter().GetResult();
            }
            catch
            {

            }
        }

        public override void NumDust(int i, int j, bool fail, ref int num) => num = fail ? 1 : 3;

        private static bool IsTopLeft(int i, int j)
        {
            Tile tile = Main.tile[i, j];
            if (tile == null || !tile.HasTile)
                return false;

            int frameWidthPixels = TileWidth * FrameStep;
            int frameHeightPixels = TileHeight * FrameStep;
            return tile.TileFrameX % frameWidthPixels == 0 && tile.TileFrameY % frameHeightPixels == 0;
        }

        internal static bool TryGetTopLeft(int i, int j, out Point topLeft)
        {
            topLeft = default;
            if (!WorldGen.InWorld(i, j, 1))
                return false;

            Tile tile = Main.tile[i, j];
            int tileType = ModContent.TileType<DimLightStoneTablet>();
            if (tile == null || !tile.HasTile || tile.TileType != tileType)
                return false;

            int frameWidthPixels = TileWidth * FrameStep;
            int frameHeightPixels = TileHeight * FrameStep;
            int localX = tile.TileFrameX % frameWidthPixels / FrameStep;
            int localY = tile.TileFrameY % frameHeightPixels / FrameStep;
            topLeft = new Point(i - localX, j - localY);
            return IsValidTopLeft(topLeft);
        }

        internal static bool IsValidTopLeft(Point topLeft)
        {
            if (!WorldGen.InWorld(topLeft.X, topLeft.Y, 1) ||
                !WorldGen.InWorld(topLeft.X + TileWidth - 1, topLeft.Y + TileHeight - 1, 1))
                return false;

            Tile tile = Main.tile[topLeft.X, topLeft.Y];
            return tile is { HasTile: true } &&
                   tile.TileType == ModContent.TileType<DimLightStoneTablet>() &&
                   IsTopLeft(topLeft.X, topLeft.Y);
        }

        internal static Rectangle GetWorldBounds(Point topLeft)
            => new(topLeft.X * 16, topLeft.Y * 16, TileWidth * 16, TileHeight * 16);

        internal static float DistanceToBounds(Point topLeft, Vector2 point)
        {
            Rectangle bounds = GetWorldBounds(topLeft);
            float x = MathHelper.Clamp(point.X, bounds.Left, bounds.Right);
            float y = MathHelper.Clamp(point.Y, bounds.Top, bounds.Bottom);
            return Vector2.Distance(point, new Vector2(x, y));
        }

        private static float GetPostScanFade(Point topLeft)
        {
            if (StrangeConstructionAnimationSystem.IsAnimating(topLeft.X, topLeft.Y))
                return 0f;

            if (!StrangeConstructionAnimationSystem.TryGetScanCompletion(topLeft, out ulong completedTick))
                return 1f;

            const ulong fadeTicks = 7UL * 60UL;
            float t = MathHelper.Clamp((Main.GameUpdateCount - completedTick) / (float)fadeTicks, 0f, 1f);
            return SmoothStep01(t);
        }

        private static void DrawHolyBeam(SpriteBatch spriteBatch, Point topLeft)
        {
            if (Main.dedServ)
                return;

            float scanFade = GetPostScanFade(topLeft);
            if (scanFade <= 0.001f)
                return;

            Texture2D beamTexture = GetBeamTexture();
            if (beamTexture == TextureAssets.MagicPixel.Value)
                return;

            Vector2 offScreen = Main.drawToScreen ? Vector2.Zero : new Vector2(Main.offScreenRange);

            float centerWorldX = (topLeft.X + TileWidth * 0.5f) * 16f;
            float baseWorldY = (topLeft.Y + TileHeight) * 16f;
            Vector2 baseScreen = new Vector2(centerWorldX, baseWorldY) - Main.screenPosition + offScreen;

            float time = (float)Main.GlobalTimeWrappedHourly;
            baseScreen.X += MathF.Sin(time * 0.25f) * 0.6f;

            float zoomY = Main.GameViewMatrix.Zoom.Y;
            if (zoomY <= 0.001f)
                zoomY = 1f;

            float desiredBeamHeight = (Main.screenHeight / zoomY) * BeamScreenHeightFactor;
            float topMargin = BeamTopMarginScreenPixels / zoomY;

            float beamTopY = baseScreen.Y - desiredBeamHeight;
            if (beamTopY < topMargin)
                beamTopY = topMargin;

            float beamHeight = baseScreen.Y - beamTopY;
            if (beamHeight <= 48f)
                return;

            float marginX = BeamWidthPixels * 0.6f + 700f;
            if (baseScreen.X < -marginX || baseScreen.X > Main.screenWidth + marginX)
                return;
            if (beamTopY > Main.screenHeight + 700f || baseScreen.Y < -900f)
                return;

            float distanceFade = 1f;
            Player player = Main.LocalPlayer;
            if (player != null && player.active)
            {
                const float fadeStart = 950f;
                const float fadeEnd = 2200f;
                float dist = Vector2.Distance(player.Center, new Vector2(centerWorldX, baseWorldY));
                float t = MathHelper.Clamp((dist - fadeStart) / (fadeEnd - fadeStart), 0f, 1f);
                distanceFade = 1f - SmoothStep01(t);
                if (distanceFade <= 0.001f)
                    return;
            }

            float heightFade = MathHelper.Clamp(beamHeight / desiredBeamHeight, 0f, 1f);
            heightFade = SmoothStep01(heightFade);

            float pulse = 0.92f + (MathF.Sin(time * 0.6f) * 0.5f + 0.5f) * 0.10f;
            float intensity = 0.42f * distanceFade * pulse * heightFade * scanFade;
            if (intensity <= 0.001f)
                return;

            Color tint = new Color(85, 232, 255);
            Rectangle beam = new Rectangle(
                (int)(baseScreen.X - BeamWidthPixels * 0.5f),
                (int)beamTopY,
                (int)BeamWidthPixels,
                (int)beamHeight);

            float scroll1 = time * 58f;
            float scroll2 = -time * 41f + 137f;

            DrawHolyBeamLayer(spriteBatch, beamTexture, beam, scroll1, tint * (intensity * 0.70f));
            DrawHolyBeamLayer(spriteBatch, beamTexture, beam, scroll2, tint * (intensity * 0.52f));
        }

        private static void DrawHolyBeamLayer(SpriteBatch spriteBatch, Texture2D beamTexture, Rectangle dest, float scrollY, Color color)
        {
            if (dest.Width <= 0 || dest.Height <= 0)
                return;

            int texW = BeamTextureWidth;
            int texH = BeamTextureHeight;

            float scroll = scrollY % texH;
            if (scroll < 0f)
                scroll += texH;

            for (int slice = 0; slice < BeamSliceCount; slice++)
            {
                float t0 = slice / (float)BeamSliceCount;
                float t1 = (slice + 1) / (float)BeamSliceCount;
                float center = (t0 + t1) * 0.5f;

                float vertical = MathF.Pow(center, 1.55f);
                vertical *= SmoothStep(0.00f, 0.22f, center);
                if (vertical <= 0.0001f)
                    continue;

                int dstY0 = dest.Top + (int)MathF.Round(dest.Height * t0);
                int dstY1 = dest.Top + (int)MathF.Round(dest.Height * t1);
                int dstH = dstY1 - dstY0;
                if (dstH <= 0)
                    continue;

                float srcStart = scroll + t0 * texH;
                float srcEnd = scroll + t1 * texH;
                int srcY = PositiveMod((int)MathF.Floor(srcStart), texH);
                int srcH = (int)MathF.Ceiling(srcEnd - srcStart);
                if (srcH <= 0)
                    continue;

                Color sliceColor = color * vertical;

                if (srcY + srcH <= texH)
                {
                    Rectangle src = new Rectangle(0, srcY, texW, srcH);
                    Rectangle dst = new Rectangle(dest.Left, dstY0, dest.Width, dstH);
                    spriteBatch.Draw(beamTexture, dst, src, sliceColor);
                }
                else
                {
                    int firstH = texH - srcY;
                    int secondH = srcH - firstH;

                    int firstDstH = (int)MathF.Round(dstH * (firstH / (float)srcH));
                    if (firstH > 0 && firstDstH > 0)
                    {
                        Rectangle srcA = new Rectangle(0, srcY, texW, firstH);
                        Rectangle dstA = new Rectangle(dest.Left, dstY0, dest.Width, firstDstH);
                        spriteBatch.Draw(beamTexture, dstA, srcA, sliceColor);
                        dstY0 += firstDstH;
                        dstH -= firstDstH;
                    }

                    if (secondH > 0 && dstH > 0)
                    {
                        Rectangle srcB = new Rectangle(0, 0, texW, secondH);
                        Rectangle dstB = new Rectangle(dest.Left, dstY0, dest.Width, dstH);
                        spriteBatch.Draw(beamTexture, dstB, srcB, sliceColor);
                    }
                }
            }
        }

        private static Texture2D GetBeamTexture()
        {
            if (Main.dedServ)
                return TextureAssets.MagicPixel.Value;

            GraphicsDevice? gd = Main.instance?.GraphicsDevice ?? Main.graphics?.GraphicsDevice;
            if (gd == null)
                return TextureAssets.MagicPixel.Value;

            if (IsTextureUsable(_beamTexture, gd) && ReferenceEquals(_beamTextureDevice, gd))
                return _beamTexture!;

            Texture2D? oldTexture = _beamTexture;
            _beamTexture = null;
            _beamTextureDevice = null;
            DisposeTexture(oldTexture);

            Texture2D tex;
            try
            {
                tex = new Texture2D(gd, BeamTextureWidth, BeamTextureHeight, false, SurfaceFormat.Color);
            }
            catch
            {
                return TextureAssets.MagicPixel.Value;
            }

            Color[] data = new Color[BeamTextureWidth * BeamTextureHeight];

            float phaseA = 1.2345f;
            float phaseB = 4.321f;
            float phaseC = 2.71828f;

            for (int y = 0; y < BeamTextureHeight; y++)
            {
                float v = (y + 0.5f) / BeamTextureHeight;
                for (int x = 0; x < BeamTextureWidth; x++)
                {
                    float u = (x + 0.5f) / BeamTextureWidth;
                    float xc = (u - 0.5f) * 2f;

                    float ax = MathF.Abs(xc);
                    float edge = 1f - SmoothStep(0.30f, 1.0f, ax);
                    edge = MathF.Pow(MathHelper.Clamp(edge, 0f, 1f), 0.55f);

                    float n1 = MathF.Sin((u * 2.3f + v * 1.6f) * 6.28318f + phaseA);
                    float n2 = MathF.Sin((u * -1.7f + v * 2.2f) * 6.28318f + phaseB);
                    float n3 = MathF.Sin((u * 4.6f - v * 3.3f) * 6.28318f + phaseC);
                    float noise = 0.86f + 0.14f * ((n1 * 0.50f + n2 * 0.32f + n3 * 0.18f) * 0.5f + 0.5f);

                    float a = edge * noise;
                    a = MathHelper.Clamp(a, 0f, 1f);

                    byte alpha = (byte)(a * 255f);
                    data[y * BeamTextureWidth + x] = new Color(255, 255, 255, alpha);
                }
            }

            try
            {
                tex.SetData(data);
            }
            catch
            {
                DisposeTexture(tex);
                return TextureAssets.MagicPixel.Value;
            }

            _beamTexture = tex;
            _beamTextureDevice = gd;
            return tex;
        }

        private static bool IsTextureUsable(Texture2D? texture, GraphicsDevice device)
        {
            if (texture == null)
                return false;

            try
            {
                return !texture.IsDisposed && ReferenceEquals(texture.GraphicsDevice, device);
            }
            catch
            {
                return false;
            }
        }

        private static void DisposeTexture(Texture2D? texture)
        {
            if (texture == null)
                return;

            try
            {
                if (!texture.IsDisposed)
                    texture.Dispose();
            }
            catch
            {
            }
        }

        private static int PositiveMod(int value, int modulo)
        {
            int m = value % modulo;
            return m < 0 ? m + modulo : m;
        }

        private static float SmoothStep01(float t) => t * t * (3f - 2f * t);

        private static float SmoothStep(float edge0, float edge1, float x)
        {
            if (edge0 == edge1)
                return x < edge0 ? 0f : 1f;

            float t = MathHelper.Clamp((x - edge0) / (edge1 - edge0), 0f, 1f);
            return SmoothStep01(t);
        }
    }
}
