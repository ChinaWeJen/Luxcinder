// Minimal host for executing the real boss AI and packet serialization without graphics or a Terraria world.
// Production API signatures are checked separately by building the mod against the installed tModLoader.
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria.ModLoader;

namespace Terraria
{
    public static class Main
    {
        public const int maxNPCs = 100, maxPlayers = 4, maxProjectiles = 1000;
        public static int netMode, myPlayer;
        public static bool masterMode, expertMode;
        public static bool dedServ => netMode == Terraria.ID.NetmodeID.Server;
        public static NPC[] npc = new NPC[maxNPCs];
        public static Player[] player = new Player[maxPlayers];
        public static Projectile[] projectile = new Projectile[maxProjectiles];
        public static int[] npcFrameCount = new int[1024], projFrames = new int[1024];
        public static Random rand = new(1);
        public static Vector2 screenPosition;
        public static double GlobalTimeWrappedHourly;
        public static SpriteBatch spriteBatch;
        public static GameInstance instance = new();
        public static SamplerState DefaultSamplerState;
        public static RasterizerState Rasterizer;
        public static readonly ViewMatrix GameViewMatrix = new();
        public static void EntitySpriteDraw(Texture2D texture, Vector2 position, Rectangle? source,
            Color color, float rotation, Vector2 origin, float scale, SpriteEffects effects, float depth = 0f) { }
        public static void EntitySpriteDraw(Texture2D texture, Vector2 position, Rectangle? source,
            Color color, float rotation, Vector2 origin, Vector2 scale, SpriteEffects effects, float depth = 0f) { }
    }

    public sealed class ViewMatrix { public Matrix TransformationMatrix => Matrix.Identity; }
    public sealed class GameInstance { public GraphicsDevice GraphicsDevice; }

    public class Entity
    {
        public Vector2 position, velocity;
        public int width, height, whoAmI, type;
        public bool active = true;
        public Vector2 Size => new(width, height);
        public Vector2 Center { get => position + Size * 0.5f; set => position = value - Size * 0.5f; }
    }

    public sealed class Player : Entity { public bool dead; public int direction = 1; }

    public sealed class NPC : Entity
    {
        public float[] ai = new float[4], localAI = new float[4];
        public int direction = 1, spriteDirection = -1, realLife = -1;
        public Vector2 Bottom => position + new Vector2(width * 0.5f, height);
        public bool lavaImmune, netAlways;
        public float npcSlots;
        public ModNPC ModNPC;
        public float Opacity { get => 1f - alpha / 255f; set => alpha = (int)((1f - value) * 255f); }
        public Rectangle Hitbox => new((int)position.X, (int)position.Y, width, height);
        public struct HitModifiers { public void SetMaxDamage(int damage) { } }
        public int defDamage;
        public Vector2[] oldPos = new Vector2[16];
        public int target, life, lifeMax, defense, damage, alpha, aiStyle, timeLeft = 750;
        public float rotation, scale = 1f, value, knockBackResist;
        public bool noGravity, noTileCollide, boss, netUpdate, dontTakeDamage, behindTiles;
        public Terraria.Audio.SoundStyle HitSound, DeathSound;
        public Rectangle frame = new(0, 0, 126, 154);
        public bool HasValidTarget => target >= 0 && target < Main.maxPlayers && Main.player[target]?.active == true && !Main.player[target].dead;
        public void TargetClosest(bool faceTarget) => target = 0;
        public object GetSource_FromAI() => this;
        public object GetSource_Death() => this;
        public static bool AnyNPCs(int type) => Main.npc.Any(n => n?.active == true && n.type == type);
        public static NPC NewNPCDirect(object source, int x, int y, int type) => Main.npc[NewNPC(source, x, y, type)];
        public static void SetEventFlagCleared(ref bool flag, int id) => flag = true;
        public Color GetAlpha(Color color) => color * (1f - alpha / 255f);
        public void EncourageDespawn(int ticks) => timeLeft = Math.Min(timeLeft, ticks);
        public void checkDead() { if (ModNPC?.CheckDead() != false) active = false; }
        public static int NewNPC(object source, int x, int y, int type, int Start = 0, int Target = 0)
        {
            int slot = Array.FindIndex(Main.npc, n => n == null || !n.active);
            if (slot < 0) return Main.maxNPCs;
            ModNPC mod = ModContent.CreateNpc(type);
            NPC npc = mod.NPC;
            npc.type = type; npc.whoAmI = slot; npc.target = Target;
            mod.SetDefaults();
            npc.Center = new Vector2(x, y); npc.life = npc.lifeMax;
            Main.npc[slot] = npc;
            mod.OnSpawn(null);
            return slot;
        }
    }

