using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;
using Luxcinder.Assets.Register;
using Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

namespace Luxcinder.Common.Systems;

public class NightmarePoisonGasSystem : ModSystem
{
    private static float _gasFade;
    private static int _hurtTimer;
    private static Texture2D _whitePixel;
    private static Texture2D _softNoise;

    public override void PostUpdateWorld()
    {
        bool debugForce = Main.keyState.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.OemTilde);
        bool want = debugForce || IsBossInPhaseTwo();

        if (want)
            _gasFade = MathHelper.Clamp(_gasFade + 0.00334f, 0f, 1f);
        else
            _gasFade = MathHelper.Clamp(_gasFade - 0.00334f, 0f, 1f);

        if (!Main.dedServ && _gasFade > 0.02f)
        {
            Rectangle lightRect = GetGasWorldRect();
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

        if (_gasFade >= 0.5f)
        {
            if (++_hurtTimer >= 30)
            {
                _hurtTimer = 0;
                Rectangle gasWorld = GetGasWorldRect();
                if (!gasWorld.IsEmpty)
                {
                    foreach (Player p in Main.player)
                    {
                        if (!p.active || p.dead || p.ghost) continue;
                        if (gasWorld.Intersects(p.Hitbox))
                        {
                            p.Hurt(PlayerDeathReason.ByCustomReason($"{p.name} was suffocated by nightmare poison gas."), 4, 0);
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
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int idx = layers.FindIndex(l => l.Name == "Vanilla: Cursor");
        if (idx < 0) idx = layers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
        if (idx < 0) idx = layers.Count - 1;
        layers.Insert(idx, new LegacyGameInterfaceLayer("Luxcinder: PoisonGas", delegate
        {
            DrawGas();
            return true;
        }, InterfaceScaleType.Game));
    }

    private void DrawGas()
    {
        if (Main.dedServ || Main.instance?.GraphicsDevice == null) return;
        if (_gasFade <= 0.01f) return;

        Rectangle gasWorld = GetGasWorldRect();
        if (gasWorld.IsEmpty) return;

        float pulse = 0.90f + 0.05f * MathF.Sin(Main.GlobalTimeWrappedHourly * 0.6f);
        float opacity = MathHelper.Clamp(pulse * MathHelper.Clamp(_gasFade * 1.5f, 0f, 1f), 0f, 1f);
        if (_gasFade > 0.01f && opacity < 0.65f) opacity = 0.65f;

        SpriteBatch sb = Main.spriteBatch;
        try { sb.End(); } catch { }
        bool began = false;
        Vector2 worldCenter = new Vector2(gasWorld.Center.X, gasWorld.Center.Y);
        Vector2 basePos = worldCenter - Main.screenPosition;

        if (_whitePixel == null || _whitePixel.IsDisposed)
        {
            _whitePixel = new Texture2D(Main.instance.GraphicsDevice, 1, 1);
            _whitePixel.SetData(new[] { Color.White });
        }
        try
        {
            sb.Begin(SpriteSortMode.Immediate, BlendState.Additive, SamplerState.LinearWrap, DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
            began = true;

            Effect gasFx = LuxShader.NightmarePoisonGas;
            if (gasFx != null && !gasFx.IsDisposed)
            {
                Matrix view = Main.GameViewMatrix.TransformationMatrix;
                Matrix projection = Matrix.CreateOrthographicOffCenter(
                    0f,
                    Main.instance.GraphicsDevice.Viewport.Width,
                    Main.instance.GraphicsDevice.Viewport.Height,
                    0f,
                    0f,
                    1f);
                gasFx.Parameters["MatrixTransform"]?.SetValue(view * projection);
                float timeVal = Main.GameUpdateCount / 60f;
                gasFx.Parameters["uTime"].SetValue(timeVal);
                if (Main.GameUpdateCount % 300 == 0)
                    Mod.Logger.Info($"[GasDraw] uTime={timeVal:F2} opacity={opacity:F2} world=({gasWorld.X},{gasWorld.Y},{gasWorld.Width}x{gasWorld.Height})");
                gasFx.Parameters["uOpacity"].SetValue(MathHelper.Clamp(opacity, 0f, 1f));
                gasFx.CurrentTechnique.Passes[0].Apply();

                Texture2D shaderTex = ProceduralNoises.SoftGasStrip;
                if (shaderTex == null || shaderTex.IsDisposed)
                {
                    if (_softNoise == null || _softNoise.IsDisposed)
                        _softNoise = ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/SoftNoise", AssetRequestMode.ImmediateLoad).Value;
                    shaderTex = _softNoise;
                }
                Vector2 shaderScale = new Vector2(gasWorld.Width / (float)shaderTex.Width, gasWorld.Height / (float)shaderTex.Height);
                Main.EntitySpriteDraw(shaderTex, basePos, null, Color.White, 0f, shaderTex.Size() * 0.5f, shaderScale, SpriteEffects.None);
            }
        }
        catch (System.Exception ex)
        {
            Mod.Logger.Error($"[GasDraw] ex={ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");
        }
        try { if (began) sb.End(); } catch { }
        try { sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState, DepthStencilState.None, RasterizerState.CullCounterClockwise, null, Main.GameViewMatrix.TransformationMatrix); } catch { }
    }

    private static bool IsBossInPhaseTwo()
    {
        int bossType = ModContent.NPCType<NightmaresNucleus>();
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (n.active && n.type == bossType && n.ModNPC is NightmaresNucleus nn && nn.IsEyeAwake)
                return true;
        }
        return false;
    }

    private static Rectangle GetGasWorldRect()
    {
        Rectangle b = NightmarePlaceCorruptionGen.BuildingBounds;
        if (b.IsEmpty)
            return Rectangle.Empty;
        int gasH = 10;
        int y2 = b.Y + b.Height - gasH;
        if (y2 < b.Y) y2 = b.Y;
        Rectangle tileRect = new Rectangle(b.X, y2, b.Width, gasH);
        return new Rectangle(tileRect.X * 16, tileRect.Y * 16, tileRect.Width * 16, tileRect.Height * 16);
    }
}
