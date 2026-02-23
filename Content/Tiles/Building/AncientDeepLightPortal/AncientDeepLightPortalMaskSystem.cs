#nullable enable
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Luxcinder;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;

internal sealed class AncientDeepLightPortalMaskSystem : ModSystem
{
    private SpriteBatch? _maskBatch;

    public override void Unload()
    {
        _maskBatch = null;
    }

    public override void PostDrawTiles()
    {
        if (Main.dedServ || Main.gameMenu)
            return;

        if (_maskBatch == null || _maskBatch.GraphicsDevice != Main.graphics.GraphicsDevice)
        {
            _maskBatch?.Dispose();
            _maskBatch = new SpriteBatch(Main.graphics.GraphicsDevice);
        }

        var device = Main.graphics.GraphicsDevice;
        if (device == null)
            return;

        if (!TryResolveTopLeft(out Point topLeft))
            return;

        bool usePortal2 = LuxcinderWorld.ancientDeepLightPortalActivated;
        if (!usePortal2 && !AncientDeepLightPortalActivationSystem.IsAnimating(topLeft))
            return;

        DeviceState prevState = CaptureDeviceState(device);
        DrawPortalAndMask(_maskBatch, topLeft);
        RestoreDeviceState(device, prevState);
    }

    private static bool TryResolveTopLeft(out Point topLeft)
    {
        topLeft = default;

        if (LuxcinderWorld.TryGetAncientDeepLightPortalTopLeft(out int cachedX, out int cachedY))
        {
            Point cached = new Point(cachedX, cachedY);
            if (IsValidTopLeft(cached))
            {
                topLeft = cached;
                return true;
            }
        }

        if (TryFindTopLeftInScreen(out Point scanned))
        {
            LuxcinderWorld.ancientDeepLightPortalHasTopLeft = true;
            LuxcinderWorld.ancientDeepLightPortalTopLeftX = scanned.X;
            LuxcinderWorld.ancientDeepLightPortalTopLeftY = scanned.Y;
            topLeft = scanned;
            return true;
        }

        return false;
    }

    private static bool IsValidTopLeft(Point topLeft)
    {
        int topLeftX = topLeft.X;
        int topLeftY = topLeft.Y;
        if (topLeftX < 0 || topLeftX >= Main.maxTilesX || topLeftY < 0 || topLeftY >= Main.maxTilesY)
            return false;

        Tile t = Main.tile[topLeftX, topLeftY];
        if (t == null || !t.HasTile || t.TileType != ModContent.TileType<AncientDeepLightPortal>())
            return false;

        return true;
    }

    private static bool TryFindTopLeftInScreen(out Point topLeft)
    {
        topLeft = default;
        int tileType = ModContent.TileType<AncientDeepLightPortal>();
        if (tileType <= 0)
            return false;

        int startX = Utils.Clamp((int)(Main.screenPosition.X / 16f) - 2, 0, Main.maxTilesX - 1);
        int endX = Utils.Clamp((int)((Main.screenPosition.X + Main.screenWidth) / 16f) + 2, 0, Main.maxTilesX - 1);
        int startY = Utils.Clamp((int)(Main.screenPosition.Y / 16f) - 2, 0, Main.maxTilesY - 1);
        int endY = Utils.Clamp((int)((Main.screenPosition.Y + Main.screenHeight) / 16f) + 2, 0, Main.maxTilesY - 1);

        for (int x = startX; x <= endX; x++)
        {
            for (int y = startY; y <= endY; y++)
            {
                Tile t = Main.tile[x, y];
                if (t == null || !t.HasTile || t.TileType != tileType)
                    continue;

                if (AncientDeepLightPortalShared.TryGetTopLeft(x, y, tileType, out topLeft))
                    return true;
            }
        }

        return false;
    }

