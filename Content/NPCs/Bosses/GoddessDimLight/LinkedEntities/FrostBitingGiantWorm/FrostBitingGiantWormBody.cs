using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Common.Graphics;
using Luxcinder.Content.NPCs.LinkedEntities;
using Luxcinder.Core.Physics;

namespace Luxcinder.Content.NPCs.Bosses.GoddessDimLight.LinkedEntities;

internal class FrostBitingGiantWormBody : BaseWormSegment
{
    private Vector2 _contactStart;
    private bool _dangerous;
    private bool _contactReady;
    private PhysicsTurn2D _jointTurn;
    public override bool IsLoadingEnabled(Mod mod) => BossContentAvailability.FrostBitingGiantWorm;
    public override string Texture =>
        "Luxcinder/Content/NPCs/Bosses/GoddessDimLight/LinkedEntities/FrostBitingGiantWorm/FrostBitingGiantWormBody";

    protected virtual int ContactDamage => 28;
    protected virtual int SegmentDefense => 2;
    protected virtual int SegmentWidth => 56;
    protected virtual int SegmentHeight => FrostBitingGiantWormHead.BodyHeight;

    protected override int HeadType => ModContent.NPCType<FrostBitingGiantWormHead>();

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write(_jointTurn != null);
        if (_jointTurn != null)
        {
            writer.Write(_jointTurn.Heading);
            writer.Write(_jointTurn.AngularVelocity);
        }
        writer.Write(_contactReady);
        writer.Write(_dangerous);
        writer.Write(_contactStart.X);
        writer.Write(_contactStart.Y);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        if (reader.ReadBoolean())
        {
            _jointTurn ??= new PhysicsTurn2D();
            _jointTurn.Reset(reader.ReadSingle(), reader.ReadSingle());
            NPC.rotation = _jointTurn.Heading + MathHelper.PiOver2;
        }
        _contactReady = reader.ReadBoolean();
        _dangerous = reader.ReadBoolean();
        _contactStart = new Vector2(reader.ReadSingle(), reader.ReadSingle());
    }

    public override void SetDefaults()
    {
        NPC.aiStyle = -1;
        NPC.width = SegmentWidth;
        NPC.height = SegmentHeight;
        NPC.scale = FrostBitingGiantWormHead.DrawScale;
        NPC.lifeMax = FrostBitingGiantWormHead.Life;
        NPC.defense = SegmentDefense;
        NPC.damage = ContactDamage;
        NPC.knockBackResist = 0f;
        NPC.lavaImmune = true;
        NPC.noGravity = true;
        NPC.noTileCollide = true;
        NPC.behindTiles = true;
        NPC.npcSlots = 0f;
        NPC.HitSound = SoundID.NPCHit4;
        NPC.DeathSound = SoundID.NPCDeath7;
    }

    public override void AI()
    {
        if (!TryGetChainEntities(out NPC head, out NPC parent, out FrostBitingGiantWormHead headBehavior))
        {
            NPC.active = false;
            return;
        }

        NPC.realLife = HeadId;
        NPC.target = head.target;
        NPC.dontTakeDamage = headBehavior.IsDying;
        NPC.Opacity = headBehavior.GetBodySegmentOpacity(NPC);

        FollowParent(parent);
    }

    private bool TryGetChainEntities(
        out NPC head,
        out NPC parent,
        out FrostBitingGiantWormHead headBehavior)
    {
        head = null;
        parent = null;
        headBehavior = null;

        if (HeadId < 0 || HeadId >= Main.maxNPCs || ParentId < 0 || ParentId >= Main.maxNPCs)
            return false;

        head = Main.npc[HeadId];
        parent = Main.npc[ParentId];
        if (head == null || !head.active || parent == null || !parent.active)
            return false;

        headBehavior = head.ModNPC as FrostBitingGiantWormHead;
        return headBehavior != null && (parent.whoAmI == HeadId || parent.realLife == HeadId);
    }

    protected override void FollowParent(NPC parent)
    {
        var head = (FrostBitingGiantWormHead)Main.npc[HeadId].ModNPC;
        float distanceAlongBody = FrostBitingGiantWormHead.FirstBodySpacing;
        if (SegmentIndex > 0)
            distanceAlongBody += (SegmentIndex - 1) * FrostBitingGiantWormHead.BodySpacing
                + (FrostBitingGiantWormHead.BodyHeight + NPC.height) * FrostBitingGiantWormHead.ChainSpacingFactor;
        _contactStart = NPC.Center;
        Vector2 preferred = head.GetSegmentPosition(distanceAlongBody, out Vector2 direction, out bool dangerous);
        preferred += head.GetBodyWave(distanceAlongBody, direction);
        float parentHeading = parent.rotation - MathHelper.PiOver2;
        float spacing = (parent.height + NPC.height) * FrostBitingGiantWormHead.ChainSpacingFactor;
        Vector2 constrained = PhysicsChainLink2D.Solve(parent.Center, parentHeading, preferred, spacing, 0.32f, out float desiredHeading);
        // Keep the joint motor's angular momentum through long-chain whip turns and portal reseats;
        // hidden portal frames mask the short catch-up, and a hard reset would snap rotations.
        if (_jointTurn == null)
        {
            _jointTurn ??= new PhysicsTurn2D();
            _jointTurn.Reset(desiredHeading);
        }
        float heading = _jointTurn.Update(desiredHeading, 0.15f, 0.018f);
        Vector2 motorTarget = parent.Center - heading.ToRotationVector2() * spacing;
        NPC.Center = PhysicsChainLink2D.Solve(parent.Center, parentHeading, motorTarget, spacing, 0.32f, out heading);
        _jointTurn.Reset(heading, _jointTurn.AngularVelocity);
        if (!_contactReady || Vector2.DistanceSquared(_contactStart, NPC.Center) > 120f * 120f)
            _contactStart = NPC.Center;
        _contactReady = true;
        _dangerous = dangerous;
        NPC.velocity = Vector2.Zero;
        NPC.rotation = heading + MathHelper.PiOver2;
    }

    public override bool CanHitPlayer(Player target, ref int cooldownSlot)
    {
        cooldownSlot = ImmunityCooldownID.Bosses;
        if (HeadId < 0 || HeadId >= Main.maxNPCs)
            return false;

        NPC head = Main.npc[HeadId];
        return head != null &&
               head.active &&
               head.ModNPC is FrostBitingGiantWormHead headBehavior &&
               !headBehavior.IsDying && !headBehavior.IsRetreated && _dangerous;
    }

    public override bool ModifyCollisionData(Rectangle victimHitbox, ref int immunityCooldownSlot,
        ref MultipliableFloat damageMultiplier, ref Rectangle npcHitbox)
    {
        immunityCooldownSlot = ImmunityCooldownID.Bosses;
        bool validHead = HeadId >= 0 && HeadId < Main.maxNPCs
            && Main.npc[HeadId].active && Main.npc[HeadId].ModNPC is FrostBitingGiantWormHead head
            && !head.IsDying && !head.IsRetreated;
        npcHitbox = validHead && _dangerous && PhysicsSweep2D.IntersectsAabb(_contactStart, NPC.Center, NPC.Size, victimHitbox)
            ? victimHitbox : Rectangle.Empty;
        return false;
    }

    public override void ModifyIncomingHit(ref NPC.HitModifiers modifiers)
    {
        modifiers.SetMaxDamage(System.Math.Max(0, NPC.life - 1));
    }

    public override bool CheckDead()
    {
        NPC.life = 1;
        NPC.dontTakeDamage = true;
        return false;
    }

    public override bool? DrawHealthBar(byte hbPosition, ref float scale, ref Vector2 position)
    {
        return false;
    }

    public override void FindFrame(int frameHeight)
    {
        NPC.frame.Y = 0;
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        Texture2D texture = TextureCache.Get(Texture);
        Rectangle frame = NPC.frame.Width > 0 && NPC.frame.Height > 0
            ? NPC.frame
            : new Rectangle(0, 0, texture.Width, texture.Height);
        Vector2 drawPosition = NPC.Center - screenPos;
        spriteBatch.Draw(
            texture,
            drawPosition,
            frame,
            NPC.GetAlpha(drawColor),
            NPC.rotation,
            frame.Size() * 0.5f,
            NPC.scale,
            SpriteEffects.None,
            0f);
        if (_dangerous && Main.npc[HeadId].ModNPC is FrostBitingGiantWormHead head && !head.IsDying)
            Main.EntitySpriteDraw(texture, drawPosition, frame, new Color(110, 215, 255, 0) * 0.5f,
                NPC.rotation, frame.Size() * 0.5f, NPC.scale, SpriteEffects.None);
        return false;
    }
}
