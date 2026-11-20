using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using BossNPC = Luxcinder.Content.NPCs.Bosses.AquariusMirus.AquariusMirus;

namespace Luxcinder.Content.Tiles.Building.StoryRuins;

public sealed class RuinsEncounterStateSystem : ModSystem
{
    private readonly record struct Site(RuinsSiteId Id, Point Position);
    private readonly record struct Encounter(Site Site, int Age);
    private static readonly HashSet<Site> Completed = new();
    private static readonly Dictionary<int, Encounter> Active = new();
    public const int FocusFadeTicks = 180;

    public static bool IsCompleted(RuinsSiteId id, Point position) => Completed.Contains(new Site(id, position));

    internal static void Begin(RuinsSiteId id, Point position, int npcIndex)
        => Active[npcIndex] = new Encounter(new Site(id, position), 0);

    internal static bool Complete(int npcIndex)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Active.Remove(npcIndex, out Encounter encounter))
            return false;
        Completed.Add(encounter.Site);
        Sync();
        return true;
    }

    internal static float Atmosphere(RuinsSiteId id, Point position, ref Rectangle focus)
    {
        Site site = new(id, position);
        if (Completed.Contains(site)) return 0;
        foreach (var pair in Active)
        {
            if (pair.Value.Site != site) continue;
            NPC boss = Main.npc[pair.Key];
            // Keep the building suppressed until the authority confirms how the encounter ended.
            if (boss.active && boss.ModNPC is BossNPC)
            {
                focus = boss.Hitbox;
                focus.Inflate(80, 80);
            }
            return 1 - MathHelper.SmoothStep(0, 1, MathHelper.Clamp(pair.Value.Age / (float)FocusFadeTicks, 0, 1));
        }
        return 1;
    }

    public override void PostUpdateNPCs()
    {
        foreach (int index in Active.Keys.ToArray())
        {
            NPC npc = Main.npc[index];
            if (Main.netMode != NetmodeID.MultiplayerClient && (!npc.active || npc.ModNPC is not BossNPC))
            {
                Active.Remove(index);
                Sync();
            }
            else
                Active[index] = Active[index] with { Age = Math.Min(FocusFadeTicks, Active[index].Age + 1) };
        }
    }

    public override void ClearWorld() { Completed.Clear(); Active.Clear(); }
    public override void OnWorldUnload() => ClearWorld();
    public override void SaveWorldData(TagCompound tag)
        => tag["RuinsEncounterVictories"] = Completed.Select(s => new TagCompound
            { ["Id"] = (int)s.Id, ["X"] = s.Position.X, ["Y"] = s.Position.Y }).ToList();
    public override void LoadWorldData(TagCompound tag)
    {
        ClearWorld();
        foreach (TagCompound entry in tag.GetList<TagCompound>("RuinsEncounterVictories"))
        {
            RuinsSiteId id = (RuinsSiteId)entry.GetInt("Id");
            Point position = new(entry.GetInt("X"), entry.GetInt("Y"));
            if (RuinsBuildingShared.RestorationSites.Contains(id) && WorldGen.InWorld(position.X, position.Y, 1))
                Completed.Add(new Site(id, position));
        }
    }
    private static void WriteSite(BinaryWriter writer, Site site)
    { writer.Write((byte)site.Id); writer.Write(site.Position.X); writer.Write(site.Position.Y); }
    private static Site ReadSite(BinaryReader reader)
        => new((RuinsSiteId)reader.ReadByte(), new Point(reader.ReadInt32(), reader.ReadInt32()));
    public override void NetSend(BinaryWriter writer)
    {
        writer.Write(Completed.Count);
        foreach (Site site in Completed) WriteSite(writer, site);
        writer.Write(Active.Count);
        foreach (var pair in Active)
        { writer.Write(pair.Key); WriteSite(writer, pair.Value.Site); writer.Write(pair.Value.Age); }
    }
    public override void NetReceive(BinaryReader reader)
    {
        ClearWorld();
        int count = reader.ReadInt32();
        for (int i = 0; i < count; i++) Completed.Add(ReadSite(reader));
        count = reader.ReadInt32();
        for (int i = 0; i < count; i++)
        { int index = reader.ReadInt32(); Site site = ReadSite(reader); int age = reader.ReadInt32();
            if ((uint)index < Main.maxNPCs) Active[index] = new Encounter(site, age); }
    }
    private static void Sync()
    { if (Main.netMode == NetmodeID.Server) NetMessage.SendData(MessageID.WorldData); }
}
