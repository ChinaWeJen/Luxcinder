using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;
using Luxcinder.Assets.Register;
using Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

namespace Luxcinder.Common.Systems;

public class NightmarePoisonGasSystem : ModSystem
{
    private const int BuildingRadiusTiles = 70;
    private const float BreathCycleSeconds = 16f;

    private static float _gasFade;
    internal static float VisualOpacity => _gasFade;
    private static int _hurtTimer;
    private static Texture2D _softNoise;
    private static float _shaderFlowTime;
    private static int _shaderFlowRampTicks;
    private static bool _shaderWasAwake;
    private static float _shaderFade;

    public override void ClearWorld()
    {
        _gasFade = 0f;
        _hurtTimer = 0;
        _shaderFlowTime = 0f;
        _shaderFlowRampTicks = 0;
        _shaderWasAwake = false;
        _shaderFade = 0f;
    }

    public override void PostUpdateWorld()
    {
        bool debugForce = Main.keyState.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.OemTilde);
        bool want = debugForce || IsPlayerNearBuilding();

        if (want)
            _gasFade = MathHelper.Clamp(_gasFade + 0.00334f, 0f, 1f);
        else
            _gasFade = MathHelper.Clamp(_gasFade - 0.00334f, 0f, 1f);

        if (!Main.dedServ && !NightmarePlaceCorruptionGen.HasNebulaArena && _gasFade > 0.02f)
        {
            Rectangle lightRect = GetGasWorldRect(visual: true);
            if (!lightRect.IsEmpty)
            {
                Vector3 light = new Color(110, 70, 220).ToVector3() * 0.85f * _gasFade;
                for (int xi = 0; xi < 5; xi++)
                {
                    for (int yi = 0; yi < 2; yi++)
                    {
                        Vector2 p = new Vector2(
                            MathHelper.Lerp(lightRect.Left, lightRect.Right, (xi + 0.5f) / 5f),
                            MathHelper.Lerp(lightRect.Top + lightRect.Height * 0.15f, lightRect.Bottom - lightRect.Height * 0.15f, (yi + 0.5f) / 2f));
                        Lighting.AddLight(p, light);
                    }
                }
            }
        }

        if (Main.netMode != NetmodeID.MultiplayerClient && _gasFade >= 0.5f && IsNucleusEyeAwake())
        {
            if (++_hurtTimer >= 30)
            {
                _hurtTimer = 0;
                Rectangle gasWorld = GetGasWorldRect();
                if (!gasWorld.IsEmpty)
                {
                    foreach (Player p in Main.player)
                    {
                        if (!p.active || p.dead || p.ghost)
                            continue;
                        if (gasWorld.Intersects(p.Hitbox))
                        {
                            p.Hurt(PlayerDeathReason.ByCustomReason(NetworkText.FromKey(
                                "Mods.Luxcinder.NightmaresNucleus.PoisonGasDeath", p.name)), 4, 0);
                            p.AddBuff(BuffID.Poisoned, 180);
                        }
                    }
                }
            }
        }
        else
        {
            _hurtTimer = 0;
        }

