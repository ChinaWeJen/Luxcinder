#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Luxcinder.Common.Graphics.Vfx;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;

public sealed class PortalReboundVisualSystem : ModSystem
{
    private SpriteBatch? _batch;
    private Asset<Effect>? _effect;
    public override void PostDrawTiles()
    {
        if (Main.dedServ || Main.gameMenu) return;
        foreach (Player player in Main.ActivePlayers)
        {
            PortalReboundPlayer state = player.GetModPlayer<PortalReboundPlayer>();
            if (!state.Visible) continue;
            using var previousState = new VfxDeviceState(Main.graphics.GraphicsDevice, targets: false);
            _effect ??= ModContent.Request<Effect>("Luxcinder/Assets/Shaders/AncientPortalRebound", AssetRequestMode.ImmediateLoad);
            _batch ??= new SpriteBatch(Main.graphics.GraphicsDevice);
            float age = state.Holding ? -1f : state.ReleaseAge;
            DrawField("PortalReboundImpact", state.Contact, age, PortalReboundRules.Charge(state.Age));
            if (!state.Holding && age < 38f) DrawField("PortalReboundWake", player.Center, age, 0f);
        }
    }
    private void DrawField(string technique, Vector2 center, float age, float hold)
    {
        const int width = 640, height = 512;
        Vector2 origin = center - new Vector2(width, height) * .5f - Main.screenPosition;
        if (origin.X > Main.screenWidth + width || origin.X + width < -width ||
            origin.Y > Main.screenHeight + height || origin.Y + height < -height) return;
        Effect effect = _effect!.Value;
        effect.CurrentTechnique = effect.Techniques[technique];
        effect.Parameters["MatrixTransform"].SetValue(Matrix.CreateTranslation(origin.X, origin.Y, 0f) *
            Main.GameViewMatrix.TransformationMatrix *
            Matrix.CreateOrthographicOffCenter(0, Main.screenWidth, Main.screenHeight, 0, 0, 1));
        effect.Parameters["uSize"].SetValue(new Vector2(width, height));
        effect.Parameters["uAge"].SetValue(age);
        effect.Parameters["uHold"].SetValue(hold);
        effect.Parameters["uTime"].SetValue(Main.GlobalTimeWrappedHourly);
        _batch!.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, effect, Matrix.Identity);
        try { _batch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(0, 0, width, height), Color.White); }
        finally { _batch.End(); }
    }
    public override void ModifyScreenPosition()
    {
        if (Main.dedServ || Main.gameMenu) return;
        PortalReboundPlayer state = Main.LocalPlayer.GetModPlayer<PortalReboundPlayer>();
        if (!state.Active || state.Holding || state.ReleaseAge is < 0 or > 12) return;
        float strength = 3f * (1f - state.ReleaseAge / 12f);
        Main.screenPosition += new Vector2(MathF.Sin(state.ReleaseAge * 2.5f),
            MathF.Cos(state.ReleaseAge * 2.1f)) * strength;
    }
    public override void Unload()
    {
        SpriteBatch? batch = _batch; _batch = null; _effect = null;
        if (batch != null && !Main.dedServ) Main.QueueMainThreadAction(batch.Dispose);
    }
}
