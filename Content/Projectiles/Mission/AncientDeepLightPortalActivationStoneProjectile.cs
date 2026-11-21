#nullable enable
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Content.Effects;
using Luxcinder.Content.NPCs.TownNPCs.Rania;
using Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;

namespace Luxcinder.Content.Projectiles.Mission;

public sealed class AncientDeepLightPortalActivationStoneProjectile : ModProjectile
{
    private bool _initialized, _completed, _arrivalStarted;
    private Vector2 _start;
    private int _lastSoundTick = -1;
    public override string Texture => "Luxcinder/Content/Items/Mission/Zero/StrangeStone";

    public override void SetDefaults()
    {
        Projectile.width = 24; Projectile.height = 40;
        Projectile.friendly = false; Projectile.hostile = false;
        Projectile.penetrate = -1;
        Projectile.timeLeft = PortalActivationTimeline.CrossTriggerTick + 180;
        Projectile.tileCollide = false; Projectile.ignoreWater = true;
        Projectile.netImportant = true;
    }
    public override bool ShouldUpdatePosition() => false;

    internal static bool TryGet(Point topLeft, out Projectile actor)
    {
        int type = ModContent.ProjectileType<AncientDeepLightPortalActivationStoneProjectile>();
        for (int i=0;i<Main.maxProjectiles;i++)
        {
            Projectile p=Main.projectile[i];
            if(p.active && p.type==type && (int)p.ai[0]==topLeft.X && (int)p.ai[1]==topLeft.Y)
            { actor=p; return true; }
        }
        actor=null!;return false;
    }

    public override void AI()
    {
        Point topLeft=new((int)Projectile.ai[0],(int)Projectile.ai[1]);
        if(!AncientDeepLightPortalShared.TryGetTopLeft(topLeft.X,topLeft.Y,
            AncientDeepLightPortalShared.RepairedTileType,out Point actual)||actual!=topLeft)
        { Projectile.Kill();return; }
        Vector2 origin=new(topLeft.X*16+AncientDeepLightPortalShared.InteriorOffsetX,
            topLeft.Y*16+AncientDeepLightPortalShared.InteriorOffsetY);
        if(!_initialized)
        {
            _initialized=true;_start=Projectile.Center-origin;
            if(Main.netMode!=NetmodeID.MultiplayerClient)Projectile.netUpdate=true;
        }
        int tick=(int)Projectile.ai[2];
        var position=PortalActivationTimeline.Position(tick,_start.X,_start.Y);
        Projectile.Center=origin+new Vector2(position.X,position.Y);
        if(Main.netMode!=NetmodeID.MultiplayerClient && tick>0 && tick%60==0)Projectile.netUpdate=true;
        if(tick>=PortalActivationTimeline.ConductionStart && tick<PortalActivationTimeline.Duration)
            AncientDeepLightPortalActivationSystem.StartAnimation(topLeft);
        // Keep the altar and cinematic alive through the one-second pause.
        // The cross starts from its first frame only after that pause completes.
        if(tick>=PortalActivationTimeline.CrossTriggerTick && !_arrivalStarted &&
            Main.netMode!=NetmodeID.MultiplayerClient)
            _arrivalStarted=RaniaArrivalService.BeginPortalArrival(topLeft,PortalActivationTimeline.InitialArrivalTick);

        if(Main.netMode!=NetmodeID.Server)
        {
            if(tick>_lastSoundTick)
            {
                foreach(int beat in new[]{PortalActivationTimeline.ShellStart,PortalActivationTimeline.ShellStart+30,
                    PortalActivationTimeline.ShellStart+60})
                    if(_lastSoundTick<beat && tick>=beat)
                        SoundEngine.PlaySound(SoundID.Tink with {Volume=.40f,Pitch=-.35f},Projectile.Center);
                if(_lastSoundTick<PortalActivationTimeline.Emergence && tick>=PortalActivationTimeline.Emergence)
                {
                    AncientDeepLightPortalSounds.PlayActivation(topLeft);
                    ScreenShakeSystem.ShakeAt(Projectile.Center,4f,980f);
                }
                _lastSoundTick=tick;
            }
            float energy=PortalActivationTimeline.ElectricalEnvelope(tick);
            float pulse=PortalActivationTimeline.ElectricalPulse(Main.GlobalTimeWrappedHourly);
            Lighting.AddLight(Projectile.Center,new Vector3(.10f,.22f,.40f)*(.12f+energy*(.28f+pulse*.32f)));
            Lighting.AddLight(origin+new Vector2(PortalActivationTimeline.AltarX,PortalActivationTimeline.AltarY),
                new Vector3(.25f,.075f,.47f)*energy*(.14f+pulse*.58f));
        }
        Projectile.ai[2]++;
        if(tick<PortalActivationTimeline.CrossTriggerTick)return;
        bool handoff = Main.netMode==NetmodeID.MultiplayerClient
            ? RaniaPortalArrivalProjectile.IsActiveForPortal(topLeft) || global::Luxcinder.LuxcinderWorld.ancientDeepLightPortalActivated
            : _arrivalStarted;
        if(handoff)
        { _completed=true;Projectile.Kill(); }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        AncientDeepLightPortalMaskSystem.DrawActivation(Main.spriteBatch,Projectile);
        return false;
    }
    public override void OnKill(int timeLeft)
    {
        Point topLeft = new((int)Projectile.ai[0], (int)Projectile.ai[1]);
        if(!_completed && !RaniaPortalArrivalProjectile.IsActiveForPortal(topLeft) &&
            !global::Luxcinder.LuxcinderWorld.ancientDeepLightPortalActivated)
            AncientDeepLightPortalActivationSystem.Reset(topLeft);
    }
    public override void SendExtraAI(BinaryWriter writer)
    {writer.Write(_initialized);writer.Write(_start.X);writer.Write(_start.Y);}
    public override void ReceiveExtraAI(BinaryReader reader)
    {_initialized=reader.ReadBoolean();_start=new Vector2(reader.ReadSingle(),reader.ReadSingle());}
}
