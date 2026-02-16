using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Xna.Framework.Graphics;
using Spine;
using Terraria;

namespace Luxcinder.Functions.Skeleton2D.Reader;

public class XnaTextureLoader : TextureLoader
{
	private Texture2D targetAtlas = null;
	private string[] textureLayerSuffixes = null;

	/// <summary>
	/// Constructor.
	/// </summary>
	/// <param name="device">The graphics device to be used.</param>
	/// <param name="loadMultipleTextureLayers">If <c>true</c> multiple textures layers
	/// (e.g. a diffuse/albedo texture and a normal map) are loaded instead of a single texture.
	/// Names are constructed based on suffixes added according to the <c>textureSuffixes</c> parameter.</param>
	/// <param name="textureSuffixes">If <c>loadMultipleTextureLayers</c> is <c>true</c>, the strings of this array
	/// define the path name suffix of each layer to be loaded. Array size must be equal to the number of layers to be loaded.
	/// The first array entry is the suffix to be <c>replaced</c> (e.g. "_albedo", or "" for a first layer without a suffix),
	/// subsequent array entries contain the suffix to replace the first entry with (e.g. "_normals").
	///
	/// An example would be:
	/// <code>new string[] { "", "_normals" }</code> for loading a base diffuse texture named "skeletonname.png" and
	/// a normalmap named "skeletonname_normals.png".</param>
	public XnaTextureLoader(Texture2D targetAtlas, bool loadMultipleTextureLayers = false, string[] textureSuffixes = null)
	{
		this.targetAtlas = targetAtlas;
		if (loadMultipleTextureLayers)
		{
			this.textureLayerSuffixes = textureSuffixes;
		}
	}

	public void Load(AtlasPage page, string path)
	{
		Texture2D texture = targetAtlas;
		page.width = texture.Width;
		page.height = texture.Height;

		if (textureLayerSuffixes == null)
		{
			page.rendererObject = texture;
		}
		else
		{
			// 多图层 atlas（例如法线贴图）目前未实现。
			// 为了避免因配置误用导致直接崩溃，这里降级为只使用传入的 targetAtlas。
			page.rendererObject = texture;
		}
	}

	public void Unload(Object texture)
	{
		_ = texture;
		// 注意：这里不要 Dispose。
		// Spine 的 AtlasPage.rendererObject 往往指向由 tModLoader 资源系统管理/共享的 Texture2D。
		// 在此处 Dispose 可能导致后续渲染访问已释放资源而崩溃。
		// 若未来改成由此 Loader 真实“创建”新 Texture2D，请只释放自己创建的那部分。
	}
}