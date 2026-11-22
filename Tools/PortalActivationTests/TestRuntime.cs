using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
namespace Terraria
{
    public static class Main
    {
        public const int maxProjectiles=4;public static int netMode;public static float GlobalTimeWrappedHourly;
        public static SpriteBatch spriteBatch=null!;
        public static Projectile[] projectile=Enumerable.Range(0,maxProjectiles).Select(_=>new Projectile()).ToArray();
    }
    public sealed class Projectile
    {
        public bool active,netUpdate,friendly,hostile,tileCollide,ignoreWater,netImportant;
        public int type,width,height,penetrate,timeLeft;public float[] ai=new float[3];public Vector2 Center;
        internal Terraria.ModLoader.ModProjectile? Owner;
        public void Kill(){active=false;Owner?.OnKill(timeLeft);}
    }
    public static class Lighting{public static void AddLight(Vector2 position,Vector3 value){}}
}
namespace Terraria.ModLoader
{
    public class ModProjectile
    {
        public Terraria.Projectile Projectile {get;}=new();
        public ModProjectile(){Projectile.Owner=this;}
        public virtual string Texture=>"";public virtual void SetDefaults(){}public virtual bool ShouldUpdatePosition()=>true;
        public virtual void AI(){}public virtual bool PreDraw(ref Color color)=>true;public virtual void OnKill(int timeLeft){}
        public virtual void SendExtraAI(BinaryWriter w){}public virtual void ReceiveExtraAI(BinaryReader r){}
    }
    public static class ModContent{public static int ProjectileType<T>()=>200;}
}
namespace Terraria.ID
{
    public static class NetmodeID{public const int SinglePlayer=0,MultiplayerClient=1,Server=2;}
    public static class SoundID{public static readonly Terraria.Audio.SoundStyle Tink=new();}
}
namespace Terraria.Audio
{
    public record struct SoundStyle{public float Volume{get;init;}public float Pitch{get;init;}}
    public static class SoundEngine{public static void PlaySound(SoundStyle sound,Vector2 position){}}
}
namespace Luxcinder.Content.Effects{public static class ScreenShakeSystem{public static void ShakeAt(Vector2 p,float strength,float radius){}}}
namespace Luxcinder.Content.Projectiles.Mission
{
    internal static class RaniaPortalArrivalProjectile
    {
        internal static bool Active;
        internal static bool IsActiveForPortal(Point p)=>Active;
    }
}
namespace Luxcinder { public static class LuxcinderWorld { public static bool ancientDeepLightPortalActivated; } }
namespace Luxcinder.Content.NPCs.TownNPCs.Rania
{
    internal static class RaniaArrivalService
    {
        internal static bool Ready=true;internal static int Requests;internal static float LastInitialTick;
        internal static bool BeginPortalArrival(Point p,float initialTick=0)
        {
            Requests++;LastInitialTick=initialTick;
            if(Ready)global::Luxcinder.Content.Projectiles.Mission.RaniaPortalArrivalProjectile.Active=true;
            return Ready;
        }
    }
}
namespace Luxcinder.Content.Tiles.Building.AncientDeepLightPortal
{
    internal static class AncientDeepLightPortalShared
    {
        internal const int InteriorOffsetX=438,InteriorOffsetY=55,RepairedTileType=1;internal static bool Valid=true;
        internal static bool TryGetTopLeft(int x,int y,int type,out Point point){point=new(x,y);return Valid;}
    }
    internal static class AncientDeepLightPortalActivationSystem
    {
        internal static bool Started;internal static int ResetCount;
        internal static void StartAnimation(Point p){Started=true;}
        internal static void Reset(Point p){Started=false;ResetCount++;}
    }
    internal static class AncientDeepLightPortalSounds{internal static void PlayActivation(Point p){}}
    internal static class AncientDeepLightPortalMaskSystem{internal static void DrawActivation(SpriteBatch batch,Terraria.Projectile p){}}
}
