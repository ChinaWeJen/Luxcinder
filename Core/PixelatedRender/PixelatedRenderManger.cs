using Luxcinder.Assets.Register;
using Luxcinder.Common.Enums;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System.Collections.Generic;
using Terraria;
using Terraria.ModLoader;

namespace HJScarletRework.Core.PixelatedRender
{
    public class PixelatedRenderManager : ModSystem
    {
        public static bool BeginDrawProj = false;
        public static RenderTarget2D BeforePlayerTarget;
        public static RenderTarget2D BeforeDustTarget;
        public static RenderTarget2D BeforeProjTarget;
        public static List<IPixelatedRenderer> BeforePlayers = [];
        public static bool BeginDrawBeforePlayers = false;
        public static List<IPixelatedRenderer> BeforeDusts = [];
        public static bool BeginDrawBeforeDusts = false;
        public static List<IPixelatedRenderer> BeforeProjs = [];
        public static bool BeginDrawBeforeProjs = false;
        private static bool _disabledForWorld;
        private static bool _failureLogged;
        // public static Matrix PixelRenderMatrix;
        public override void Load()
        {
            if (Main.dedServ)
                return;
            On_Main.CheckMonoliths += PrepareRenderTarget;
        }

        public override void OnWorldLoad()
        {
            _disabledForWorld = false;
            _failureLogged = false;
            ResetFrameState();
        }

        public override void OnWorldUnload()
        {
            ResetFrameState();
        }
        public override void Unload()
        {
            if (Main.dedServ)
                return;
            On_Main.CheckMonoliths -= PrepareRenderTarget;

            ResetFrameState();
            _disabledForWorld = false;
            _failureLogged = false;

            RenderTarget2D beforePlayerTarget = BeforePlayerTarget;
            RenderTarget2D beforeDustTarget = BeforeDustTarget;
            RenderTarget2D beforeProjTarget = BeforeProjTarget;
            BeforePlayerTarget = null;
            BeforeDustTarget = null;
            BeforeProjTarget = null;

            try
            {
                Main.RunOnMainThread(() =>
                {
                    DisposeRenderTarget(beforePlayerTarget);
                    DisposeRenderTarget(beforeDustTarget);
                    DisposeRenderTarget(beforeProjTarget);
                }).GetAwaiter().GetResult();
            }
            catch
            {
                // Process shutdown can invalidate the graphics dispatcher before mod unload completes.
            }
        }
        public static void PrepareRenderTarget(On_Main.orig_CheckMonoliths orig)
        {
            if (Main.dedServ || Main.gameMenu)
            {
                orig();
                return;
            }
            orig();
            if (_disabledForWorld)
            {
                ResetFrameState();
                return;
            }

            // 收集所有接口的信息
            BeforePlayers.Clear();
            BeforeDusts.Clear();
            BeforeProjs.Clear();
            // 创建像素化矩阵，暂时用不到
            // float pixelScale = 2f;
            // Matrix shrinkMatrix = Matrix.CreateScale(1f / pixelScale, 1f / pixelScale, 1f);
            if (BeginDrawProj)
            {
                BeginDrawProj = false;
                BeginDrawBeforePlayers = false;
                BeginDrawBeforeDusts = false;
                BeginDrawBeforeProjs = false;
                EnsureRenderTargets();
                // 检查所有弹幕，如果弹幕继承了接口，那就会把这个添加到对应图层表单中
                foreach (Projectile projectile in Main.ActiveProjectiles)
                {
                    if (projectile.ModProjectile != null && projectile.ModProjectile is IPixelatedRenderer pRPlayer)
                    {
                        if (pRPlayer.LayerToRenderTo.HasFlag(DrawLayer.BeforePlayer))
                            BeforePlayers.Add(pRPlayer);
                        if (pRPlayer.LayerToRenderTo.HasFlag(DrawLayer.BeforeDusts))
                            BeforeDusts.Add(pRPlayer);
                        if (pRPlayer.LayerToRenderTo.HasFlag(DrawLayer.BeforeProjectiles))
                            BeforeProjs.Add(pRPlayer);
                    }
                }
                // 收集到绘制到玩家图层前的才绘制
                if (BeforePlayers.Count != 0)
                {
                    DrawToRenderTarget(BeforePlayerTarget, BeforePlayers);
                    BeginDrawBeforePlayers = true;// 打一个可以绘制出来玩家层的标记
                }
                // 收集到绘制到粒子图层前的才绘制
                if (BeforeDusts.Count != 0)
                {
                    DrawToRenderTarget(BeforeDustTarget, BeforeDusts);
                    BeginDrawBeforeDusts = true;// 打一个可以绘制出来粒子层的标记
                }
                if(BeforeProjs.Count != 0)
                {
                    DrawToRenderTarget(BeforeProjTarget, BeforeProjs);
                    BeginDrawBeforeProjs = true;// 打一个可以绘制出来弹幕层的标记

                }
                BeginDrawProj = false;
            }
        }
        public static void DrawToRenderTarget(RenderTarget2D renderTarget, List<IPixelatedRenderer> pixelPrimitives)
        {
            GraphicsDevice device = Main.graphics?.GraphicsDevice;
            if (_disabledForWorld || !IsRenderTargetUsable(renderTarget, device) || Main.spriteBatch == null || pixelPrimitives == null || pixelPrimitives.Count == 0)
                return;

            DeviceState previousState;
            try
            {
                previousState = DeviceState.Capture(device);
            }
            catch (System.Exception exception)
            {
                DisableForWorld(exception);
                return;
            }

            bool batchBegan = false;
            try
            {
                device.SetRenderTarget(renderTarget);
                device.Clear(Color.Transparent);
                Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState, DepthStencilState.None, Main.Rasterizer, null);
                batchBegan = true;
                foreach (IPixelatedRenderer pixelPrimitiveDrawer in pixelPrimitives)
                    pixelPrimitiveDrawer.RenderPixelated(Main.spriteBatch);
            }
            catch (System.Exception exception)
            {
                DisableForWorld(exception);
            }
            finally
            {
                if (batchBegan)
                {
                    try
                    {
                        Main.spriteBatch.End();
                    }
                    catch
                    {
                    }
                }

                RestoreDeviceState(device, previousState);
            }
        }
        public static void On_Main_DrawProjectiles(On_Main.orig_DrawProjectiles orig, Main self)
        {
            // 只有当前面标记启用时才会尝试画出
            if (BeginDrawBeforeProjs)
            {
                BeginDrawBeforeProjs = false;
                DrawPreparedTarget(BeforeProjTarget);
            }
            orig(self);
        }


