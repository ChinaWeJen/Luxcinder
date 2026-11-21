using System.IO;
using Microsoft.Xna.Framework;
using Luxcinder.Content.Projectiles.Mission;
using Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;
using Luxcinder.Content.NPCs.TownNPCs.Rania;
using Terraria;
using Terraria.ID;

static void Check(bool condition,string message){if(!condition)throw new Exception(message);}
static void RunTo(AncientDeepLightPortalActivationStoneProjectile actor,int tick)
{while(actor.Projectile.active && actor.Projectile.ai[2]<tick)actor.AI();}
AncientDeepLightPortalActivationStoneProjectile Actor(int mode=0)
{
    Main.netMode=mode;AncientDeepLightPortalShared.Valid=true;
    AncientDeepLightPortalActivationSystem.Started=false;AncientDeepLightPortalActivationSystem.ResetCount=0;
    RaniaArrivalService.Requests=0;RaniaArrivalService.Ready=true;
    RaniaPortalArrivalProjectile.Active=false;global::Luxcinder.LuxcinderWorld.ancientDeepLightPortalActivated=false;
    var actor=new AncientDeepLightPortalActivationStoneProjectile();actor.SetDefaults();
    actor.Projectile.ai[0]=20;actor.Projectile.ai[1]=40;actor.Projectile.Center=new Vector2(620,885);
    actor.Projectile.active=true;Main.projectile[0]=actor.Projectile;return actor;
}
var actor=Actor();
RunTo(actor,PortalActivationTimeline.DischargeStart);
Check(!AncientDeepLightPortalActivationSystem.Started,"Architecture started before discharge");
actor.AI();
Check(AncientDeepLightPortalActivationSystem.Started,"Architecture did not start with discharge");
RunTo(actor,PortalActivationTimeline.Duration+1);
Check(actor.Projectile.active&&RaniaArrivalService.Requests==0,"Architecture endpoint skipped the one-second pause");
RunTo(actor,PortalActivationTimeline.CrossTriggerTick);
Check(RaniaArrivalService.Requests==0 && actor.Projectile.active,"Cross started before the full one-second pause elapsed");
actor.AI();
Check(RaniaArrivalService.Requests==1 && !actor.Projectile.active,"Point intro did not start after the pause");
Check(RaniaArrivalService.LastInitialTick==0,"Point intro skipped its first frame");
Check(AncientDeepLightPortalActivationSystem.ResetCount==0,"Successful handoff cleared activation state");
Console.WriteLine("PASS: discharge starts architecture; a full one-second pause precedes a single point-intro handoff.");
actor=Actor(NetmodeID.MultiplayerClient);
RunTo(actor,PortalActivationTimeline.CrossTriggerTick+1);
Check(RaniaArrivalService.Requests==0&&actor.Projectile.active,"Client discarded the altar before the arrival was synced");
RaniaPortalArrivalProjectile.Active=true;actor.AI();
Check(!actor.Projectile.active&&RaniaArrivalService.Requests==0,"Client failed to hand off after arrival synchronization");
Check(AncientDeepLightPortalActivationSystem.ResetCount==0,"Successful client handoff reset the architecture");
Console.WriteLine("PASS: clients hold the altar through synchronization gaps and never spawn an arrival.");
actor=Actor(NetmodeID.MultiplayerClient);actor.Projectile.ai[2]=PortalActivationTimeline.CrossTriggerTick;
global::Luxcinder.LuxcinderWorld.ancientDeepLightPortalActivated=true;actor.AI();
Check(!actor.Projectile.active&&RaniaArrivalService.Requests==0,"Restored activated-world state failed to release the temporary actor");
actor=Actor();for(int i=0;i<180;i++)actor.AI();actor.Projectile.Kill();
Check(AncientDeepLightPortalActivationSystem.ResetCount==1,"Interrupted activation left the portal busy");
actor=Actor();RunTo(actor,PortalActivationTimeline.Duration+30);actor.Projectile.Kill();
Check(AncientDeepLightPortalActivationSystem.ResetCount==1&&RaniaArrivalService.Requests==0,"Cancellation during the pause still opened the portal");
actor=Actor();AncientDeepLightPortalShared.Valid=false;actor.AI();
Check(!actor.Projectile.active&&RaniaArrivalService.Requests==0,"Removed portal still started its cinematic");
Console.WriteLine("PASS: interruption and removed-tile cancellation clear the busy state.");
actor=Actor();RaniaArrivalService.Ready=false;
RunTo(actor,PortalActivationTimeline.CrossTriggerTick+1);
Check(actor.Projectile.active,"A temporarily full projectile pool discarded the handoff");
RaniaArrivalService.Ready=true;actor.AI();Check(!actor.Projectile.active,"Failed handoff did not retry");
Check(RaniaArrivalService.LastInitialTick==0,"Spawn retry skipped the point-to-cross introduction");
actor=Actor();for(int i=0;i<23;i++)actor.AI();
using var stream=new MemoryStream();using(var w=new BinaryWriter(stream,System.Text.Encoding.UTF8,true))actor.SendExtraAI(w);
var joined=new AncientDeepLightPortalActivationStoneProjectile();joined.SetDefaults();
joined.Projectile.ai[0]=20;joined.Projectile.ai[1]=40;joined.Projectile.ai[2]=actor.Projectile.ai[2];
stream.Position=0;using(var r=new BinaryReader(stream))joined.ReceiveExtraAI(r);
actor.AI();joined.AI();Check(Vector2.Distance(actor.Projectile.Center,joined.Projectile.Center)<0.0001f,"Late client changed the flight path");
Console.WriteLine("PASS: failed handoff retries; late-join position follows serialized origin and shared AI tick.");
