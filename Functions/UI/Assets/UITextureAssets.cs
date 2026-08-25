using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria.ModLoader;

namespace Luxcinder.Functions.UI.Assets;

public static class UITextureAssets
{
	private const string Root = "Luxcinder/Assets/Textures/UI/Framework";

	public static Asset<Texture2D> CheckBoxFrame { get; private set; } = null!;
	public static Asset<Texture2D> CheckMark { get; private set; } = null!;

	public static void Load()
	{
		CheckBoxFrame = ModContent.Request<Texture2D>(Root + "/CheckBox", AssetRequestMode.AsyncLoad);
		CheckMark = ModContent.Request<Texture2D>(Root + "/CheckMark", AssetRequestMode.AsyncLoad);
	}
}
