using Luxcinder.Assets.Register;
using Luxcinder.Core.Primitives.Trail;
using Luxcinder.Functions.Utilies;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using System.Collections.Generic;
using Terraria;

namespace Luxcinder.Content.Projectiles.Malice
{
    public static class MaliceTrailHelper
    {
        public static void DrawTrails(Projectile proj, Asset<Texture2D> useTex, Color drawColor, float multipleSize = 1f, float alphaValue = 1f, float offsetHeight = 1f, float laserLength = 50f)
        {
            if (proj.oldPos.Length < 3)
                return;

            LuxShader.StandardFlowShader.Parameters["LaserTextureSize"].SetValue(useTex.Size());
            LuxShader.StandardFlowShader.Parameters["targetSize"].SetValue(new Vector2(laserLength, useTex.Height()));
            LuxShader.StandardFlowShader.Parameters["uTime"].SetValue(Main.GlobalTimeWrappedHourly * -55.2f);
            LuxShader.StandardFlowShader.Parameters["uColor"].SetValue(drawColor.ToVector4() * alphaValue * proj.Opacity);
            LuxShader.StandardFlowShader.Parameters["uFadeoutLength"].SetValue(0.8f);
            LuxShader.StandardFlowShader.Parameters["uFadeinLength"].SetValue(0.1f);
            LuxShader.StandardFlowShader.CurrentTechnique.Passes[0].Apply();

            proj.ClearInvaidData(out List<Vector2> validPosition, out List<float> validRot, proj.oldPos, proj.oldRot);
            DrawSetting drawSetting = new DrawSetting(useTex.Value, true, false);
            List<TrailDrawDate> trailDrawDates = [];
            int posCount = validPosition.Count;
            for (int j = 0; j < posCount - 1; j++)
            {
                float rot = (validPosition[j + 1] - validPosition[j]).ToRotation();
                float ratio = j / (posCount - 1);
                Vector2 posOffset = rot.ToRotationVector2().RotatedBy(MathHelper.PiOver2) * offsetHeight;
                trailDrawDates.Add(new(validPosition[j] + proj.Size / 2 + posOffset, drawColor, new Vector2(0, 8 * multipleSize * proj.scale), rot));
            }
            TrailRender.DrawTrail([.. trailDrawDates], drawSetting);
        }
    }
}
// 对，顾名思义就是控制子弹尾迹，我一般都是懒得打注译
// 写这东西真的好麻烦=（ 