        UpdateShaderFlowRamp();
    }

    private static void UpdateShaderFlowRamp()
    {
        bool eyeAwake = IsNucleusEyeAwake();
        if (eyeAwake)
        {
            if (!_shaderWasAwake)
                _shaderFlowRampTicks = 0;

            _shaderWasAwake = true;
            _shaderFlowRampTicks++;
            float ramp = MathHelper.SmoothStep(0f, 1f, _shaderFlowRampTicks / (600f));
            _shaderFlowTime += ramp / 60f;

            if (_shaderFade < 1f)
                _shaderFade = MathHelper.Clamp(_shaderFade + 0.008f, 0f, 1f);
        }
        else
        {
            _shaderWasAwake = false;
            if (_shaderFade > 0f)
                _shaderFade = MathHelper.Clamp(_shaderFade - 0.008f, 0f, 1f);
        }
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int idx = layers.FindIndex(l => l.Name == "Vanilla: Cursor");
        if (idx < 0)
            idx = layers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
        if (idx < 0)
            idx = layers.Count - 1;
        layers.Insert(idx, new LegacyGameInterfaceLayer("Luxcinder: PoisonGas", delegate
        {
            DrawGas();
            return true;
        }, InterfaceScaleType.Game));
    }

    private void DrawGas()
    {
        DrawHazardBoundary();

        // V3 mist is composed with the wall under native lighting, before platforms.
        if (NightmarePlaceCorruptionGen.HasNebulaArena || Main.dedServ || Main.instance?.GraphicsDevice == null)
            return;
        if (_gasFade <= 0.01f)
            return;

        Rectangle gasWorld = GetGasWorldRect(visual: true);
        if (gasWorld.IsEmpty)
            return;

        float breath = 0.5f - 0.5f * MathF.Cos(Main.GlobalTimeWrappedHourly / BreathCycleSeconds * MathHelper.TwoPi);
        float opacity = MathHelper.Clamp(_gasFade * 1.5f, 0f, 1f);

        SpriteBatch sb = Main.spriteBatch;
        try
        { sb.End(); }
        catch { }
        bool began = false;
        Vector2 worldCenter = new Vector2(gasWorld.Center.X, gasWorld.Center.Y);
        Vector2 basePos = worldCenter - Main.screenPosition;

        Texture2D shaderTex = ProceduralNoises.SoftGasStrip;
        if (shaderTex == null || shaderTex.IsDisposed)
        {
            if (_softNoise == null || _softNoise.IsDisposed)
                _softNoise = ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/SoftNoise", AssetRequestMode.ImmediateLoad).Value;
            shaderTex = _softNoise;
        }
        Vector2 shaderScale = new Vector2(gasWorld.Width / (float)shaderTex.Width, gasWorld.Height / (float)shaderTex.Height);

        try
        {

            sb.Begin(SpriteSortMode.Deferred, BlendState.Additive, SamplerState.LinearClamp, DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
            began = true;
            Main.EntitySpriteDraw(shaderTex, basePos, null, new Color(110, 70, 220) * opacity, 0f, shaderTex.Size() * 0.5f, shaderScale, SpriteEffects.None);
            sb.End();
            began = false;

            Effect gasFx = LuxShader.NightmarePoisonGas;
            if (_shaderFade > 0.01f && gasFx != null && !gasFx.IsDisposed)
            {
                sb.Begin(SpriteSortMode.Immediate, BlendState.Additive, SamplerState.LinearWrap, DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
                began = true;

                Matrix view = Main.GameViewMatrix.TransformationMatrix;
                Matrix projection = Matrix.CreateOrthographicOffCenter(
                    0f,
                    Main.instance.GraphicsDevice.Viewport.Width,
                    Main.instance.GraphicsDevice.Viewport.Height,
                    0f,
                    0f,
                    1f);
                float timeVal = _shaderFlowTime;
                float shaderOpacity = MathHelper.Clamp(_shaderFade * breath * MathHelper.Clamp(_gasFade * 1.5f, 0f, 1f), 0f, 1f);
                if (global::Luxcinder.Common.Graphics.Vfx.VfxMaterials.TryConfigureGas(gasFx, view * projection, timeVal, shaderOpacity))
                {
                    gasFx.CurrentTechnique.Passes[0].Apply();
                    Main.EntitySpriteDraw(shaderTex, basePos, null, Color.White, 0f, shaderTex.Size() * 0.5f, shaderScale, SpriteEffects.None);
                }
            }
        }
        catch (System.Exception ex)
        {
            Mod.Logger.Error($"[GasDraw] ex={ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");
        }
        try
        { if (began) sb.End(); }
        catch { }
        try
        { sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState, DepthStencilState.None, RasterizerState.CullCounterClockwise, null, Main.GameViewMatrix.TransformationMatrix); }
        catch { }
    }

    private static void DrawHazardBoundary()
    {
        if (Main.dedServ || !NightmarePlaceCorruptionGen.HasNebulaArena || _gasFade < 0.5f || !IsNucleusEyeAwake())
            return;

        Rectangle band = GetGasWorldRect();
        Rectangle viewport = new((int)Main.screenPosition.X, (int)Main.screenPosition.Y, Main.screenWidth, Main.screenHeight);
        if (band.IsEmpty || !viewport.Intersects(band) || band.Top < viewport.Top)
            return;

        int left = Math.Max(band.Left, viewport.Left - 64);
        int right = Math.Min(band.Right, viewport.Right + 64);
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Color shade = new Color(81, 42, 76) * 0.45f;
        Color dash = new Color(221, 131, 100) * 0.58f;
        Vector2 start = new Vector2(left, band.Top) - Main.screenPosition;
        Main.spriteBatch.Draw(pixel, start, new Rectangle(0, 0, 1, 1), shade, 0f, Vector2.Zero, new Vector2(right - left, 3f), SpriteEffects.None, 0f);
        for (int x = left - (left - band.Left) % 24; x < right; x += 24)
        {
            Vector2 position = new Vector2(x, band.Top + 1) - Main.screenPosition;
            Main.spriteBatch.Draw(pixel, position, new Rectangle(0, 0, 1, 1), dash, 0f, Vector2.Zero,
                new Vector2(Math.Min(10, right - x), 2f), SpriteEffects.None, 0f);
        }
    }

    private static bool IsNucleusEyeAwake()
    {
        int type = ModContent.NPCType<NightmaresNucleus>();
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!n.active || n.type != type || n.ModNPC is not NightmaresNucleus nucleus || !nucleus.IsEncounterHazardActive)
                continue;
            Rectangle chamber = NightmarePlaceCorruptionGen.BuildingBounds;
            if (!NightmarePlaceCorruptionGen.HasNewArena ||
                chamber.Contains((int)(n.Center.X / 16f), (int)(n.Center.Y / 16f)))
                return true;
        }
        return false;
    }

    private static bool IsPlayerNearBuilding()
    {
        if (NightmarePlaceCorruptionGen.BuildingCenter == Point.Zero || NightmarePlaceCorruptionGen.BuildingBounds == Rectangle.Empty)
            return false;

        Vector2 center = new Vector2(
            NightmarePlaceCorruptionGen.BuildingCenter.X * 16f + 8f,
            NightmarePlaceCorruptionGen.BuildingCenter.Y * 16f + 8f);
        float radiusPx = BuildingRadiusTiles * 16f;
        float radiusSq = radiusPx * radiusPx;

        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            if (p == null || !p.active || p.dead || p.ghost)
                continue;
            if (NightmarePlaceCorruptionGen.HasNewArena)
            {
                if (NightmarePlaceCorruptionGen.IsPlayerInChamber(p, 16))
                    return true;
                continue;
            }
            if (Vector2.DistanceSquared(p.Center, center) <= radiusSq)
                return true;
        }
        return false;
    }

    private static Rectangle GetGasWorldRect(bool visual = false)
    {
        Rectangle b = NightmarePlaceCorruptionGen.BuildingBounds;
        if (b.IsEmpty)
            return Rectangle.Empty;
        // Upper wisps are visual only; the authoritative damage band remains the lowest ten tiles.
        int gasH = visual && NightmarePlaceCorruptionGen.HasNebulaArena ? 20 : 10;
        int y2 = b.Y + b.Height - gasH;
        if (y2 < b.Y)
            y2 = b.Y;
        Rectangle tileRect = new Rectangle(b.X, y2, b.Width, gasH);
        return new Rectangle(tileRect.X * 16, tileRect.Y * 16, tileRect.Width * 16, tileRect.Height * 16);
    }
}