    private static void DrawPortalAndMask(SpriteBatch spriteBatch, Point topLeft)
    {
        var device = Main.graphics.GraphicsDevice;
        if (device == null)
            return;

        int topLeftX = topLeft.X;
        int topLeftY = topLeft.Y;
        int portalType = ModContent.TileType<AncientDeepLightPortal>();

        bool usePortal2 = global::Luxcinder.LuxcinderWorld.ancientDeepLightPortalActivated;
        int frameOffsetX = 0;
        int frameOffsetY = 0;
        Texture2D portalTexture;
        bool useActivationAnim = AncientDeepLightPortalActivationSystem.TryGetAnimationFrame(topLeft, out portalTexture, out frameOffsetX, out frameOffsetY);

        if (useActivationAnim)
        {
            if (portalTexture == null)
            {
                useActivationAnim = false;
                frameOffsetX = 0;
                frameOffsetY = 0;
                string texPath = usePortal2 ? AncientDeepLightPortal.Portal2TexturePath : AncientDeepLightPortal.PortalTexturePath;
                portalTexture = ModContent.Request<Texture2D>(texPath).Value;
            }
        }
        else
        {
            string texPath = usePortal2 ? AncientDeepLightPortal.Portal2TexturePath : AncientDeepLightPortal.PortalTexturePath;
            portalTexture = ModContent.Request<Texture2D>(texPath).Value;
        }

        if (usePortal2 && !useActivationAnim && global::Luxcinder.Luxcinder.AncientPortalShader != null)
        {
            spriteBatch.Begin(
                SpriteSortMode.Immediate,
                BlendState.AlphaBlend,
                Main.DefaultSamplerState,
                DepthStencilState.None,
                RasterizerState.CullNone,
                global::Luxcinder.Luxcinder.AncientPortalShader,
                Main.GameViewMatrix.TransformationMatrix);

            Texture? prevTexture1 = device.Textures[1];
            SamplerState prevSampler1 = device.SamplerStates[1];

            Texture2D maskTexture = ModContent.Request<Texture2D>(AncientDeepLightPortalShared.SpaceMaskTexturePath).Value;
            Texture2D spaceTexture = ModContent.Request<Texture2D>(AncientDeepLightPortalShared.SpaceTexturePath).Value;

            int widthPixels = AncientDeepLightPortalShared.Width * 16;
            int heightPixels = AncientDeepLightPortalShared.Height * 16;
            Rectangle dest = new Rectangle(topLeftX * 16, topLeftY * 16, widthPixels, heightPixels);

            device.Textures[1] = spaceTexture;
            device.SamplerStates[1] = SamplerState.LinearWrap;
            spriteBatch.Draw(maskTexture, dest, Color.White);

            spriteBatch.End();

            device.Textures[1] = prevTexture1;
            device.SamplerStates[1] = prevSampler1;
        }

        spriteBatch.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            Main.DefaultSamplerState,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            Main.GameViewMatrix.TransformationMatrix);

        AncientDeepLightPortalShared.DrawStructure(
            topLeftX,
            topLeftY,
            portalType,
            portalTexture,
            spriteBatch,
            worldSpace: true,
            frameOffsetX,
            frameOffsetY);

        spriteBatch.End();
    }

    private readonly struct DeviceState
    {
        public readonly BlendState BlendState;
        public readonly SamplerState Sampler0;
        public readonly SamplerState Sampler1;
        public readonly DepthStencilState DepthStencilState;
        public readonly RasterizerState RasterizerState;
        public readonly Rectangle ScissorRectangle;
        public readonly Viewport Viewport;
        public readonly Texture? Texture0;
        public readonly Texture? Texture1;

        public DeviceState(
            BlendState blendState,
            SamplerState sampler0,
            SamplerState sampler1,
            DepthStencilState depthStencilState,
            RasterizerState rasterizerState,
            Rectangle scissorRectangle,
            Viewport viewport,
            Texture? texture0,
            Texture? texture1)
        {
            BlendState = blendState;
            Sampler0 = sampler0;
            Sampler1 = sampler1;
            DepthStencilState = depthStencilState;
            RasterizerState = rasterizerState;
            ScissorRectangle = scissorRectangle;
            Viewport = viewport;
            Texture0 = texture0;
            Texture1 = texture1;
        }
    }

    private static DeviceState CaptureDeviceState(GraphicsDevice device)
    {
        return new DeviceState(
            device.BlendState,
            device.SamplerStates[0],
            device.SamplerStates[1],
            device.DepthStencilState,
            device.RasterizerState,
            device.ScissorRectangle,
            device.Viewport,
            device.Textures[0],
            device.Textures[1]);
    }

    private static void RestoreDeviceState(GraphicsDevice device, DeviceState state)
    {
        device.BlendState = state.BlendState;
        device.SamplerStates[0] = state.Sampler0;
        device.SamplerStates[1] = state.Sampler1;
        device.DepthStencilState = state.DepthStencilState;
        device.RasterizerState = state.RasterizerState;
        device.ScissorRectangle = state.ScissorRectangle;
        device.Viewport = state.Viewport;
        device.Textures[0] = state.Texture0;
        device.Textures[1] = state.Texture1;
    }
}
