using System.IO;
using Luxcinder.Functions.Animation.Skeletal.Runtime;
using Microsoft.Xna.Framework.Graphics;
using Spine;
using Terraria;

namespace Luxcinder.Functions.Animation.Skeletal.Loading;

public static class SpineSkeletonLoader
{
	public static SpineSkeleton Load(byte[] atlasData, byte[] skeletonJsonData, Texture2D atlasTexture, float scale = 1f)
	{
		using var atlasStream = new MemoryStream(atlasData);
		using var atlasReader = new StreamReader(atlasStream);

		// A single texture is supplied directly, so the atlas page directory is unused.
		Atlas atlas = new(atlasReader, string.Empty, new SpineAtlasTextureLoader(atlasTexture));

		using var skeletonStream = new MemoryStream(skeletonJsonData);
		using var skeletonReader = new StreamReader(skeletonStream);
		SkeletonJson json = new(atlas)
		{
			Scale = scale,
		};

		Skeleton skeleton = new(json.ReadSkeletonData(skeletonReader))
		{
			X = Main.screenWidth / 2f,
			Y = Main.screenHeight,
		};

		AnimationState state = new(new AnimationStateData(skeleton.Data));
		return new SpineSkeleton(skeleton, atlas, state);
	}
}
