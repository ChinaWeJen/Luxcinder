using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ReLogic.Content;
using Terraria.ModLoader;
using Terraria.UI;

namespace Luxcinder.Assets.Register
{
    /// <summary>
    /// Scarlet: 一个注册管理类。我平时习惯用的
    /// </summary>
    public class Tex2DWithPath
    {
        public Asset<Texture2D> Texture { get; }
        public string Path { get; }
        public Tex2DWithPath(Asset<Texture2D> texture, string path)
        {
            Path = path;
            Texture = texture;
        }
        public Tex2DWithPath(string path)
        {
            Path = path;
            Texture = ModContent.Request<Texture2D>($"{Path}");
        }
        public Texture2D Value => Texture.Value;
        public int Height => Texture.Height();
        public int Width => Texture.Width();
        public Vector2 Size
        {
            get
            {
                return new Vector2(Width, Height);
            }
        }
        public Vector2 Origin
        {
            get
            {
                return Size / 2;
            }
        }
    }
    /// <summary>
    /// Scarlet: 没什么理由，只是一个资产注册管理库
    /// 物品贴图不需要扔到这里，避免脱裤子放屁，这个主要做的是一些经常可能用得上的通用粒子。
    /// 事实上我也比较推荐把模组内大部分内容的注册都扔到这里来。
    /// </summary>
    public partial class LuxTexture : ModSystem
    {
        public static Tex2DWithPath InvisAsset { get; set; }
        public override void Load()
        {
            InvisAsset = new Tex2DWithPath("Luxcinder/Assets/Textures/InvisProj");
        }
        public override void Unload()
        {
            InvisAsset = null;
        }
    }
}
