using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework.Graphics;
using Terraria.ModLoader;

namespace Luxcinder.Common.Graphics
{
    /// <summary>
    /// 贴图引用缓存：绘制路径里反复 <c>ModContent.Request&lt;Texture2D&gt;(...)</c> 会做字符串哈希 + 资源查找。
    /// 这里按路径缓存一次，卸载模组时清空。
    /// </summary>
    public static class TextureCache
    {
        private static readonly Dictionary<string, Texture2D> Cache = new(StringComparer.Ordinal);

        public static Texture2D Get(string path)
        {
            if (Cache.TryGetValue(path, out Texture2D texture) && texture is { IsDisposed: false })
                return texture;

            texture = ModContent.Request<Texture2D>(path, ReLogic.Content.AssetRequestMode.ImmediateLoad).Value;
            Cache[path] = texture;
            return texture;
        }

        public static void Clear() => Cache.Clear();
    }

    internal sealed class TextureCacheSystem : ModSystem
    {
        public override void Unload() => TextureCache.Clear();
    }
}
