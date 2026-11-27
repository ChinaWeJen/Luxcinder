using Luxcinder;
using Luxcinder.Content.Tiles.Building.StoryRuins;
using Luxcinder.Content.MainDialogueSystem.UI;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Boss = Luxcinder.Content.NPCs.Bosses.AquariusMirus.AquariusMirus;
using Game = Terraria.Main;

int checks = 0;
void Check(bool condition, string name)
{
    if (!condition) throw new Exception(name);
    checks++;
    Console.WriteLine("PASS " + name);
}
var world = new RuinsRestorationWorldSystem();
Point topLeft = new(40, 60);
Player Reset(RuinsSiteId id = RuinsSiteId.SpeechlessSeaRuins, int netMode = NetmodeID.SinglePlayer)
{
    Game.netMode = netMode;
    Game.npc = Enumerable.Range(0, 20).Select(i => new NPC { whoAmI = i }).ToArray();
    Game.player = Enumerable.Range(0, 4).Select(i => new Player { whoAmI = i }).ToArray();
    Game.item = Enumerable.Range(0, 20).Select(_ => new Item()).ToArray();
    NPC.SpawnCount = Item.SpawnCount = PlayerOptionSpeechPopupSystem.Count = 0;
    ModPacket.Sent.Clear(); NetMessage.Sent.Clear(); ModContent.BossAvailable = true;
    LuxcinderWorld.downedAquariusMirus = false;
    world.OnWorldLoad();
    new RuinsEncounterStateSystem().ClearWorld();
    RuinsSiteInfo info = RuinsBuildingShared.GetInfo(id);
    Game.tile[topLeft.X, topLeft.Y] = new Tile { HasTile = true, TileType = info.TileType };
    RuinsRestorationWorldSystem.RegisterGeneratedSite(id, topLeft);
    Player player = Game.player[netMode == NetmodeID.Server ? 3 : 0];
    player.active = true;
    player.Center = new Vector2(topLeft.X * 16 + info.Width * 8, topLeft.Y * 16 + info.Height * 16);
    return player;
}
RuinsSiteState Sea()
{
    RuinsRestorationWorldSystem.TryGetSite(RuinsSiteId.SpeechlessSeaRuins, out var site);
    return site;
}

Player p = Reset();
Check(!RuinsRestorationWorldSystem.TryBeginNearest(p) && NPC.SpawnCount == 1,
    "first sea repair attempt summons the boss instead of restoring");
var boss = (Boss)Game.npc[0].ModNPC;
Check(boss.IntroOrigin == new Vector2((topLeft.X + 17) * 16, (topLeft.Y + 15) * 16 - 16)
    && Game.npc[0].target == p.whoAmI,
    "boss entrance is anchored to the ruin and targets the requesting player");
Check(Sea().Phase == RuinsRestorationPhase.Locked && Sea().Timer == 0 && Item.SpawnCount == 0,
    "blocked repair keeps the shroud and releases no reward");
Check(PlayerOptionSpeechPopupSystem.Count == 1 && PlayerOptionSpeechPopupSystem.LastPlayer == p.whoAmI
    && PlayerOptionSpeechPopupSystem.LastText.EndsWith("RestorationObscured"),
    "blocked repair uses the player's existing subtitle popup");
RuinsRestorationWorldSystem.TryBeginNearest(p);
Check(NPC.SpawnCount == 1 && PlayerOptionSpeechPopupSystem.Count == 2,
    "repeated repair attempts show feedback without duplicating a living boss");
boss.RetreatForTest(); Game.npc[0].active = false;
new RuinsEncounterStateSystem().PostUpdateNPCs();
Check(!LuxcinderWorld.downedAquariusMirus && !RuinsRestorationWorldSystem.TryBeginNearest(p)
    && NPC.SpawnCount == 2 && Sea().Phase == RuinsRestorationPhase.Locked,
    "retreat does not unlock repairs and a new attempt can summon another encounter");
boss = (Boss)Game.npc.First(n => n.active).ModNPC;
boss.OnKill();
Check(RuinsEncounterStateSystem.IsCompleted(RuinsSiteId.SpeechlessSeaRuins, topLeft)
    && Sea().Phase == RuinsRestorationPhase.Locked,
    "a real kill records site victory while leaving restoration to the player's next attempt");
Check(RuinsRestorationWorldSystem.TryBeginNearest(p) && Sea().Phase == RuinsRestorationPhase.Restoring
    && NPC.SpawnCount == 2,
    "after victory the ordinary restoration flow starts without another summon");
for (int i = 0; i < RuinsRestorationWorldSystem.RewardReleaseTicks; i++) world.PostUpdateWorld();
Check(Sea().Phase == RuinsRestorationPhase.RewardAvailable && Item.SpawnCount == 1,
    "unlocked restoration completes and releases its normal reward exactly once");

foreach (var id in new[] { RuinsSiteId.AncientRomanGate, RuinsSiteId.FateEntrustedStatue })
{
    p = Reset(id);
    Check(!RuinsEncounterSystem.TrySummon(p, topLeft.X, topLeft.Y)
        && RuinsRestorationWorldSystem.TryBeginNearest(p) && NPC.SpawnCount == 0
        && PlayerOptionSpeechPopupSystem.Count == 0,
        "other ruins retain their normal restoration without an Aquarius gate: " + id);
}
p = Reset(netMode: NetmodeID.Server);
Check(!RuinsRestorationWorldSystem.TryBeginNearest(p) && NPC.SpawnCount == 1
    && ModPacket.Sent.Count == 1 && ModPacket.Sent[0].ToClient == p.whoAmI
    && ModPacket.Sent[0].Bytes.SequenceEqual(new byte[] { 39 }) && PlayerOptionSpeechPopupSystem.Count == 0,
    "server owns the summon and sends a subtitle result only to the requesting client");
