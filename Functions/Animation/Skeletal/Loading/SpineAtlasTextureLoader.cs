using Microsoft.Xna.Framework.Graphics;
using Spine;

namespace Luxcinder.Functions.Animation.Skeletal.Loading;

public sealed class SpineAtlasTextureLoader : TextureLoader
{
	private readonly Texture2D _atlasTexture;

	public SpineAtlasTextureLoader(Texture2D atlasTexture)
	{
		_atlasTexture = atlasTexture;
	}

	public void Load(AtlasPage page, string path)
	{
		page.width = _atlasTexture.Width;
		page.height = _atlasTexture.Height;
		page.rendererObject = _atlasTexture;
	}

	public void Unload(object texture)
	{
		// The texture is owned by tModLoader's asset system, not this adapter.
	}
}
