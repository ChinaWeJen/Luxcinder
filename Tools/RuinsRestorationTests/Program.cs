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

var books = new RuinsBookRecoverySystem();
void CheckBooks()
{
    Game.GameUpdateCount += RuinsBookRecoverySystem.CheckInterval;
    books.PostUpdateWorld();
}

Item book = Game.item[0];
Vector2 original = book.Center;
Game.Camera.ScaledPosition = original - new Vector2(200, 200);
CheckBooks();
Check(book.Center == original, "an uncollected book remains in the ruin while visible");

Game.Camera.ScaledPosition += new Vector2(0, 900);
CheckBooks();
Vector2 returned = book.Center;
Check(returned.X > 2500 && returned.Y > 2500 && Item.SpawnCount == 1,
    "leaving sight moves the original book to the portal instead of creating a second copy");
CheckBooks();
Check(book.Center == returned && Item.SpawnCount == 1, "book waits at the portal while off screen");

book.ModItem.OnPickup(p);
book.Center += new Vector2(160, 0);
CheckBooks();
Check(book.Center == returned, "a fresh drop near the portal still follows the visibility rule");

p.inventory = new[] { book };
Game.item[0] = new Item();
CheckBooks();
CheckBooks();
Check(Item.SpawnCount == 1, "a book in a player's inventory suppresses recovery");

p.inventory = Array.Empty<Item>();
var bookSave = new TagCompound();
RuinsRestorationWorldSystem.MarkRewardClaimed(book.type); // Older saves marked books claimed on pickup.
world.SaveWorldData(bookSave);
world.OnWorldLoad();
world.LoadWorldData(bookSave);
books.ClearWorld();
CheckBooks();
CheckBooks();
Check(Game.item[0].Center == returned && Item.SpawnCount == 2,
    "lost book from a legacy claimed save reappears at the portal");

Game.item[0] = new Item();
Luxcinder.Content.NPCs.TownNPCs.Rania.RaniaHelpBooksTurnIn.TurnedIn = RuinsSiteId.SpeechlessSeaRuins;
CheckBooks();
CheckBooks();
Check(Item.SpawnCount == 2, "a delivered book never reappears");
Luxcinder.Content.NPCs.TownNPCs.Rania.RaniaHelpBooksTurnIn.TurnedIn = null;

p = Reset(RuinsSiteId.AncientRomanGate, NetmodeID.Server);
Check(RuinsRestorationWorldSystem.TryBeginNearest(p), "server can begin a book restoration");
for (int i = 0; i < RuinsRestorationWorldSystem.RewardReleaseTicks; i++) world.PostUpdateWorld();
book = Game.item[0];
original = book.Center;
Player observer = Game.player[0];
observer.active = true;
observer.Center = original;
p.Center = original + new Vector2(2200, 0);
void ReportView(Player player, Rectangle view)
{
    using var stream = new MemoryStream();
    using var writer = new BinaryWriter(stream);
    writer.Write(view.X); writer.Write(view.Y); writer.Write(view.Width); writer.Write(view.Height);
    stream.Position = 0;
    using var reader = new BinaryReader(stream);
    RuinsBookViewPlayer.Receive(reader, player.whoAmI);
}
ReportView(p, new Rectangle(2500, 400, 800, 600));
ReportView(observer, new Rectangle((int)original.X - 200, (int)original.Y - 200, 800, 600));
CheckBooks();
Check(book.Center == original, "a second player's view keeps a multiplayer book in place");
observer.Center += new Vector2(450, 0);
ReportView(observer, new Rectangle((int)original.X + 50, (int)original.Y - 200, 800, 600));
CheckBooks();
Check(book.Center != original && Item.SpawnCount == 1 && NetMessage.Sent.Contains(MessageID.SyncItem),
    "server moves and synchronizes the book when everyone's camera moves away");

book.ModItem.OnPickup(observer);
observer.inventory = new[] { book };
Game.item[0] = new Item();
CheckBooks();
observer.active = false;
for (int i = 0; i < 10; i++) CheckBooks();
Check(Item.SpawnCount == 1, "a teammate staying online does not duplicate a book during a short disconnect");
observer.active = true;
CheckBooks();
Check(Item.SpawnCount == 1 && RuinsBookRecoverySystem.IsCurrent(RuinsSiteId.AncientRomanGate, book, book.type),
    "reconnecting with the original keeps it valid");

var issues = new TagCompound();
books.SaveWorldData(issues);
books.ClearWorld();
books.LoadWorldData(issues);
Check(RuinsBookRecoverySystem.IsCurrent(RuinsSiteId.AncientRomanGate, book, book.type),
    "saving and reopening the world keeps the carried book's identity");

observer.active = false;
for (int i = 0; i < RuinsBookRecoverySystem.ReconnectGraceChecks + 2; i++) CheckBooks();
Check(Item.SpawnCount == 2 && RuinsBookRecoverySystem.IsCurrent(RuinsSiteId.AncientRomanGate, Game.item[0], book.type),
    "a book held by a long-absent player is reissued at the portal");
observer.active = true;
Check(!RuinsBookRecoverySystem.IsCurrent(RuinsSiteId.AncientRomanGate, book, book.type),
    "a returning older copy cannot complete the task");
Game.myPlayer = observer.whoAmI;
book.ModItem.UpdateInventory(observer);
Check(book.stack == 0, "the expired older copy is removed from the returning player's local inventory");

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