NetMessage.Sent.Clear();
((Boss)Game.npc[0].ModNPC).OnKill();
Check(RuinsEncounterStateSystem.IsCompleted(RuinsSiteId.SpeechlessSeaRuins, topLeft) && NetMessage.Sent.Contains(MessageID.WorldData),
    "server broadcasts the persistent site victory immediately after a kill");

p = Reset(netMode: NetmodeID.MultiplayerClient);
Check(!RuinsRestorationWorldSystem.TryBeginNearest(p) && NPC.SpawnCount == 0,
    "clients cannot execute restoration or spawn the boss locally");
new Boss().OnKill();
Check(!LuxcinderWorld.downedAquariusMirus, "clients cannot author the defeat flag");
RuinsEncounterSystem.ShowRestorationBlocked(p);
Check(PlayerOptionSpeechPopupSystem.Count == 1, "client result displays the player's subtitle");

p = Reset(); p.Center = new Vector2(10000, 10000);
Check(!RuinsRestorationWorldSystem.TryBeginNearest(p) && NPC.SpawnCount == 0
    && PlayerOptionSpeechPopupSystem.Count == 0,
    "remote repair attempts cannot start an encounter or emit a nearby-site subtitle");
p = Reset(); ModContent.BossAvailable = false;
Check(!RuinsRestorationWorldSystem.TryBeginNearest(p) && Sea().Phase == RuinsRestorationPhase.Locked
    && PlayerOptionSpeechPopupSystem.Count == 1,
    "an unavailable boss never bypasses the restoration gate");
p = Reset();
new RuinsEncounterStateSystem().LoadWorldData(new TagCompound
{
    ["RuinsEncounterVictories"] = new List<TagCompound>
    {
        new() { ["Id"] = (int)RuinsSiteId.SpeechlessSeaRuins, ["X"] = topLeft.X, ["Y"] = topLeft.Y },
    },
});
Check(!RuinsEncounterSystem.TrySummon(p, topLeft.X, topLeft.Y)
    && RuinsRestorationWorldSystem.TryBeginNearest(p) && NPC.SpawnCount == 0,
    "a previously defeated boss does not return when repairing the ruin");

p = Reset();
Point gateLocation = new(95, 70);
Game.tile[gateLocation.X, gateLocation.Y] = new Tile
    { HasTile = true, TileType = RuinsBuildingShared.GetInfo(RuinsSiteId.AncientRomanGate).TileType };
Vector2 repairOrigin = new(640, 940);
world.LoadWorldData(new TagCompound
{
    ["RuinsRestorationVpX"] = topLeft.X, ["RuinsRestorationVpY"] = topLeft.Y,
    ["RuinsRestorationVpPhase"] = (byte)RuinsRestorationPhase.RewardClaimed,
    ["RuinsRestorationOlderObfuscatedNameX"] = gateLocation.X,
    ["RuinsRestorationOlderObfuscatedNameY"] = gateLocation.Y,
    ["RuinsRestorationOlderObfuscatedNamePhase"] = (byte)RuinsRestorationPhase.Restoring,
    ["RuinsRestorationOlderObfuscatedNameTimer"] = 83,
    ["RuinsRestorationOlderObfuscatedNameRepairOrigin"] = repairOrigin,
    ["RuinsRestorationVPX"] = 220, ["RuinsRestorationVPY"] = 220,
    ["RuinsRestorationVPPhase"] = (byte)RuinsRestorationPhase.RewardClaimed,
});
Check(Sea().Phase == RuinsRestorationPhase.RewardClaimed && Sea().TopLeft == topLeft,
    "obfuscated saves preserve a claimed reward at the matching placed ruin");
Check(RuinsRestorationWorldSystem.TryGetSite(RuinsSiteId.AncientRomanGate, out var gate)
    && gate.Phase == RuinsRestorationPhase.Restoring && gate.Timer == 83 && gate.RepairOrigin == repairOrigin,
    "other legacy names preserve restoration timers and origins by tile identity");
Check(!RuinsRestorationWorldSystem.TryGetSite(RuinsSiteId.FateEntrustedStatue, out _),
    "legacy coordinates without a matching ruin do not inherit a claimed reward");

TagCompound migrated = new();
world.SaveWorldData(migrated);
Check(migrated.ContainsKey("RuinsRestorationSpeechlessSeaRuinsX") &&
    migrated.ContainsKey("RuinsRestorationAncientRomanGateX") &&
    !migrated.ContainsKey("RuinsRestorationVpX"), "resaved ruins use only stable keys");
world.LoadWorldData(migrated);
Check(Sea().Phase == RuinsRestorationPhase.RewardClaimed
    && RuinsRestorationWorldSystem.TryGetSite(RuinsSiteId.AncientRomanGate, out var reloadedGate)
    && reloadedGate == gate, "migration is stable after a second save and reload");

Console.WriteLine($"{checks} ruins restoration regression checks passed.");
