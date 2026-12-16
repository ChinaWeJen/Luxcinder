using Luxcinder.Assets.Register;
using Luxcinder.Common.Graphics.Vfx;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.FleshSacrificeFang;

/// <summary>
/// 血匕处决特效（2026-12-12 DxP）：复用腐牙匕首处决闪现的「空间撕裂」
/// <c>RotfangBlink.fx</c>，把它画成两道交叉的 X 形血色裂口。
/// <para>ai[0] = 被处决敌人 whoAmI；ai[1] = X 的基础旋转角。</para>
/// </summary>
public sealed class WickedDaggerExecutionFx : ModProjectile
{
    private const int Life = 26;
    private const float BandLength = 190f;
    private const float BandHeight = 118f;
    private const float LengthPadding = 90f;

    private static Texture2D _whitePixel;

    public override string Texture => "Terraria/Images/Projectile_1";

    public override void SetDefaults()
    {
        Projectile.width = 8;
        Projectile.height = 8;
        Projectile.aiStyle = -1;
        Projectile.friendly = false;
        Projectile.hostile = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = Life;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage() => false;

    public override void Unload() => _whitePixel = null;

    public override void AI()
    {
        Projectile.velocity = Vector2.Zero;

        if (Projectile.localAI[0]++ == 0f)
            Mod.Logger.Info("[WickedDagger] 处决特效已生成");

        int index = (int)Projectile.ai[0];
        if (index >= 0 && index < Main.maxNPCs && Main.npc[index].active && Main.npc[index].life > 0)
            Projectile.Center = Main.npc[index].Center;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Effect effect = LuxShader.RotfangBlink;
        Texture2D noise = LuxNoiseTextures.Soft;
        if (effect is null || effect.IsDisposed || noise is null || noise.IsDisposed)
            return false;

        if (_whitePixel is null || _whitePixel.IsDisposed)
        {
            _whitePixel = new Texture2D(Main.instance.GraphicsDevice, 1, 1);
            _whitePixel.SetData(new[] { Color.White });
        }

        float progress = 1f - Projectile.timeLeft / (float)Life;
        float sizeX = BandLength + LengthPadding;
        float sizeY = BandHeight;

        GraphicsDevice device = Main.instance.GraphicsDevice;
        Vector2 drawPos = Projectile.Center - Main.screenPosition;
        Vector2 worldSize = new Vector2(sizeX, sizeY) * Main.GameViewMatrix.Zoom;
        Matrix view = Main.GameViewMatrix.TransformationMatrix;

        Matrix projection = Matrix.CreateOrthographicOffCenter(
            0f, device.Viewport.Width, device.Viewport.Height, 0f, 0f, 1f);

        // 血色：暗红 → 亮红
        Vector3 primary = new Color(110, 0, 8).ToVector3();
        Vector3 secondary = new Color(255, 60, 60).ToVector3();

        float baseAngle = Projectile.ai[1];

        SpriteBatch sb = Main.spriteBatch;
        sb.End();
        sb.Begin(SpriteSortMode.Immediate, BlendState.Additive, Main.DefaultSamplerState,
            DepthStencilState.None, RasterizerState.CullNone, null, view);

        // 两道裂口交叉成 X
        DrawTear(sb, device, effect, noise, drawPos, view * projection, worldSize,
            progress, baseAngle + MathHelper.PiOver4, primary, secondary);
        DrawTear(sb, device, effect, noise, drawPos, view * projection, worldSize,
            progress, baseAngle - MathHelper.PiOver4, primary, secondary);

        sb.End();
        sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
            DepthStencilState.None, RasterizerState.CullNone, null, view);

        return false;
    }

    private static void DrawTear(SpriteBatch sb, GraphicsDevice device, Effect effect, Texture2D noise,
        Vector2 drawPos, Matrix wvp, Vector2 worldSize, float progress, float rotation,
        Vector3 primary, Vector3 secondary)
    {
        if (!VfxMaterials.TryConfigureSpriteField(
                effect,
                new SpriteFieldMaterial(progress, worldSize, primary, secondary),
                wvp,
                Main.GlobalTimeWrappedHourly))
            return;

        effect.CurrentTechnique.Passes[0].Apply();
        device.Textures[1] = noise;
        device.SamplerStates[1] = SamplerState.LinearWrap;

        sb.Draw(_whitePixel, drawPos, null, Color.White * 1.1f, rotation, new Vector2(0.5f),
            new Vector2(worldSize.X, worldSize.Y), SpriteEffects.None, 0f);
    }
}