    public sealed class Projectile : Entity
    {
        // The installed tModLoader API documents exactly three slots, including ai2.
        public float[] ai = new float[3], localAI = new float[3];
        public int owner, identity, damage, penetrate, timeLeft, aiStyle, alpha;
        public float light, scale = 1f;
        public Rectangle Hitbox => new((int)position.X, (int)position.Y, width, height);
        public bool Colliding(Rectangle own, Rectangle target) => ModProjectile?.Colliding(own, target) ?? own.Intersects(target);
        public float rotation;
        public Vector2[] oldPos = new Vector2[8];
        public float[] oldRot = new float[8];
        public bool hostile, friendly, tileCollide, ignoreWater, hide, netUpdate;
        public ModProjectile ModProjectile;
        public void Kill() => active = false;
        public object GetSource_FromAI() => this;
        public static int NewProjectile(object source, Vector2 position, Vector2 velocity,
            int type, int damage, float knockBack, int owner, float ai0 = 0f, float ai1 = 0f, float ai2 = 0f)
        {
            int slot = Array.FindIndex(Main.projectile, p => p == null || !p.active);
            if (slot < 0) return Main.maxProjectiles;
            ModProjectile mod = ModContent.CreateProjectile(type);
            Projectile body = mod.Projectile;
            body.type = type;
            body.identity = NextIdentity++;
            body.whoAmI = slot;
            body.owner = owner;
            mod.SetDefaults();
            body.Center = position;
            body.velocity = velocity;
            body.damage = damage;
            body.ai[0] = ai0; body.ai[1] = ai1; body.ai[2] = ai2;
            Main.projectile[slot] = body;
            return slot;
        }
        private static int NextIdentity;
    }

    public sealed class Dust
    {
        public bool noGravity;
        public Vector2 velocity;
        public static Dust NewDustDirect(Vector2 position, int width, int height, int type,
            float speedX, float speedY, int alpha, Color color, float scale) => new() { velocity = new(speedX, speedY) };
        public static Dust NewDustPerfect(Vector2 position, int type, Vector2 velocity,
            int alpha = 0, Color color = default, float Scale = 1f) => new() { velocity = velocity };
    }

    public class Item
    {
        public static int buyPrice(int gold = 0, int silver = 0) => gold * 10000 + silver * 100;
        public static int buyPrice(int platinum, int gold, int silver, int copper) => platinum * 1000000 + gold * 10000 + silver * 100 + copper;
    }
    public static class CombatText { public static void NewText(Rectangle area, Color color, string text, bool dramatic) { } }
    public static class Lighting
    {
        public static void AddLight(Vector2 position, float r, float g, float b) { }
        public static void AddLight(Vector2 position, Vector3 color) { }
    }
    public static class Collision
    {
        public static Func<Vector2, int, int, bool> SolidQuery = (_, _, _) => false;
        public static bool SolidCollision(Vector2 position, int width, int height) => SolidQuery(position, width, height);
        public static bool CheckAABBvLineCollision(Vector2 position, Vector2 size, Vector2 start, Vector2 end, float width, ref float point) => false;
    }
    public static class Extensions
    {
        public static float ToRotation(this Vector2 value) => MathF.Atan2(value.Y, value.X);
        public static Vector2 ToRotationVector2(this float value) => new(MathF.Cos(value), MathF.Sin(value));
        public static Vector2 RotatedBy(this Vector2 value, double angle)
            => new((float)(value.X * Math.Cos(angle) - value.Y * Math.Sin(angle)), (float)(value.X * Math.Sin(angle) + value.Y * Math.Cos(angle)));
        public static Vector2 RotatedByRandom(this Vector2 value, double angle) => value.RotatedBy((Main.rand.NextDouble() - 0.5d) * angle * 2d);
        public static Vector2 SafeNormalize(this Vector2 value, Vector2 fallback)
            => value.LengthSquared() > 1e-10f ? Vector2.Normalize(value) : fallback;
        public static Vector2 Size(this Rectangle value) => new(value.Width, value.Height);
        public static Vector2 TopLeft(this Rectangle value) => new(value.X, value.Y);
        public static Rectangle Frame(this Texture2D value, int columns = 1, int rows = 1, int x = 0, int y = 0) => new(x * value.Width / columns, y * value.Height / rows, value.Width / columns, value.Height / rows);
        public static Vector2 Size(this Texture2D value) => new(value.Width, value.Height);
        public static Vector3 ToVector3(this Color value) => new(value.R / 255f, value.G / 255f, value.B / 255f);
        public static bool NextBool(this Random random, int denominator = 2) => random.Next(denominator) == 0;
        public static float NextFloat(this Random random, float min, float max) => min + (max - min) * random.NextSingle();
        public static float NextFloat(this Random random, float max) => random.NextSingle() * max;
        public static Vector2 NextVector2Unit(this Random random) => (random.NextSingle() * MathHelper.TwoPi).ToRotationVector2();
        public static Vector2 NextVector2CircularEdge(this Random random, float x, float y) => random.NextVector2Unit() * new Vector2(x, y);
        public static Vector2 NextVector2Circular(this Random random, float x, float y) => random.NextVector2Unit() * new Vector2(x, y);
    }
}

