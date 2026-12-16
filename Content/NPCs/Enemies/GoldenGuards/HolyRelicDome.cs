using System;
using System.IO;
using Luxcinder.Content.Projectiles;
using Luxcinder.Content.World.OlympusRange;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Enemies.GoldenGuards;

public sealed class HolyRelicDome : ModNPC
{
    private const int Hover = 0, Telegraph = 1, Recover = 2;
    private const int LockTick = 24, ReleaseTick = 42;
    private Vector2 Muzzle => NPC.Center + new Vector2(0f, 37f).RotatedBy(NPC.rotation);
    internal static readonly float Spread = MathHelper.ToRadians(15);
    private ref float State => ref NPC.ai[0];
    private ref float Timer => ref NPC.ai[1];
    private ref float Aim => ref NPC.ai[2];
    private ref float Shot => ref NPC.ai[3];
    private GoldenSquadOrder _order, _lastSentOrder;
    private GoldenSquadTactics _tactics;

    internal Vector2 SquadMuzzle => Muzzle;
    internal bool OccupiesAttack => State == Telegraph || State == Recover && Timer < 30;

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = 3;
        NPCID.Sets.TrailCacheLength[Type] = 5;
        NPCID.Sets.TrailingMode[Type] = 0;
    }

    public override void SetDefaults()
    {
        NPC.width = 132;
        NPC.height = 114;
        NPC.lifeMax = 165;
        NPC.damage = 0;
        NPC.defense = 12;
        NPC.knockBackResist = 0.1f;
        NPC.HitSound = new SoundStyle("Luxcinder/Assets/Sounds/Enemies/GoldenGuards/MetalImpact");
        NPC.DeathSound = SoundID.Item14 with { Volume = 0.8f };
        NPC.value = 1000f;
        NPC.npcSlots = 3f;
        NPC.noGravity = true;
        NPC.aiStyle = -1;
    }

    public override void ModifyNPCLoot(NPCLoot npcLoot)
    {
        npcLoot.Add(ItemDropRule.Common(
            ModContent.ItemType<Items.GoldenGuardsItems.NonferrousMetals>(),
            chanceDenominator: 1,
            minimumDropped: 3,
            maximumDropped: 5));
    }

    internal void SetSquadOrder(GoldenSquadOrder order, GoldenSquadTactics tactics)
    {
        if (order.ChangedFrom(_lastSentOrder))
        {
            _lastSentOrder = order;
            NPC.netUpdate = true;
        }

        _order = order;
        _tactics = tactics;
    }

    internal bool ReadyForSquadShot(Player player) =>
        State == Hover && Timer >= 100 && NPC.velocity.LengthSquared() < 8f &&
        player.Center.Y - Muzzle.Y >= 26f && CanSeeFromMuzzle(player);

    internal bool HasExitFor(Player player, NPC ally, Vector2 direction) =>
        ally != null && GoldenGuardTerrain.HasVolleyExit(player, Muzzle, direction, Spread, ally);

    private bool CanSeeFromMuzzle(Player player) =>
        player != null && Vector2.DistanceSquared(NPC.Center, player.Center) <= 470f * 470f &&
        OlympusEncounters.HasClearLine(Muzzle, player.Center);

    public override void AI()
    {
        bool authority = GoldenGuardTargeting.Authority;
        if (authority && _order.Paired && _tactics?.ActiveGuard == null)
        {
            SetSquadOrder(default, null);
            if (State == Telegraph)
                Enter(Recover);
        }

        Player player = GoldenGuardTargeting.GetCombatTarget(NPC, _order, out Vector2 home);

        bool canShoot = CanSeeFromMuzzle(player);
        Vector2 focus = canShoot ? player.Center : _order.Paired && player != null ? _order.LastSeen : home;
        float side = _order.Paired && player != null ? MathF.CopySign(1f, NPC.Center.X - focus.X) :
            NPC.whoAmI % 2 == 0 ? -1 : 1;
        Timer++;

        switch ((int)State)
        {
            case Hover:
                Vector2 target = _order.Paired ? _order.Position : SoloHover(focus, side);
                GoldenGuardTargeting.FlyToward(NPC, GoldenGuardTargeting.LocalFlightGoal(NPC, player, target, 365f), 3.5f);
                if (authority && player != null && (!_order.Paired || _order.MayFire) &&
                    ReadyForSquadShot(player) && OlympusEncounterNPC.CanStartAttack(NPC))
                {
                    Aim = (player.Center - Muzzle).ToRotation();
                    Enter(Telegraph);
                }
                break;

            case Telegraph:
                NPC.velocity *= .73f;
                if (Timer < LockTick && canShoot)
                    Aim = (player.Center - Muzzle).ToRotation();
                if (Timer == LockTick && authority)
                    NPC.netUpdate = true;

                if (!Main.dedServ)
                {
                    float charge = MathHelper.Clamp(Timer / ReleaseTick, 0f, 1f);
                    Lighting.AddLight(Muzzle, .59f * charge, .25f * charge, .06f);
                }

                if (authority && !canShoot)
                    FinishVolley(false);
                else if (authority && Timer >= ReleaseTick)
                {
                    Vector2 direction = Aim.ToRotationVector2();
                    bool safe = !_order.Paired || HasExitFor(player, _tactics.ActiveGuard, direction);
                    FinishVolley(safe && FireVolley(direction));
                }
                break;

            case Recover:
                Vector2 low = focus + new Vector2(side * 105f, -82f);
                GoldenGuardTargeting.FlyToward(NPC, GoldenGuardTargeting.LocalFlightGoal(NPC, player, low, 300f), 2.9f);
                if (authority && Timer >= 76)
                    Enter(Hover);
                break;
        }

        NPC.spriteDirection = focus.X >= NPC.Center.X ? -1 : 1;
        NPC.rotation = MathHelper.Clamp(NPC.velocity.X * .035f, -.18f, .18f);
        if (!Main.dedServ)
            UpdateAttackFeedback();
    }

    private Vector2 SoloHover(Vector2 focus, float side)
    {
        Vector2 high = focus + new Vector2(side * 146f, -186f);
        Vector2 wide = focus + new Vector2(-side * 186f, -125f);
        return GoldenGuardTargeting.CanTravel(NPC, high) ? high : wide;
    }

    private bool FireVolley(Vector2 direction)
    {
        bool fired = false;
        int group = NPC.GetGlobalNPC<OlympusEncounterNPC>().Group;
        Vector2 muzzle = Muzzle;
        for (int i = -1; i <= 1; i++)
        {
            Vector2 ray = direction.RotatedBy(i * Spread);
            if (!OlympusEncounters.HasClearLine(muzzle, muzzle + ray * 32f))
                continue;

            Projectile.NewProjectile(NPC.GetSource_FromAI(), muzzle, ray * 6.5f,
                ModContent.ProjectileType<GoldenLaser>(), 14, 2f, Main.myPlayer, ai0: 1f, ai1: group);
            fired = true;
        }
        return fired;
    }

    private void FinishVolley(bool fired)
    {
        if (fired)
            Shot++;
        if (_order.Paired)
            _tactics.FinishShot(fromDome: true, fired);
        Enter(Recover);
    }

    private void UpdateAttackFeedback()
    {
        if (NPC.localAI[0] != State && State == Telegraph)
            SoundEngine.PlaySound(SoundID.Item15 with { Volume = .65f, Pitch = .5f }, Muzzle);
        if (NPC.localAI[1] != Shot)
        {
            SoundEngine.PlaySound(SoundID.Item75 with { Volume = .58f, Pitch = .18f }, Muzzle);
            NPC.localAI[3] = 10f;
        }
        else if (NPC.localAI[3] > 0f)
            NPC.localAI[3]--;
        NPC.localAI[0] = State;
        NPC.localAI[1] = Shot;
    }

    public override void SendExtraAI(BinaryWriter writer) => _order.Write(writer);

    public override void ReceiveExtraAI(BinaryReader reader) => _order = GoldenSquadOrder.Read(reader);

    public override void PostDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        Vector2 direction = Aim.ToRotationVector2();
        if (State == Telegraph)
            GoldenAttackEffects.DrawCharge(spriteBatch, screenPos, Muzzle, direction, Timer, LockTick, ReleaseTick, 430f, Spread);
        else if (NPC.localAI[3] > 0f)
            GoldenAttackEffects.DrawDischarge(spriteBatch, screenPos, Muzzle, direction, 10f - NPC.localAI[3], Spread);
    }

    private void Enter(int state)
    {
        State = state;
        Timer = 0;
        NPC.netUpdate = true;
    }

    public override bool CanHitPlayer(Player target, ref int cooldownSlot) => false;

    public override void FindFrame(int frameHeight)
    {
        NPC.frameCounter = (NPC.frameCounter + 0.16d) % Main.npcFrameCount[Type];
        NPC.frame.Y = (int)NPC.frameCounter * frameHeight;
    }

    public override void HitEffect(NPC.HitInfo hit)
    {
        int dustCount = NPC.life <= 0 ? 28 : 8;
        for (int i = 0; i < dustCount; i++)
        {
            int dustType = Main.rand.NextBool(3) ? DustID.Electric : DustID.GoldFlame;
            Dust dust = Dust.NewDustDirect(NPC.position, NPC.width, NPC.height, dustType);
            dust.noGravity = true;
            dust.velocity = Main.rand.NextVector2Circular(NPC.life <= 0 ? 7f : 3f, NPC.life <= 0 ? 7f : 3f);
            dust.scale = NPC.life <= 0 ? 1.8f : 1.1f;
        }
    }
}
