using Microsoft.Xna.Framework;

namespace Terraria
{
    public static class Utils { public static Vector2 ToVector2(this Point p) => new(p.X, p.Y); }
    public static class Collision
    {
        public static bool Blocked;
        public static bool SolidCollision(Vector2 at, int width, int height) => Blocked;
        public static bool CanHitLine(Vector2 at, int width, int height, Vector2 to, int toWidth, int toHeight) => !Blocked;
    }
    public static class NetMessage { public static int Count; public static void SendData(int id, int number = 0) => Count++; }
    public sealed class NPC
    {
        public bool active, netUpdate;
        public int type, target, whoAmI;
        public Vector2 Center;
        public object ModNPC;
        public static int NewNPC(DataStructures.IEntitySource source, int x, int y, int type, float ai1, int Target)
        {
            if (Main.netMode == ID.NetmodeID.MultiplayerClient) throw new Exception("Client attempted resident spawn");
            for (int i = 0; i < Main.maxNPCs; i++) if (!Main.npc[i].active)
            {
                Main.npc[i] = new NPC { active = true, whoAmI = i, type = type, target = Target, Center = new(x, y) };
                Main.npc[i].ModNPC = new global::Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang.FleshSacrificedFang();
                return i;
            }
            return Main.maxNPCs;
        }
    }
}
namespace Terraria.ID
{
    public static class NetmodeID { public const int SinglePlayer = 0, MultiplayerClient = 1, Server = 2; }
    public static class MessageID { public const int SyncNPC = 23; }
}
namespace Terraria.DataStructures
{
    public interface IEntitySource { }
    public sealed class EntitySource_Misc(string context) : IEntitySource { public string Context => context; }
}
namespace Terraria.ModLoader { public static class ModContent { public static int NPCType<T>() => 1; } }
namespace Luxcinder { public static class LuxcinderWorld { public static bool downedFleshSacrificedFang; } }
namespace Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang
{
    internal enum FangMode { Fight, Pose, Crawl, Nest, Awakening }
    public sealed class FleshSacrificedFang
    {
        private FangMode mode;
        internal bool IsNestDormant => mode == FangMode.Nest;
        internal bool IsNestPassive => mode is FangMode.Nest or FangMode.Awakening;
        internal void SetMode(FangMode value) => mode = value;
    }
}
