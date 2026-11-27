// Minimal host for executing the real reset item and activation transaction.
namespace Microsoft.Xna.Framework
{
    public readonly record struct Point(int X, int Y);
    public readonly record struct Vector2(float X, float Y)
    {
        public static Vector2 operator +(Vector2 a, Vector2 b) => new(a.X+b.X,a.Y+b.Y);
    }
    public struct Color { public static Color Cyan => default; }
}
namespace Terraria.ID
{
    public static class NetmodeID { public const int SinglePlayer=0, MultiplayerClient=1, Server=2; }
    public static class ItemID { public const int Lens=38; }
    public static class ItemRarityID { public const int Expert=-12; }
    public static class ItemUseStyleID { public const int HoldUp=4; }
    public static class SoundID { public const int Tink=1; }
    public static class MessageID { public const int SyncEquipment=5, SyncProjectile=27; }
}
namespace Terraria.DataStructures
{
    public sealed class EntitySource_TileInteraction
    {
        public EntitySource_TileInteraction(Terraria.Player player,int x,int y) { }
    }
}
namespace Terraria
{
    using Microsoft.Xna.Framework;
    public static class Main
    {
        public static int myPlayer=0, netMode=0;
        public const int maxProjectiles=8;
        public static Projectile[] projectile=Enumerable.Range(0,maxProjectiles).Select(_=>new Projectile()).ToArray();
        public static Player LocalPlayer=null!;
        public static void NewText(string message,Color color) { }
    }
    public sealed class Item
    {
        public int type,stack,width,height,maxStack,rare,useStyle,useTime,useAnimation,UseSound;
        public void TurnToAir() { type=0; stack=0; }
    }
    public sealed class Player
    {
        public bool active; public int whoAmI,direction,selectedItem;
        public Item HeldItem=new(); public Vector2 Center,MountedCenter;
        public Vector2 RotatedRelativePoint(Vector2 value,bool reverse) => value;
        public T GetModPlayer<T>() where T:new() => new();
        private readonly HashSet<int> inventory=new();
        public bool HasItem(int type) => inventory.Contains(type) || HeldItem.type==type && HeldItem.stack>0;
        public void QuickSpawnItem(object source,int type) => inventory.Add(type);
        public object GetSource_ItemUse(Item item) => new();
    }
    public sealed class Projectile
    {
        public bool active,netUpdate; public int type,direction; public Action? OnKilled;
        public static bool FailSpawn;
        public void Kill() { active=false; OnKilled?.Invoke(); }
        public static int NewProjectile(object source,Vector2 pos,Vector2 velocity,int type,int damage,float knockback,int owner,float x,float y)
        {
            if (FailSpawn) return Main.maxProjectiles;
            int index=Array.FindIndex(Main.projectile,p=>!p.active);
            if(index<0)return Main.maxProjectiles;
            Main.projectile[index]=new Projectile{active=true,type=type}; return index;
        }
    }
    public static class NetMessage { public static void SendData(int message,int remote=-1,int ignore=-1,object? text=null,int number=0,float number2=0) { } }
}
namespace Terraria.ModLoader
{
    public abstract class ModItem
    {
        public Terraria.Item Item=new();
        public virtual string Texture=>""; public virtual void SetDefaults() { } public virtual bool? UseItem(Terraria.Player player)=>null;
    }
    public static class ModContent
    {
        public static int ItemType<T>() => typeof(T).Name=="StrangeStone"?100:101;
        public static int ProjectileType<T>() => typeof(T).Name=="RaniaPortalArrivalProjectile"?200:201;
        public static T GetInstance<T>() where T:new() => (T)(object)global::Luxcinder.Content.Tiles.Building.AncientDeepLightPortal.AncientDeepLightPortalMaskSystem.Instance;
    }
}
namespace Luxcinder
{
    public static class LuxcinderWorld
    {
        public static bool ancientDeepLightPortalActivated,ancientDeepLightPortalHasTopLeft,raniaArrived,raniaSummonDebugActivated,ancientDeepLightPortalFirstContactSeen,raniaArrivalPending,portalRepaired;
        public static int ancientDeepLightPortalTopLeftX,ancientDeepLightPortalTopLeftY;
        public static bool IsRaniaArrivalPending=>raniaArrivalPending&&!raniaArrived;
        public static void MarkRaniaArrivalPending()=>raniaArrivalPending=true;
        public static void ClearRaniaArrivalPending()=>raniaArrivalPending=false;
    }
}
namespace Luxcinder.Content.Items.Mission { public sealed class StrangeStone { } public sealed class WitheredStrangePlant { } }
namespace Luxcinder.Functions.Networking
{
    internal static class LuxNet
    {
        internal static bool ConsumeInventorySlot(Terraria.Player player, int slot, int count)
        {
            if (slot != player.selectedItem || player.HeldItem.stack < count)
                return false;
            player.HeldItem.stack -= count;
            if (player.HeldItem.stack == 0)
                player.HeldItem.TurnToAir();
            return true;
        }
    }
}
namespace Luxcinder.Content.Projectiles.Mission { public sealed class AncientDeepLightPortalActivationStoneProjectile { } public sealed class RaniaPortalArrivalProjectile { } }
namespace Luxcinder.Functions.Features.GloomMessenger { public sealed class GloomMessengerPlayer { public void DebugResetGloomMessenger() { } } }
namespace Luxcinder.Content.Tiles.Building.AncientDeepLightPortal
{
    using Microsoft.Xna.Framework;
    internal static class AncientDeepLightPortalActivationSystem
    {
        internal static bool Busy;
        internal static void ResetAll()=>Busy=false;
        internal static void Reset(Point p)=>Busy=false;
        internal static bool TryBeginActivation(Point p)
        {
            if (Busy || global::Luxcinder.LuxcinderWorld.IsRaniaArrivalPending) return false;
            Busy=true; return true;
        }
    }
    internal static class PortalCollapseSystem { internal static void Reset() { } }
    public sealed class AncientDeepLightPortalMaskSystem
    {
        public static readonly AncientDeepLightPortalMaskSystem Instance=new();
        public static bool DebugForceDisableCompositor;
        public int Resets;
        public void ResetCompositorState()=>Resets++;
    }
    internal static class AncientDeepLightPortalShared
    {
        internal const int RepairedTileType=1; internal const float InteractionRangePixels=240;
        internal static bool TryGetTopLeft(int x,int y,int type,out Point topLeft) { topLeft=new(x,y); return true; }
        internal static float DistanceToBounds(Point topLeft,Vector2 pos)=>0;
    }
}
