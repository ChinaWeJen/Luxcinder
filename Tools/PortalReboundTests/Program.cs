using System.IO;
using Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
static void Tick(Player player, int count = 1)
{
    var state = player.GetModPlayer<PortalReboundPlayer>();
    for (int i = 0; i < count; i++)
    { Main.GameUpdateCount++; state.SetControls(); state.PreUpdateMovement(); player.Center += player.velocity; state.PostUpdate(); }
}
static Player Fresh(int mode = 0)
{
    Main.netMode = mode; Main.GameUpdateCount = 0; Main.dayTime = true;
    Main.player = Enumerable.Range(0, Main.maxPlayers).Select(i => new Player { whoAmI = i, name = "Player" + i }).ToArray();
    Collision.Blocked = _ => false; AncientDeepLightPortalShared.Valid = true;
    AncientDeepLightPortalActivationSystem.Animating = false; Luxcinder.LuxcinderWorld.ancientDeepLightPortalActivated = true;
    ModContent.GetInstance<PortalReboundSystem>().OnWorldLoad(); ModPacket.Sent.Clear();
    return Main.player[0];
}
static void Packet(byte[] bytes)
{ using var reader = new BinaryReader(new MemoryStream(bytes)); reader.ReadByte(); PortalReboundPlayer.Receive(reader); }
Point portal = new(20, 30);
Vector2 center = AncientDeepLightPortalShared.GetApertureWorldCenter(portal);
var ledger = new PortalReboundDailyLedger(); ledger.ObserveClock(true);
Check(ledger.TryUse("a") && !ledger.TryUse("a") && ledger.TryUse("b"), "Daily use must be individual");
ledger.ObserveClock(false); Check(!ledger.TryUse("a"), "Sunset renewed charge");
var saved = ledger.Used.ToArray(); ledger.Restore(saved); ledger.ObserveClock(false);
Check(!ledger.TryUse("a"), "Reload renewed charge"); ledger.ObserveClock(true);
Check(ledger.TryUse("a"), "Dawn failed to renew charge");
Check(PortalReboundRules.CrossesCore(-30, 0, -20, 0, 10, 21, 0, 0), "Normal approach missed");
Check(!PortalReboundRules.CrossesCore(-20, 0, -30, 0, 10, 21, 0, 0), "Reverse crossing caught");
Check(!PortalReboundRules.CrossesCore(-30, 0, -30, 0, 10, 21, 0, 0), "Stationary player caught");
Check(!PortalReboundRules.CrossesCore(-90, 0, 5, 0, 10, 21, 0, 0), "Teleport caught");
Check(!PortalReboundRules.CrossesCore(-30, -160, -20, -160, 10, 21, 0, 0), "Above-aperture crossing caught");
Console.WriteLine("PASS: directional swept contact; per-player day ledger; sunset/reload/dawn.");

Player player = Fresh(); var state = player.GetModPlayer<PortalReboundPlayer>();
player.Center = center + new Vector2(-35, 100); player.velocity = new(5, 0); Tick(player, 2);
Check(state.Holding, "Walking did not catch player");
Vector2 before = player.Center; Tick(player, 15);
Check(Math.Abs(player.Center.X - before.X) <= 1.1f && player.Center.Y == before.Y && player.velocity == Vector2.Zero,
    "Hold moved away from contact instead of remaining against the membrane");
while (state.Holding) Tick(player);
Check(player.velocity.X < -23 && player.velocity.Y < -9 && player.noFallDmg, "Release lacked impulse or protection");
Check(PortalReboundSystem.Membrane(portal).W > 0, "Material did not receive release ripple");
Tick(player, 20); Check(Math.Abs(player.fullRotation) > 0, "Launch pose missing");
Tick(player, 20); Check(player.fullRotation == 0, "Pose not restored");
player.velocity = Vector2.Zero; Tick(player, 60); Check(!state.Active, "Grounded recovery retained control lease");
player.Center = center + new Vector2(-35, 100); player.velocity = new(5, 0); Tick(player, 2);
Check(!state.Active, "Second attempt same day caught player");
var worldSave = new TagCompound(); var system = ModContent.GetInstance<PortalReboundSystem>(); system.SaveWorldData(worldSave);
system.OnWorldUnload(); system.LoadWorldData(worldSave);
state.OnEnterWorld();
player.Center = center + new Vector2(-35, 100); Tick(player, 2); Check(!state.Active, "Reload bypassed cooldown");
Main.dayTime = false; system.PostUpdateTime(); Main.dayTime = true; system.PostUpdateTime();
player.Center = center + new Vector2(-35, 100); Tick(player, 2); Check(state.Holding, "Next day did not permit contact");
Console.WriteLine("PASS: actual player capture, material pulse, launch, pose recovery, saved cooldown.");

foreach (string scenario in new[] { "closed", "opening", "solid", "mounted" })
{
    player = Fresh(); state = player.GetModPlayer<PortalReboundPlayer>();
    if (scenario == "closed") Luxcinder.LuxcinderWorld.ancientDeepLightPortalActivated = false;
    if (scenario == "opening") AncientDeepLightPortalActivationSystem.Animating = true;
    if (scenario == "solid") Collision.Blocked = _ => true;
    if (scenario == "mounted") player.mount.Active = true;
    player.Center = center + new Vector2(-35, 100); player.velocity = new(5, 0); Tick(player, 2);
    Check(!state.Active, scenario + " allowed capture");
}
player = Fresh(); state = player.GetModPlayer<PortalReboundPlayer>();
player.Center = center; state.Begin(1, portal, center, center, center, 0); Tick(player, 12);
AncientDeepLightPortalShared.Valid = false; Tick(player);
Check(!state.Active && player.fullRotation == 0, "Deleted source left capture or pose");
Console.WriteLine("PASS: closed/opening/solid/mounted gates; source removal releases player.");