namespace Terraria.ID
{
    public static class ImmunityCooldownID { public const int Bosses = 1; }
    public static class NetmodeID { public const int SinglePlayer = 0, MultiplayerClient = 1, Server = 2; }
    public static class DustID { public const int GoldFlame = 1, PurpleTorch = 2, IceTorch = 3, Dirt = 4, Enchanted_Gold = 5; }
    public static class MessageID { public const int SyncNPC = 23, WorldData = 7; }
    public static class NPCID { public static class Sets { public static int[] TrailCacheLength = new int[1024], TrailingMode = new int[1024]; } }
    public static class ProjectileID
    {
        public static class Sets { public static int[] TrailCacheLength = new int[1024], TrailingMode = new int[1024]; }
    }
    public static class SoundID
    {
        public static readonly Terraria.Audio.SoundStyle NPCHit1 = new("hit"), NPCDeath1 = new("death"),
            NPCHit4 = new("hit4"), NPCDeath7 = new("death7"), NPCDeath14 = new("death14"), Item12 = new("item12"), Item14 = new("item14"), Item15 = new("item15"), Item30 = new("item30"), Roar = new("roar");
    }
}

namespace Terraria.Audio
{
    public enum SoundLimitBehavior { IgnoreNew, ReplaceOldest }
    public readonly record struct SoundStyle(string Path)
    {
        public float Volume { get; init; }
        public float Pitch { get; init; }
        public float PitchVariance { get; init; }
        public int MaxInstances { get; init; }
        public SoundLimitBehavior SoundLimitBehavior { get; init; }
    }
    public static class SoundEngine { public static void PlaySound(SoundStyle sound, Vector2 position) { } }
}

namespace Terraria.GameContent
{
    public sealed class Asset<T> { public T Value => default; }
    public static class TextureAssets
    {
        public static Asset<Texture2D>[] Npc = new Asset<Texture2D>[1024], Projectile = new Asset<Texture2D>[1024];
        public static Asset<Texture2D> MagicPixel = new();
    }
}

namespace Terraria.ModLoader
{
    public struct MultipliableFloat { }
    public class Mod { }
    public abstract class ModNPC
    {
        protected ModNPC() => NPC.ModNPC = this;
        public NPC NPC { get; } = new();
        public Mod Mod { get; } = new();
        public int Music;
        public int Type => NPC.type;
        public virtual string Texture => "";
        public virtual bool IsLoadingEnabled(Mod mod) => true;
        public virtual void SetStaticDefaults() { }
        public virtual void SetDefaults() { }
        public virtual void AI() { }
        public virtual void OnSpawn(Terraria.DataStructures.IEntitySource source) { }
        public virtual void ApplyDifficultyAndPlayerScaling(int count, float balance, float adjustment) { }
        public virtual bool CheckActive() => true;
        public virtual bool? CanCollideWithPlayerMeleeAttack(Player player, Item item, Rectangle hitbox) => null;
        public virtual bool? CanBeHitByProjectile(Projectile projectile) => null;
        public virtual void FindFrame(int frameHeight) { }
        public virtual void OnKill() { }
        public virtual void ModifyNPCLoot(Terraria.GameContent.ItemDropRules.NPCLoot loot) { }
        public virtual bool CanHitPlayer(Player target, ref int cooldownSlot) => true;
        public virtual bool ModifyCollisionData(Rectangle victim, ref int cooldown, ref MultipliableFloat multiplier, ref Rectangle hitbox) => true;
        public virtual bool CheckDead() => true;
        public virtual void ModifyIncomingHit(ref NPC.HitModifiers modifiers) { }
        public virtual bool? DrawHealthBar(byte position, ref float scale, ref Vector2 screen) => null;
        public virtual void SendExtraAI(BinaryWriter writer) { }
        public virtual void ReceiveExtraAI(BinaryReader reader) { }
        public virtual bool PreDraw(SpriteBatch batch, Vector2 screenPos, Color color) => true;
    }
    public abstract class ModProjectile
    {
        protected ModProjectile() => Projectile.ModProjectile = this;
        public Projectile Projectile { get; } = new();
        public int Type => Projectile.type;
        public virtual string Texture => "";
        public virtual void SetStaticDefaults() { }
        public virtual void SetDefaults() { }
        public virtual void AI() { }
        public virtual bool OnTileCollide(Vector2 oldVelocity) => true;
        public virtual void OnKill(int timeLeft) { }
        public virtual Color? GetAlpha(Color color) => null;
        public virtual bool ShouldUpdatePosition() => true;
        public int CooldownSlot { get; set; } = -1;
        public virtual bool? CanDamage() => null;
        public virtual bool CanHitPlayer(Player target) => true;
        public virtual bool? Colliding(Rectangle hitbox, Rectangle target) => null;
        public virtual bool PreDraw(ref Color color) => true;
        public virtual void SendExtraAI(BinaryWriter writer) { }
        public virtual void ReceiveExtraAI(BinaryReader reader) { }
    }
    public static class MusicLoader { public static int GetMusicSlot(Mod mod, string path) => 0; }
    public static class ModContent
    {
        private static readonly Dictionary<Type, int> Types = new();
        private static int Id(Type type)
        {
            if (!Types.TryGetValue(type, out int id)) Types[type] = id = Types.Count + 1;
            return id;
        }
        public static int NPCType<T>() => Id(typeof(T));
        public static int ItemType<T>() => Id(typeof(T));
        public static int ProjectileType<T>() => Id(typeof(T));
        public static ModNPC CreateNpc(int id)
            => (ModNPC)Activator.CreateInstance(Types.Single(pair => pair.Value == id).Key, true);
        public static ModProjectile CreateProjectile(int id)
            => (ModProjectile)Activator.CreateInstance(Types.Single(pair => pair.Value == id).Key);
        public static Terraria.GameContent.Asset<T> Request<T>(string path) => new();
    }
}