        public static void DrawTarget_BeforePlayers(On_Main.orig_DrawPlayers_AfterProjectiles orig, Main self)
        {
            // 只有当前面标记启用时才会尝试画出
            if (BeginDrawBeforePlayers)
            {
                BeginDrawBeforePlayers = false;
                DrawPreparedTarget(BeforePlayerTarget);
            }
            orig(self);
        }
        public static void DrawTarget_BeforeDust(On_Main.orig_DrawDust orig, Main self)
        {            // 只有当前面标记启用时才会尝试画出
            if (BeginDrawBeforeDusts)
            {
                BeginDrawBeforeDusts = false;
                DrawPreparedTarget(BeforeDustTarget);
            }
            orig(self);
        }

        private static void DrawPreparedTarget(RenderTarget2D renderTarget)
        {
            GraphicsDevice device = Main.graphics?.GraphicsDevice;
            Effect effect = LuxShader.Pixelation;
            if (_disabledForWorld || !IsRenderTargetUsable(renderTarget, device) || effect == null || effect.IsDisposed || !ReferenceEquals(effect.GraphicsDevice, device) || Main.spriteBatch == null)
                return;

            DeviceState previousState;
            try
            {
                previousState = DeviceState.Capture(device);
            }
            catch (System.Exception exception)
            {
                DisableForWorld(exception);
                return;
            }

            bool batchBegan = false;
            try
            {
                Main.spriteBatch.Begin(
                    SpriteSortMode.Immediate,
                    BlendState.AlphaBlend,
                    Main.DefaultSamplerState,
                    DepthStencilState.None,
                    RasterizerState.CullCounterClockwise,
                    null,
                    Main.GameViewMatrix.TransformationMatrix);
                batchBegan = true;
                if (global::Luxcinder.Common.Graphics.Vfx.VfxMaterials.TryConfigurePixelation(effect,new Vector2(renderTarget.Width,renderTarget.Height)/2f))
                    effect.CurrentTechnique.Passes[0].Apply();
                Main.spriteBatch.Draw(renderTarget, Vector2.Zero, null, Color.White, 0f, Vector2.Zero, 1f, SpriteEffects.None, 0f);
            }
            catch (System.Exception exception)
            {
                DisableForWorld(exception);
            }
            finally
            {
                if (batchBegan)
                {
                    try
                    {
                        Main.spriteBatch.End();
                    }
                    catch
                    {
                    }
                }

                RestoreDeviceState(device, previousState);
            }
        }

