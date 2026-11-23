#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;

// Called only before world drawing inside the compositor's captured device state.
internal sealed class PortalActivationRenderer : IDisposable
{
    internal const int PaddingX = 160, PaddingY = 96, Width = 518, Height = 474;
    private Asset<Effect>? _effect;
    private Asset<Texture2D>? _shell, _core, _pieces, _boundary, _surface, _architecture;
    private RenderTarget2D? _target;
    private RenderTarget2D? _stoneTarget;
    private Vector2 _stonePosition;
    private float _tick = -1f;

    internal void Compose(SpriteBatch batch, GraphicsDevice device, float tick, Vector2 stone, float? time = null,
        int collapseAge = -1)
    {
        _tick = -1f;
        _effect ??= ModContent.Request<Effect>("Luxcinder/Assets/Shaders/AncientPortalActivation", AssetRequestMode.ImmediateLoad);
        _shell ??= ModContent.Request<Texture2D>("Luxcinder/Content/Items/Mission/Zero/StrangeStone", AssetRequestMode.ImmediateLoad);
        _core ??= ModContent.Request<Texture2D>("Luxcinder/Content/Items/Mission/Zero/StrangeStone2", AssetRequestMode.ImmediateLoad);
        _pieces ??= ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/Procedural/PortalStoneShell", AssetRequestMode.ImmediateLoad);
        _boundary ??= ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/Procedural/PortalBoundaryField", AssetRequestMode.ImmediateLoad);
        _surface ??= ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/Procedural/PortalSurfaceField", AssetRequestMode.ImmediateLoad);
        _architecture ??= ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/Procedural/PortalArchitectureAlbedo", AssetRequestMode.ImmediateLoad);
        if (_target == null || _target.IsDisposed || !ReferenceEquals(_target.GraphicsDevice, device))
        {
            _target?.Dispose();
            _target = new RenderTarget2D(device, Width * 2, Height * 2, false,
                SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
        }
        if (_stoneTarget == null || _stoneTarget.IsDisposed || !ReferenceEquals(_stoneTarget.GraphicsDevice, device))
        {
            _stoneTarget?.Dispose();
            _stoneTarget = new RenderTarget2D(device, 448, 448, false,
                SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
        }
        _stonePosition=stone;
        device.SetRenderTarget(_target); device.Clear(Color.Transparent);
        Effect effect = _effect.Value;
        effect.Parameters["MatrixTransform"].SetValue(Matrix.CreateOrthographicOffCenter(0, Width, Height, 0, 0, 1));
        effect.Parameters["uTick"].SetValue(tick);
        float seconds = time ?? Math.Max(tick, 0f) / 60f;
        effect.Parameters["uTime"].SetValue(seconds);
        effect.Parameters["uEnergy"].SetValue(new Vector4(
            PortalActivationTimeline.ElectricalEnvelope(tick), PortalActivationTimeline.ElectricalPulse(seconds),
            tick < 0f ? 1f : PortalActivationTimeline.Conduction(tick), PortalActivationTimeline.IdleBlend(tick)));
        effect.Parameters["uField"].SetValue(PortalActivationTimeline.FieldEnvelope(tick));
        effect.Parameters["uAltar"].SetValue(new Vector2(PortalActivationTimeline.AltarX, PortalActivationTimeline.AltarY));
        effect.Parameters["uImpactOrigin"].SetValue(new Vector2(PortalActivationTimeline.CrossSourceX, PortalActivationTimeline.CrossSourceY));
        effect.Parameters["uStone"].SetValue(stone);
        effect.Parameters["uCollapse"].SetValue(new Vector4(collapseAge, PortalCollapseTimeline.Crack,
            PortalCollapseTimeline.Burst, PortalCollapseTimeline.RemainingPower(collapseAge)));
        effect.Parameters["uView"].SetValue(new Vector2(.88294759f, .46947156f));
        effect.Parameters["uLayout"].SetValue(new Vector4(198,282,PaddingX,PaddingY));
        effect.Parameters["uFieldSize"].SetValue(new Vector2(Width,Height));
        effect.Parameters["uStages"].SetValue(new Vector4(PortalActivationTimeline.ShellStart,PortalActivationTimeline.ShellEnd,
            PortalActivationTimeline.Emergence,PortalActivationTimeline.ConductionStart));
        effect.Parameters["uTiming"].SetValue(new Vector4(PortalActivationTimeline.ConductionEnd,PortalActivationTimeline.Duration,
            PortalActivationTimeline.CrackStart,PortalActivationTimeline.LiftEnd));
        device.Textures[1]=_shell.Value;device.Textures[2]=_core.Value;device.Textures[3]=_pieces.Value;
        device.Textures[4]=_boundary.Value;device.Textures[5]=_surface.Value;device.Textures[6]=_architecture.Value;
        for(int i=1;i<=6;i++)device.SamplerStates[i]=i<=3?SamplerState.PointClamp:SamplerState.LinearClamp;
        effect.CurrentTechnique=effect.Techniques["PortalFrameWake"];
        batch.Begin(SpriteSortMode.Deferred,BlendState.AlphaBlend,SamplerState.LinearClamp,
            DepthStencilState.None,RasterizerState.CullNone,effect,Matrix.Identity);
        try { batch.Draw(TextureAssets.MagicPixel.Value,new Rectangle(0,0,Width,Height),Color.White); }
        finally { batch.End(); }
        // Follow the stone with a compact target so a player standing far to
        // either side still sees the complete lift and flight into the aperture.
        device.SetRenderTarget(_stoneTarget);device.Clear(Color.Transparent);
        effect.CurrentTechnique=effect.Techniques["PortalMetamorphosis"];
        effect.Parameters["MatrixTransform"].SetValue(Matrix.CreateOrthographicOffCenter(0,224,224,0,0,1));
        effect.Parameters["uStone"].SetValue(Vector2.Zero);
        effect.Parameters["uLayout"].SetValue(new Vector4(198,282,112,112));
        batch.Begin(SpriteSortMode.Deferred,BlendState.AlphaBlend,SamplerState.LinearClamp,
            DepthStencilState.None,RasterizerState.CullNone,effect,Matrix.Identity);
        try { batch.Draw(TextureAssets.MagicPixel.Value,new Rectangle(0,0,224,224),Color.White); }
        finally { batch.End(); }
        _tick=tick;
    }

    internal void Draw(SpriteBatch batch, Rectangle aperture, float tick)
    {
        if(_tick!=tick||_target is not {IsDisposed:false})return;
        batch.Draw(_target,new Rectangle(aperture.X-PaddingX,aperture.Y-PaddingY,Width,Height),Color.White);
        if(_stoneTarget is {IsDisposed:false})
            batch.Draw(_stoneTarget,new Rectangle(aperture.X+(int)_stonePosition.X-112,
                aperture.Y+(int)_stonePosition.Y-112,224,224),Color.White);
    }
    public void Dispose() { _target?.Dispose();_stoneTarget?.Dispose();_target=null;_stoneTarget=null;_tick=-1f; }
}
