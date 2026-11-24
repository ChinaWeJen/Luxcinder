using Luxcinder.Core.Renderer;
using Luxcinder.Functions.Features.Blueprints;
using Luxcinder.Functions.UI.Core;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria.GameContent;
using Terraria.UI;

namespace Luxcinder.Functions.Features.Missions.UI;

public partial class MissionJournalUIState
{
	private sealed class BlueprintSelectionItem
	{
		public BlueprintDefinition Entry;
		public BlueprintSelectionButton Button;
	}

	private sealed class BlueprintPreviewImage : LuxUIContainer
	{
		public BlueprintDefinition Entry;
		public float PreviewScale = 1f;
		public Color Color = Color.White;

		protected override void DrawSelf(SpriteBatchX spriteBatch)
		{
			if (Entry == null || Entry.TileType <= 0)
				return;

			if (Entry.TileType >= TextureAssets.Tile.Length)
				return;

			Texture2D texture = TextureAssets.Tile[Entry.TileType]?.Value;
			if (texture == null)
				return;

			float scale = PreviewScale;
			if (scale <= 0.0001f)
				return;

			const int tilePixels = 16;
			int stride = Entry.GetFrameStridePixels();
			int frameHeight = Entry.GetFrameHeightPixels();
			int frameOffsetY = Entry.PreviewFrameIndex * frameHeight;
			int baseX = Entry.FrameStartXPixels;
			int baseY = Entry.FrameStartYPixels + frameOffsetY;

			var dims = GetDimensions();
			Vector2 originPos = new Vector2(dims.X, dims.Y);

			for (int y = 0; y < Entry.HeightTiles; y++)
			{
				int srcY = baseY + y * stride;
				if (srcY + tilePixels > texture.Height)
					break;

				for (int x = 0; x < Entry.WidthTiles; x++)
				{
					int srcX = baseX + x * stride;
					if (srcX + tilePixels > texture.Width)
						break;

					Rectangle src = new Rectangle(srcX, srcY, tilePixels, tilePixels);
					Vector2 pos = originPos + new Vector2(x * tilePixels * scale, y * tilePixels * scale);
					spriteBatch.Draw(texture, pos, src, Color, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
				}
			}
		}
	}

	private class ManualImageButton : LuxUIContainer
	{
		private Asset<Texture2D> _texture;

		public float ImageScale { get; set; } = 1f;
		public float Rotation { get; set; }
		public Color Color { get; set; } = Color.White;
		public Vector2 Origin { get; set; } = Vector2.Zero;
		public bool RemoveFloatingPointsFromDrawPosition { get; set; } = true;
		public SamplerState SamplerStateOverride { get; set; }
		public bool AutoSizeToTexture { get; set; } = true;

		public ManualImageButton(Asset<Texture2D> texture)
		{
			SetImage(texture);
		}

		public void SetImage(Asset<Texture2D> texture)
		{
			_texture = texture;
		}

		protected override float ResolveWidth(CalculatedStyle topMostDimensions)
		{
			if (!AutoSizeToTexture || _texture == null)
				return base.ResolveWidth(topMostDimensions);

			float width = _texture.Value.Width * ImageScale;
			float containerWidth = Parent != null ? Parent.ResolvedInnerWidth : topMostDimensions.Width;
			float maxWidth = MaxWidth.GetValue(containerWidth);
			float minWidth = MinWidth.GetValue(containerWidth);
			return MathHelper.Clamp(width, minWidth, maxWidth);
		}

		protected override float ResolveHeight(CalculatedStyle topMostDimensions)
		{
			if (!AutoSizeToTexture || _texture == null)
				return base.ResolveHeight(topMostDimensions);

			float height = _texture.Value.Height * ImageScale;
			float containerHeight = Parent != null ? Parent.ResolvedInnerHeight : topMostDimensions.Height;
			float maxHeight = MaxHeight.GetValue(containerHeight);
			float minHeight = MinHeight.GetValue(containerHeight);
			return MathHelper.Clamp(height, minHeight, maxHeight);
		}

		protected override void DrawSelf(SpriteBatchX spriteBatch)
		{
			if (_texture == null)
				return;

			bool pushed = false;
			if (SamplerStateOverride != null && !ReferenceEquals(spriteBatch.CurrentState.SamplerState, SamplerStateOverride))
			{
				spriteBatch.PushWithSamplerState(SamplerStateOverride);
				pushed = true;
			}

			try
			{
				var texture = _texture.Value;
				var dims = GetDimensions();
				Vector2 pos = dims.Position();
				if (RemoveFloatingPointsFromDrawPosition)
					pos = pos.Floor();

				Vector2 scale = new Vector2(ImageScale, ImageScale);
				if (AutoSizeToTexture)
				{
					float texW = Math.Max(1f, texture.Width);
					float texH = Math.Max(1f, texture.Height);
					scale = new Vector2(dims.Width / texW, dims.Height / texH);
				}

				spriteBatch.Draw(texture, pos, null, Color, Rotation, Origin, scale, SpriteEffects.None, 0f);
			}
			finally
			{
				if (pushed)
					spriteBatch.Pop();
			}
		}
	}

	private sealed class BlueprintSelectionButton : ManualImageButton
	{
		private readonly Asset<Texture2D> _normalTexture;
		private readonly Asset<Texture2D> _selectedTexture;

		public string Text { get; set; } = string.Empty;
		public float TextScale { get; set; } = 1f;
		public float TextMaxWidthFactor { get; set; } = 0.9f;
		public Vector2 TextOffset { get; set; }
		public Color TextColor { get; set; } = Color.White;

		public BlueprintSelectionButton(Asset<Texture2D> normalTexture, Asset<Texture2D> selectedTexture)
			: base(normalTexture)
		{
			_normalTexture = normalTexture;
			_selectedTexture = selectedTexture;
		}

		public void SetSelected(bool selected)
		{
			SetImage(selected ? _selectedTexture : _normalTexture);
		}

		protected override void DrawSelf(SpriteBatchX spriteBatch)
		{
			base.DrawSelf(spriteBatch);

			if (string.IsNullOrWhiteSpace(Text) || TextColor.A == 0)
				return;

			var dims = GetDimensions();
			DynamicSpriteFont font = FontAssets.MouseText.Value;
			Vector2 unscaledTextSize = font.MeasureString(Text);
			if (unscaledTextSize.X <= 0f || unscaledTextSize.Y <= 0f)
				return;

			float scale = TextScale;
			float maxTextWidth = dims.Width * MathHelper.Clamp(TextMaxWidthFactor, 0.1f, 1f);
			if (unscaledTextSize.X * scale > maxTextWidth)
				scale = maxTextWidth / unscaledTextSize.X;

			Vector2 center = new Vector2(dims.X + dims.Width * 0.5f, dims.Y + dims.Height * 0.5f) + TextOffset;
			if (RemoveFloatingPointsFromDrawPosition)
				center = center.Floor();

			float alpha = TextColor.A / 255f;
			spriteBatch.Push(SpriteSortMode.Deferred, BlendState.AlphaBlend);
			try
			{
				Utils.DrawBorderStringFourWay(
					spriteBatch.WrappedSpriteBatch,
					font,
					Text,
					center.X,
					center.Y,
					TextColor,
					Color.Black * (0.8f * alpha),
					unscaledTextSize * 0.5f,
					scale);
			}
			finally
			{
				spriteBatch.Pop();
			}
		}
	}
}
