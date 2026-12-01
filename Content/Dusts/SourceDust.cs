using Terraria.ModLoader;

namespace Luxcinder.Content.Dusts;
public class SourceDust : ModDust
{
	public override bool Update(Dust dust)
	{
		dust.position += dust.velocity;
									   
		//dust.velocity = dust.velocity.RotatedByRandom(0.1f);//速度方向每帧随机变换一点点
		dust.scale -= 0.03f;//大小不断减小
		dust.velocity *= 0.95f;//速度不断降低
		if(dust.velocity == Vector2.Zero) dust.scale -= 0.1f;//零速弹幕加快缩小
		if (dust.scale <= 0)//如果大小低于0就杀掉
			dust.active = false;

		return false;
	}

	private static Texture2D _sourceTexture;
	private static Texture2D _glowTexture;

	public override bool PreDraw(Dust dust)
	{
		Texture2D texture = _sourceTexture ??= ModContent.Request<Texture2D>(Texture).Value;
		Texture2D texture2 = _glowTexture ??= ModContent.Request<Texture2D>("Luxcinder/Content/Dusts/SourceDust2").Value;
		Color drawColor = new Color(153, 50, 204, 255);

		Main.EntitySpriteDraw(texture2, dust.position - Main.screenPosition, null, Color.White, 0, texture2.Size() / 2, 0.08f * dust.scale, 0, 0f);

		Main.spriteBatch.End();
		Main.spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.Additive, SamplerState.AnisotropicWrap, DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.ZoomMatrix);

		Main.EntitySpriteDraw(texture, dust.position - Main.screenPosition, null, drawColor * 0.8f, 0, texture.Size() / 2, 0.08f * dust.scale, 0, 0f);

		Main.spriteBatch.End();
		Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState, DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);

		return false;
	}
}
