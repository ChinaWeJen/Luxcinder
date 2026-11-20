using Luxcinder;
using Luxcinder.Content.Items.Debug;
using Luxcinder.Content.Items.Mission;
using Luxcinder.Content.Projectiles.Mission;
using Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

static void Check(bool value, string message) { if (!value) throw new Exception(message); }
var player = new Player { active = true, whoAmI = 0, direction = 1, HeldItem = new Item { type = ModContent.ItemType<StrangeStone>(), stack = 1 } };
Main.LocalPlayer = player;
var reset = new PortalResetDebugItem();
var portal = new Point(20, 40);

LuxcinderWorld.ancientDeepLightPortalActivated = true;
LuxcinderWorld.raniaArrived = true;
Check(!AncientDeepLightPortalActivationActions.TryActivate(player, portal), "Already-open world accepted a second activation");
Check(player.HeldItem.stack == 1, "Blocked activation consumed key");

// An interrupted arrival may leave the pending flag plus two old actors.
LuxcinderWorld.raniaArrivalPending = true;
LuxcinderWorld.ancientDeepLightPortalHasTopLeft = false; // No cached anchor must be required.
AncientDeepLightPortalActivationSystem.Busy = true;
Main.projectile[0] = new Projectile { active = true, type = ModContent.ProjectileType<AncientDeepLightPortalActivationStoneProjectile>(), OnKilled = () => LuxcinderWorld.raniaArrived = true };
Main.projectile[1] = new Projectile { active = true, type = ModContent.ProjectileType<RaniaPortalArrivalProjectile>() };
Main.projectile[2] = new Projectile { active = true, type = 999 };
reset.UseItem(player);
Check(!LuxcinderWorld.ancientDeepLightPortalActivated && !LuxcinderWorld.raniaArrived && !LuxcinderWorld.raniaArrivalPending, "Reset retained an activation-blocking flag");
Check(!Main.projectile[0].active && !Main.projectile[1].active && Main.projectile[2].active, "Reset failed to cancel only portal actors");
Check(!AncientDeepLightPortalActivationSystem.Busy, "Reset retained busy animation without cached anchor");
Check(AncientDeepLightPortalMaskSystem.Instance.Resets == 1, "Reset did not recover disabled compositor");
Check(AncientDeepLightPortalActivationActions.TryActivate(player, portal), "Activation still blocked after reset");
Check(player.HeldItem.stack == 0 && LuxcinderWorld.portalRepaired, "Successful activation must consume exactly one key");
Console.WriteLine("PASS: already-open guard; interrupted/pending arrival reset; old actor cancellation; activation after reset.");

reset.UseItem(player);
player.HeldItem = new Item { type = ModContent.ItemType<StrangeStone>(), stack = 1 };
Projectile.FailSpawn = true;
Check(!AncientDeepLightPortalActivationActions.TryActivate(player, portal), "Failed spawn reported success");
Check(player.HeldItem.stack == 1 && !AncientDeepLightPortalActivationSystem.Busy, "Failed spawn consumed key or left portal busy");
Projectile.FailSpawn = false;
Console.WriteLine("PASS: failed projectile creation rolls back activation without consuming the key.");

Main.netMode = NetmodeID.MultiplayerClient;
LuxcinderWorld.raniaArrivalPending = true;
reset.UseItem(player);
Check(LuxcinderWorld.raniaArrivalPending, "Client debug reset changed authoritative world state");
Check(!AncientDeepLightPortalActivationActions.TryActivate(player, portal) && player.HeldItem.stack == 1, "Client activation consumed key");
Console.WriteLine("PASS: multiplayer client cannot consume keys or reset authoritative progress locally.");
