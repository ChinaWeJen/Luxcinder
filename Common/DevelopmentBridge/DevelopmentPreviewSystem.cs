#if !LUXCINDER_PRODUCTION
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Common.Graphics.Vfx;
using Luxcinder.Functions.AuthoritySkill;

namespace Luxcinder.DevelopmentBridge;

internal sealed class DevelopmentPreviewSystem : ModSystem
{
    private static VfxHandle _handle;
    private static string _kind = "";
    private static Vector2 _position;
    private static int _clock;
    internal static string Kind => _kind;
    internal static string Start(string kind, Vector2 position)
    {
        if (kind is not ("impact" or "charge" or "rift" or "beam" or "barrier" or "sigil" or "particles"))
            throw new ArgumentException("未知特效预览。");
        Stop(); _kind = kind; _position = position; _clock = 0;
        return "固定位置循环预览：" + kind + "（无伤害）";
    }
    internal static void Restart() { _handle.Stop(0); _clock = 0; }
    internal static void Stop() { _handle.Stop(0); _handle = default; _kind = ""; _clock = 0; }
    public override void PostUpdateEverything()
    {
        if (_kind.Length == 0) return;
        if (Main.gameMenu || Main.netMode != NetmodeID.SinglePlayer || Main.LocalPlayer.dead) { Stop(); return; }
        var tune = AquariusTuning.Current;
        if (_clock++ % (int)tune.EffectIntervalTicks != 0) return;
        _handle.Stop(0);
        Color color = Main.hslToRgb(tune.EffectHue, .8f, .65f);
        if (_kind == "particles")
        {
            for (int i = 0; i < 24; i++)
            {
                Vector2 direction = new Vector2(1, 0).RotatedBy(MathHelper.TwoPi * i / 24);
                Dust dust = Dust.NewDustPerfect(_position, DustID.FireworkFountain_Blue, direction * 3 * tune.EffectScale,
                    0, color * tune.EffectIntensity, tune.EffectScale);
                dust.noGravity = true;
            }
            return;
        }
        VfxPreset preset = _kind switch {
            "charge" => VfxPresets.AetherCharge, "rift" => VfxPresets.SpatialRift,
            "beam" => VfxPresets.ArcBeam, "barrier" => VfxPresets.PrismaticBarrier,
            "sigil" => VfxPresets.ArcaneSigil, _ => VfxPresets.AbyssImpact };
        preset = preset with { Primary = color, Secondary = Color.Lerp(color, Color.White, .45f), DurationTicks = (int)tune.EffectDurationTicks };
        var options = new VfxOptions { Scale = tune.EffectScale, Intensity = tune.EffectIntensity };
        _handle = _kind == "beam" ? LuxVfx.EmitBeam(preset, _position - new Vector2(180, 0), _position - new Vector2(0, 60),
            _position + new Vector2(180, 0), options: options) : LuxVfx.Emit(preset, _position, options);
    }
    public override void OnWorldUnload() { Stop(); BuildingTestArea.Forget(); }
    public override void PostDrawTiles()
    {
        if (!BuildingTestArea.Active || Main.dedServ) return;
        Rectangle bounds = BuildingTestArea.Bounds;
        Rectangle r = new((int)(bounds.X * 16 - Main.screenPosition.X), (int)(bounds.Y * 16 - Main.screenPosition.Y), bounds.Width * 16, bounds.Height * 16);
        var batch = Main.spriteBatch;
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None,
            RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
        Color color = Color.Cyan * .65f;
        batch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(r.X, r.Y, r.Width, 2), color);
        batch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(r.X, r.Bottom - 2, r.Width, 2), color);
        batch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(r.X, r.Y, 2, r.Height), color);
        batch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(r.Right - 2, r.Y, 2, r.Height), color);
        batch.End();
    }
    public override void Unload() { Stop(); BuildingTestArea.Forget(); }
}
#endif
