using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Graphics.Effects;
using Terraria.Graphics.Shaders;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.FangCrimson.Fear;

[Autoload(Side = ModSide.Client)]
public sealed class FangFearFog : ModSystem
{
    private const string Key = "Luxcinder:FangFearFog";
    private Filter filter;
    private float? frontY;

    public override void Load()
    {
        var effect = ModContent.Request<Effect>("Luxcinder/Assets/Shaders/FangFearFog", AssetRequestMode.ImmediateLoad);
        filter = new Filter(new FogShader(effect, this), EffectPriority.High);
        Filters.Scene[Key] = filter;
    }

    public override void OnWorldUnload() => Clear();

    public override void PostUpdateEverything()
    {
        if (!FangFearSystem.Active || Main.gameMenu)
        {
            Clear();
            return;
        }
        if (FangFearSystem.Boss is NPC boss)
            frontY = boss.Center.Y + FangFearSystem.ShiftPixels - 82;
        if (frontY.HasValue && !filter.IsActive())
            Filters.Scene.Activate(Key);
    }

    private void Clear()
    {
        frontY = null;
        if (filter?.IsActive() == true) Filters.Scene.Deactivate(Key);
    }

    private sealed class FogShader(Asset<Effect> effect, FangFearFog system) : ScreenShaderData(effect, "FangFearFogPass")
    {
        public override void Apply()
        {
            Matrix view = Main.GameViewMatrix.TransformationMatrix;
            float fogY = (system.frontY ?? 0) - FangFearSystem.ShiftPixels;
            Vector2 front = Vector2.Transform(new Vector2(FangPursuitRules.Axis, fogY) - Main.screenPosition, view);
            Vector2 eye = Vector2.Transform(Main.LocalPlayer.Center - Main.screenPosition, view);
            Shader.Parameters["uFogFrame"].SetValue(new Vector4(front.X, front.Y, view.M11, view.M22));
            Shader.Parameters["uEye"].SetValue(eye);
            Shader.Parameters["uFlowTime"].SetValue(FangFearSystem.Clock / 60f);
            base.Apply();
        }
    }
}