namespace Terraria.ModLoader.IO
{
    public static class BinaryExtensions
    {
        public static void WriteVector2(this BinaryWriter writer, Vector2 value) { writer.Write(value.X); writer.Write(value.Y); }
        public static Vector2 ReadVector2(this BinaryReader reader) => new(reader.ReadSingle(), reader.ReadSingle());
    }
}

namespace Luxcinder.Common.Graphics { public static class TextureCache { public static Texture2D Get(string path) => null; } }
namespace Luxcinder.Assets.Register { public static class LuxShader { public static Microsoft.Xna.Framework.Graphics.Effect FrostThunderPillar => null; } }
namespace Luxcinder.Content.Projectiles.Mission
{
    public class IceRiftPortalFx : ModProjectile
    {
        public override void SetDefaults()
        {
            Projectile.width = 112;
            Projectile.height = 112;
            Projectile.aiStyle = -1;
            Projectile.tileCollide = false;
            Projectile.friendly = false;
            Projectile.hostile = false;
            Projectile.damage = 0;
            Projectile.penetrate = -1;
            Projectile.timeLeft = 100;
        }

        public const int ClosingFadeTicks = 40;

        public override void AI()
        {
            Projectile.localAI[0]++;
            if (Projectile.ai[0] == 1f)
            {
                if (Projectile.localAI[0] >= 50)
                    Projectile.active = false;
                return;
            }
            if (Projectile.ai[0] == 2f)
            {
                Projectile.localAI[1]++;
                if (Projectile.localAI[1] >= ClosingFadeTicks)
                    Projectile.active = false;
                return;
            }
            int full = 106 + (int)Projectile.ai[2];
            if (Projectile.localAI[0] >= full)
                Projectile.active = false;
        }
    }
}
namespace Luxcinder.Content.World { public static class LuxcinderWorld { public static bool downedLightEclipseEye; } }
namespace Luxcinder { public static class LuxcinderWorld { public static bool downedGoddessDimLight, downedLightEclipseEye, downedSolarChariot; } }
namespace Luxcinder.Content.Items.Mission { public class FrozenTear { } }
namespace Luxcinder.Content.Items.BOSS_Booty.GoddessDimLightItem { public class GoddessDimLightTreasureChest { } }
namespace Luxcinder.Content.Items.BOSS_Booty.LightEclipseEye { public class LightEclipseEyeTreasureChest { } }
namespace Terraria.Localization { public static class Language { public static string GetTextValue(string key) => key; } }
namespace Terraria.GameContent.ItemDropRules
{
    public class NPCLoot { public void Add(object rule) { } }
    public static class ItemDropRule { public static object Common(int type) => new(); public static object MasterModeDropOnAllPlayers(int type, int minNumber) => new(); }
}
namespace Terraria.ModLoader { [AttributeUsage(AttributeTargets.Class)] public class AutoloadBossHeadAttribute : Attribute { } }

namespace Terraria.DataStructures { public interface IEntitySource { } }
namespace Terraria { public static class NetMessage { public static void SendData(int id, int a = -1, int b = -1, object text = null, int number = 0) { } } }
namespace Luxcinder.Content.Effects { public static class ScreenShakeSystem { public static void ShakeAt(Microsoft.Xna.Framework.Vector2 center, float power, float distance) { } } }