        private static bool IsRenderTargetUsable(RenderTarget2D renderTarget, GraphicsDevice device)
        {
            if (renderTarget == null || device == null)
                return false;

            try
            {
                return !renderTarget.IsDisposed &&
                    ReferenceEquals(renderTarget.GraphicsDevice, device) &&
                    renderTarget.Width == Main.screenWidth &&
                    renderTarget.Height == Main.screenHeight;
            }
            catch
            {
                return false;
            }
        }

        private static void EnsureRenderTargets()
        {
            GraphicsDevice device = Main.graphics?.GraphicsDevice;
            if (device == null)
                return;

            EnsureRenderTarget(ref BeforePlayerTarget, device);
            EnsureRenderTarget(ref BeforeDustTarget, device);
            EnsureRenderTarget(ref BeforeProjTarget, device);
        }

        private static void EnsureRenderTarget(ref RenderTarget2D renderTarget, GraphicsDevice device)
        {
            if (IsRenderTargetUsable(renderTarget, device))
                return;

            RenderTarget2D oldTarget = renderTarget;
            renderTarget = null;
            DisposeRenderTarget(oldTarget);

            try
            {
                renderTarget = new RenderTarget2D(
                    device,
                    Math.Max(1, Main.screenWidth),
                    Math.Max(1, Main.screenHeight));
            }
            catch
            {
                renderTarget = null;
            }
        }

        private static void DisposeRenderTarget(RenderTarget2D renderTarget)
        {
            if (renderTarget == null)
                return;

            try
            {
                if (!renderTarget.IsDisposed)
                    renderTarget.Dispose();
            }
            catch
            {
            }
        }

        private static void ResetFrameState()
        {
            BeginDrawProj = false;
            BeginDrawBeforePlayers = false;
            BeginDrawBeforeDusts = false;
            BeginDrawBeforeProjs = false;
            BeforePlayers.Clear();
            BeforeDusts.Clear();
            BeforeProjs.Clear();
        }

        private static void DisableForWorld(System.Exception exception)
        {
            _disabledForWorld = true;
            ResetFrameState();
            if (_failureLogged)
                return;

            _failureLogged = true;
            try
            {
                ModContent.GetInstance<PixelatedRenderManager>().Mod.Logger.Warn(
                    $"Pixelated projectile rendering failed and was disabled for this world: {exception}");
            }
            catch
            {
            }
        }

        private static void RestoreDeviceState(GraphicsDevice device, DeviceState previousState)
        {
            try
            {
                previousState.Restore(device);
            }
            catch (System.Exception exception)
            {
                DisableForWorld(exception);
                try
                {
                    device.SetRenderTarget(null);
                }
                catch
                {
                }
            }
        }

        private readonly struct DeviceState
        {
            private readonly RenderTargetBinding[] _renderTargets;
            private readonly Viewport _viewport;
            private readonly BlendState _blendState;
            private readonly DepthStencilState _depthStencilState;
            private readonly RasterizerState _rasterizerState;
            private readonly Rectangle _scissorRectangle;
            private readonly SamplerState _sampler0;
            private readonly SamplerState _sampler1;
            private readonly Texture _texture0;
            private readonly Texture _texture1;

            private DeviceState(GraphicsDevice device)
            {
                _renderTargets = device.GetRenderTargets();
                _viewport = device.Viewport;
                _blendState = device.BlendState;
                _depthStencilState = device.DepthStencilState;
                _rasterizerState = device.RasterizerState;
                _scissorRectangle = device.ScissorRectangle;
                _sampler0 = device.SamplerStates[0];
                _sampler1 = device.SamplerStates[1];
                _texture0 = device.Textures[0];
                _texture1 = device.Textures[1];
            }

            public static DeviceState Capture(GraphicsDevice device) => new(device);

            public void Restore(GraphicsDevice device)
            {
                if (_renderTargets == null || _renderTargets.Length == 0)
                    device.SetRenderTarget(null);
                else
                    device.SetRenderTargets(_renderTargets);

                device.Viewport = _viewport;
                device.BlendState = _blendState;
                device.DepthStencilState = _depthStencilState;
                device.RasterizerState = _rasterizerState;
                device.ScissorRectangle = _scissorRectangle;
                device.SamplerStates[0] = _sampler0;
                device.SamplerStates[1] = _sampler1;
                device.Textures[0] = _texture0;
                device.Textures[1] = _texture1;
            }
        }
    }
}