player = Fresh(NetmodeID.MultiplayerClient); state = player.GetModPlayer<PortalReboundPlayer>();
player.Center = center + new Vector2(-35, 100); player.velocity = new(5, 0); Tick(player, 2);
Check(!state.Active, "Client originated authoritative capture");
player = Fresh(NetmodeID.Server); state = player.GetModPlayer<PortalReboundPlayer>();
player.Center = center + new Vector2(-35, 100); player.velocity = new(5, 0); Tick(player, 2);
Check(state.Holding && ModPacket.Sent.Count == 1, "Server did not publish capture");
byte[] capture = ModPacket.Sent[0];
Vector2 replicatedContact = state.Contact, replicatedAnchor = state.Anchor;
while (state.Holding) Tick(player);
byte[] release = ModPacket.Sent.Last(); Check(ModPacket.Sent.Count == 2, "Server must publish one release");
Main.netMode = NetmodeID.MultiplayerClient;
Main.player[0] = player = new Player { whoAmI = 0, Center = center }; state = player.GetModPlayer<PortalReboundPlayer>();
Packet(capture); Check(state.Holding, "Client did not accept server capture");
Check(state.Contact == replicatedContact && state.Anchor == replicatedAnchor,
    "Replicated contact and body anchor differ from the authoritative collision");
Tick(player, 5); int ageBeforeDuplicate = state.Age; Packet(capture);
Check(state.Age == ageBeforeDuplicate, "Duplicate snapshot renewed hold");
Packet(release); Check(!state.Holding && player.velocity.X < -23, "Authoritative release missed client");
player.velocity = new(-3, 4); Packet(release); Check(player.velocity.X == -3, "Duplicate release relaunched player");
Main.netMode = NetmodeID.Server; Packet(capture); Check(player.velocity.X == -3, "Client packet changed server state");
Main.netMode = NetmodeID.MultiplayerClient;
Main.player[0] = player = new Player { whoAmI = 0, Center = center, velocity = new(2, 1) };
state = player.GetModPlayer<PortalReboundPlayer>(); state.Begin(9, portal, center, center, center, PortalReboundRules.HoldTicks + 3);
state.PreUpdateMovement(); Check(player.velocity == new Vector2(2, 1), "Late snapshot overwrote current motion");
Console.WriteLine("PASS: server authority, replicated release, duplicate packets, late snapshot preserves movement.");

player = Fresh(NetmodeID.Server); state = player.GetModPlayer<PortalReboundPlayer>();
player.Center = center + new Vector2(-36, 100); player.velocity = Vector2.Zero; Tick(player);
// A normal server position packet can arrive between player updates.
player.Center = center + new Vector2(-20, 100); Tick(player);
Check(state.Holding, "Remote position update crossed the core without contact");
Collision.Blocked = _ => true; Tick(player);
Check(!state.Active && player.fullRotation == 0 && ModPacket.Sent.Count == 2,
    "New terrain did not cancel hold and replicate cleanup");
player = Fresh(); state = player.GetModPlayer<PortalReboundPlayer>();
player.Center = center; state.Begin(1, portal, center, center, center, 0); Tick(player, 10);
player.Center += new Vector2(-500, 0); Tick(player);
Check(!state.Active && player.fullRotation == 0, "Teleport remained tethered to portal");
Console.WriteLine("PASS: remote movement sweep; new terrain and teleport cancel the tether safely.");

foreach ((float height, float verticalSpeed) in new[] { (-65f, 12f), (0f, -16f), (115f, -16f) })
{
    player = Fresh(); state = player.GetModPlayer<PortalReboundPlayer>();
    player.Center = center + new Vector2(-40, height); player.velocity = Vector2.Zero; Tick(player);
    player.velocity = new Vector2(24, verticalSpeed); Tick(player);
    Vector2 expectedContact = center + new Vector2(-16, height + verticalSpeed * (14f / 24f));
    Vector2 expectedAnchor = expectedContact - new Vector2(player.width * .5f, 0f);
    Check(state.Holding && Vector2.DistanceSquared(state.Contact, expectedContact) < .0001f,
        "Contact did not use the swept collision position");
    Check(player.Center == expectedAnchor && state.Anchor == expectedAnchor,
        "Capture moved player away from the contact edge");
    Vector4 membrane = PortalReboundSystem.Membrane(portal);
    Vector2 expectedLocal = expectedContact - new Vector2(portal.X * 16 + AncientDeepLightPortalShared.InteriorOffsetX,
        portal.Y * 16 + AncientDeepLightPortalShared.InteriorOffsetY);
    Check(new Vector2(membrane.X, membrane.Y) == expectedLocal, "Membrane deformation uses a different origin");
    while (state.Holding)
    {
        Tick(player);
        if (state.Holding)
            Check(Math.Abs(player.Center.X - expectedAnchor.X) <= 1.101f && player.Center.Y == expectedAnchor.Y,
                "Charge drifted vertically or toward portal center");
    }
    Check(Vector2.DistanceSquared(player.Center - player.velocity, expectedAnchor) < .0001f &&
        state.Contact == expectedContact, "Launch did not originate at the captured contact");
}
Console.WriteLine("PASS: low/middle/high diagonal contacts; stationary charge; matching launch and membrane origins.");
