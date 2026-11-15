using Luxcinder.Assets.Register;
using Luxcinder.Core.ParticleSystem;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;

namespace Luxcinder.Content.Projectiles.FleshSacrificeFang
{
	/// <summary>
	/// 血雾的单颗雾团：软烟贴图 + 加色，边飘边膨胀边淡出。
	/// </summary>
	public class BloodMistParticle : BaseParticle
	{
		public override int UseBlendStateID => BlendStateID.Additive;

		/// <summary>每帧膨胀量（加算）。</summary>
		private readonly float _growth;

		public BloodMistParticle(Vector2 position, Vector2 velocity, Color color, int lifetime, float scale, float growth, float opacity, float rotation)
		{
			Position = position;
			Velocity = velocity;
			DrawColor = color;
			Lifetime = lifetime;
			Scale = scale;
			Opacity = opacity;
			Rotation = rotation;
			_growth = growth;
		}

		public override void Update()
		{
			Velocity *= 0.92f;
			Position += Velocity;
			Scale += _growth;
			Opacity = MathHelper.Lerp(Opacity, 0f, 0.07f);
			Rotation += 0.01f;
		}

		public override void Draw(SpriteBatch spriteBatch)
		{
			Asset<Texture2D> texture = LuxTexture.Particle_Smoke.Texture;
			Rectangle frame = texture.Frame(4, 4, (int)(LifetimeRatio * 16) % 4, (int)(LifetimeRatio * 4));
			Vector2 origin = frame.Size() * 0.5f;

			spriteBatch.Draw(texture.Value, Position - Main.screenPosition, frame,
				DrawColor * Opacity, Rotation, origin, Scale, SpriteEffects.None, 0f);
		}
	}
}
