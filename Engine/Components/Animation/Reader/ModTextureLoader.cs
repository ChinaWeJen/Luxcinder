using Microsoft.Xna.Framework.Graphics;
using Spine;
using Terraria.ModLoader;
using ReLogic.Content;
using System.IO;

namespace Luxcinder.Engine.Systems.Animation.Reader
{
    /// <summary>
    /// A texture loader that loads textures from the Mod's content assets.
    /// </summary>
    public class ModTextureLoader : TextureLoader
    {
        private readonly Mod _mod;
        private readonly string _atlasPath;

        public ModTextureLoader(Mod mod, string atlasPath)
        {
            _mod = mod;
            _atlasPath = atlasPath;
        }

        public void Load(AtlasPage page, string path)
        {
            // Spine paths are relative to the atlas file. We need to resolve this to a full mod path.
            string directory = Path.GetDirectoryName(_atlasPath);
            string fullPath = Path.Combine(directory, path).Replace('\\', '/');

            if (ModContent.HasAsset(fullPath))
            {
                Asset<Texture2D> asset = ModContent.Request<Texture2D>(fullPath);
                page.rendererObject = asset.Value;
                page.width = asset.Width();
                page.height = asset.Height();
            }
            else
            {
                throw new FileNotFoundException($"Mod texture not found at path: {fullPath}");
            }
        }

        public void Unload(object texture)
        {
            // Mod assets are managed by tModLoader, we don't need to dispose them manually.
        }
    }
}