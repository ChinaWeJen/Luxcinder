// Deterministic host for reward routing and minion lifecycle; real API compatibility is checked by the mod build.
using Microsoft.Xna.Framework;
namespace Terraria {
    public static class Main {
        public static bool[] buffNoSave = new bool[4096], buffNoTimeDisplay = new bool[4096], projPet = new bool[4096];
        public static int myPlayer, maxNPCs = 4;
        public static uint GameUpdateCount;
        public static Vector2 MouseWorld;
        public static Player[] player = [new()];
        public static NPC[] npc = [new(), new(), new(), new()];
        public static Projectile[] projectile = [];
        public static int maxProjectiles => projectile.Length;
    }
    public class Item {
        public int ResearchUnlockCount, width, height, maxStack, rare, value, defense, useTime, useAnimation, damage, mana, useStyle, shoot, buffType;
        public bool accessory, autoReuse, useTurn, consumable, expert, noMelee;
        public float knockBack;
        public object UseSound;
        public Terraria.ModLoader.DamageClass DamageType;
        public static int sellPrice(int platinum=0,int gold=0,int silver=0,int copper=0) => platinum*1000000+gold*10000+silver*100+copper;
    }
    public class Player {
        public bool active=true, dead, HasMinionAttackTargetNPC;
        public int MinionAttackTargetNPC, direction=1, whoAmI, statLifeMax2=400, lifeRegen, maxMinions=1;
        public int[] ownedProjectileCounts = new int[4096], buffTime = new int[22];
        public HashSet<int> Buffs = [];
        public Vector2 Center;
        public float Damage;
        public bool HasBuff(int type) => Buffs.Contains(type);
        public void ClearBuff(int type) => Buffs.Remove(type);
        public void AddBuff(int type,int time) { Buffs.Add(type); buffTime[0]=time; }
        public void DelBuff(int index) { Buffs.Clear(); buffTime[index]=0; }
        public ref float GetDamage(Terraria.ModLoader.DamageClass damageClass) => ref Damage;
        public void LimitPointToPlayerReachableArea(ref Vector2 position) { }
    }
    public class NPC {
        public bool active;
        public int width=24,height=24;
        public Vector2 position;
        public Vector2 Center { get => position+new Vector2(width,height)*0.5f; set => position=value-new Vector2(width,height)*0.5f; }
        public bool CanBeChasedBy() => active;
    }
    public class Projectile {
        public int owner,width,height,penetrate,timeLeft,localNPCHitCooldown,type,minionPos,originalDamage,whoAmI;
        public bool friendly,minion,tileCollide,ignoreWater,usesLocalNPCImmunity,netUpdate,netImportant,active=true;
        public float minionSlots, rotation;
        public float[] ai = new float[3];
        public Vector2 position,velocity;
        public Vector2 Center { get => position+new Vector2(width,height)*0.5f; set => position=value-new Vector2(width,height)*0.5f; }
        public Terraria.ModLoader.DamageClass DamageType;
        public void Kill() => active=false;
        public static Projectile LastSpawn;
        public static Projectile NewProjectileDirect(Terraria.DataStructures.EntitySource_ItemUse_WithAmmo source,Vector2 position,Vector2 velocity,int type,int damage,float knockback,int owner)
            => LastSpawn=new() { Center=position,velocity=velocity,type=type,originalDamage=damage,owner=owner };
    }
    public static class Collision {
        public static bool Visible=true;
        public static bool CanHitLine(Vector2 a,int w,int h,Vector2 b,int w2,int h2) => Visible;
    }
    public static class VectorExtensions {
        public static Vector2 SafeNormalize(this Vector2 value,Vector2 fallback) => value.LengthSquared()>0 ? Vector2.Normalize(value) : fallback;
        public static float ToRotation(this Vector2 value) => MathF.Atan2(value.Y,value.X);
        public static Vector2 ToRotationVector2(this float radians) => new(MathF.Cos(radians), MathF.Sin(radians));
    }
    public class Recipe {
        public static List<Recipe> Registered=[];
        public int Result,Tile;
        public Dictionary<int,int> Ingredients=[];
        public static Recipe Create(int result) => new() { Result=result };
        public Recipe AddIngredient<T>(int count) { Ingredients[Terraria.ModLoader.ModContent.ItemType<T>()]=count; return this; }
        public Recipe AddTile(int tile) { Tile=tile; return this; }
        public void Register() => Registered.Add(this);
    }
}
namespace Terraria.ID {
    public static class ItemID {
        public const int GoldCoin=73;
        public static class Sets { public static bool[] BossBag=new bool[4096],GamepadWholeScreenUseRange=new bool[4096],LockOnIgnoresCollision=new bool[4096]; public static float[] StaffMinionSlotsRequired=new float[4096]; }
    }
    public static class ProjectileID { public const int SharpTears=756; public static class Sets { public static bool[] MinionSacrificable=new bool[4096],MinionTargettingFeature=new bool[4096],CultistIsResistantTo=new bool[4096]; } }
    public static class TileID { public const int Anvils=16; }
    public static class ItemRarityID { public const int Expert=-12,Orange=3; }
    public static class ItemUseStyleID { public const int Swing=1; }
    public static class SoundID { public static readonly object Item44=new(); }
}
namespace Terraria.DataStructures { public interface IEntitySource {} public class EntitySource_ItemUse_WithAmmo : IEntitySource {} }
namespace Terraria.GameContent.Creative {}
namespace Terraria.ModLoader {
    public sealed class LegacyNameAttribute(string name) : Attribute { public string Name { get; } = name; }
    public class DamageClass { public static readonly DamageClass Summon=new(),Generic=new(),Ranged=new(),Magic=new(); }
    public static class ModContent {
        private static Dictionary<Type,int> ids=[];
        private static int Id<T>() { if (!ids.TryGetValue(typeof(T),out int id)) ids[typeof(T)]=id=100+ids.Count; return id; }
        public static int ItemType<T>() => Id<T>(); public static int ProjectileType<T>() => Id<T>(); public static int BuffType<T>() => Id<T>();
    }
    public class ModItem {
        public Terraria.Item Item=new(); public int Type=>1000;
        public virtual void SetStaticDefaults() {} public virtual void SetDefaults() {} public virtual bool CanRightClick()=>false;
        public virtual void UpdateAccessory(Terraria.Player player,bool hideVisual) {}
        public virtual void ModifyItemLoot(Terraria.GameContent.ItemDropRules.ItemLoot loot) {}
        public virtual void ModifyShootStats(Terraria.Player player,ref Vector2 position,ref Vector2 velocity,ref int type,ref int damage,ref float knockback) {}
        public virtual bool Shoot(Terraria.Player player,Terraria.DataStructures.EntitySource_ItemUse_WithAmmo source,Vector2 position,Vector2 velocity,int type,int damage,float knockback)=>true;
    }
    public class ModSystem { public virtual void AddRecipes() {} }
    public class ModBuff {
        public int Type=>ModContent.BuffType<Luxcinder.Content.Buffs.BloodboneFangBuff>();
        public virtual void SetStaticDefaults() {} public virtual void Update(Terraria.Player player,ref int index) {}
    }
    public class ModProjectile {
        public Terraria.Projectile Projectile=new(); public int Type=>ModContent.ProjectileType<Luxcinder.Content.Projectiles.FleshSacrificeFang.BloodboneFang>();
        public virtual string Texture=>""; public virtual void SetStaticDefaults() {} public virtual void SetDefaults() {}
        public virtual bool MinionContactDamage()=>false; public virtual void AI() {}
    }
    public class GlobalProjectile {
        public virtual bool AppliesToEntity(Terraria.Projectile entity,bool lateInstantiation)=>true;
        public virtual void OnSpawn(Terraria.Projectile projectile,Terraria.DataStructures.IEntitySource source) {}
        public virtual bool PreAI(Terraria.Projectile projectile)=>true;
    }
}
namespace Terraria.GameContent.ItemDropRules {
    public interface IItemDropRule {}
    public record Drop(int Chance,int[] Items,int Minimum=1,int Maximum=1,bool Bag=false) : IItemDropRule;
    public class NPCLoot { public List<IItemDropRule> Rules=[]; public void Add(IItemDropRule rule)=>Rules.Add(rule); }
    public class ItemLoot : NPCLoot {}
    public static class Conditions { public class NotExpert {} }
    public class LeadingConditionRule(Conditions.NotExpert condition) : IItemDropRule {
        public Conditions.NotExpert Condition { get; } = condition;
        public List<IItemDropRule> Rules=[]; public void OnSuccess(IItemDropRule rule)=>Rules.Add(rule);
    }
    public static class ItemDropRule {
        public static IItemDropRule Common(int item,int chance=1,int minimum=1,int maximum=1)=>new Drop(chance,[item],minimum,maximum);
        public static IItemDropRule OneFromOptions(int chance,params int[] items)=>new Drop(chance,items);
        public static IItemDropRule BossBag(int item)=>new Drop(1,[item],Bag:true);
    }
}
namespace Luxcinder.Content.Items.BOSS_Booty.FleshSacrificeFang {
    public class Bloodfang {} public class EvilBlood {} public class FleshCrystal {}
    public class BloodfangAxe {} public class BloodiedBoneBow {} public class BloodthirstyBlade {} public class WickedBloodDagger {}
    public class RotfangDagger {}
}
namespace Luxcinder.Content.Items.Mission { public sealed class Lostancientpendant { } }
namespace Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang {
    public class ModNPC { public virtual void ModifyNPCLoot(Terraria.GameContent.ItemDropRules.NPCLoot loot) {} }
    public partial class FleshSacrificedFang : ModNPC {}
}
