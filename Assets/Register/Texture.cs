using ReLogic.Content;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace Luxcinder.Assets.Register
{
    /// <summary>
    /// Scarlet: 一个注册管理类。我平时习惯用的
    /// </summary>
    public class Tex2DWithPath
    {
        public Asset<Texture2D> Texture { get; }
        public string Path { get; }
        public Tex2DWithPath(string path)
        {
            Path = path;
            Texture = ModContent.Request<Texture2D>(path);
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
        private const string ParticlePath = "Luxcinder/Assets/Textures/Particles/";
        private const string GeneralPath = "Luxcinder/Assets/Textures/General/";
        public static Tex2DWithPath InvisAsset { get; private set; }
        public static Tex2DWithPath Particle_CrossGlow { get; private set; }
        public static Tex2DWithPath Particle_HRShinyOrb { get; private set; }
        public static Tex2DWithPath Particle_FusableBall { get; private set; }
        public static Tex2DWithPath Particle_Ring { get; private set; }
        public static Tex2DWithPath Particle_RingHard { get; private set; }
        public static Tex2DWithPath Particle_SharpTearClean { get; private set; }
        public static Tex2DWithPath Particle_DiamondBloom { get; private set; }
        public static Tex2DWithPath Particle_KiraStar { get; private set; }
        public static Tex2DWithPath Particle_ShinyOrb { get; private set; }
        public static Tex2DWithPath Particle_ShinyOrbHard { get; private set; }
        public static Tex2DWithPath Particle_Smoke { get; private set; }
        public static Tex2DWithPath Particle_SmokeAlt { get; private set; }
        public static Tex2DWithPath Particle_DaggerArc { get; private set; }
        public static Tex2DWithPath Trail_ManaStreak { get; private set; }
        public static Texture2D Particle_SharpTear => TextureAssets.Extra[ExtrasID.SharpTears].Value;
        public override void Load()
        {
            InvisAsset = new Tex2DWithPath($"{GeneralPath}InvisProj");
            Particle_CrossGlow = new Tex2DWithPath($"{ParticlePath}{nameof(Particle_CrossGlow)}");
            Particle_HRShinyOrb = new Tex2DWithPath($"{ParticlePath}{nameof(Particle_HRShinyOrb)}");
            Particle_FusableBall = new Tex2DWithPath($"{ParticlePath}{nameof(Particle_FusableBall)}");
            Particle_ShinyOrb = new Tex2DWithPath($"{ParticlePath}{nameof(Particle_ShinyOrb)}");
            Particle_ShinyOrbHard = new Tex2DWithPath($"{ParticlePath}{nameof(Particle_ShinyOrbHard)}");
            Particle_SharpTearClean = new Tex2DWithPath($"{ParticlePath}{nameof(Particle_SharpTearClean)}");
            Particle_DiamondBloom = new Tex2DWithPath($"{ParticlePath}{nameof(Particle_DiamondBloom)}");
            Particle_Ring = new Tex2DWithPath($"{ParticlePath}{nameof(Particle_Ring)}");
            Particle_RingHard = new Tex2DWithPath($"{ParticlePath}{nameof(Particle_RingHard)}");
            Particle_KiraStar = new Tex2DWithPath($"{ParticlePath}{nameof(Particle_KiraStar)}");
            Particle_Smoke = new Tex2DWithPath($"{ParticlePath}{nameof(Particle_Smoke)}");
            Particle_SmokeAlt = new Tex2DWithPath($"{ParticlePath}{nameof(Particle_SmokeAlt)}");
            Particle_DaggerArc = new Tex2DWithPath($"{ParticlePath}{nameof(Particle_DaggerArc)}");

            Trail_ManaStreak = new Tex2DWithPath($"{GeneralPath}{nameof(Trail_ManaStreak)}");
        }
        public override void Unload()
        {
            InvisAsset = null;
            Particle_CrossGlow = null;
            Particle_HRShinyOrb = null;
            Particle_FusableBall = null;
            Particle_KiraStar = null;
            Particle_Smoke = null;
            Particle_SmokeAlt = null;
            Particle_Ring = null;
            Particle_RingHard = null;
            Particle_ShinyOrb = null;
            Particle_ShinyOrbHard = null;
            Particle_SharpTearClean = null;
            Particle_DiamondBloom = null;
            Particle_DaggerArc = null;

            Trail_ManaStreak = null;
        }
    }
}
