using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Content.NPCs.LinkedEntities;

namespace Luxcinder.Content.NPCs.Bosses.GoddessDimLight.LinkedEntities;

internal class FrostBitingGiantWormBody : BaseWormSegment
{
    public override string Texture =>
        "Luxcinder/Content/NPCs/Bosses/GoddessDimLight/LinkedEntities/FrostBitingGiantWorm/FrostBitingGiantWormBody";

    protected virtual int ContactDamage => 28;
    protected virtual int SegmentDefense => 2;
    protected virtual int SegmentWidth => 16;
    protected virtual int SegmentHeight => 15;

    protected override int HeadType => ModContent.NPCType<FrostBitingGiantWormHead>();

    public override void SetDefaults()
    {
        NPC.aiStyle = -1;
        NPC.width = SegmentWidth;
        NPC.height = SegmentHeight;
        NPC.scale = 1f;
        NPC.lifeMax = FrostBitingGiantWormHead.Life;
        NPC.defense = SegmentDefense;
        NPC.damage = ContactDamage;
        NPC.knockBackResist = 0f;
        NPC.lavaImmune = true;
        NPC.noGravity = true;
        NPC.noTileCollide = true;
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
        NPC.Opacity = head.Opacity;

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
        return headBehavior != null;
    }

    protected override void FollowParent(NPC parent)
    {
        Vector2 toParent = parent.Center - NPC.Center;
        float distance = toParent.Length();
        Vector2 direction = distance > 0.001f
            ? toParent / distance
            : parent.velocity.SafeNormalize(Vector2.UnitY);

        float spacing = (parent.height + NPC.height) * 0.45f;
        NPC.Center = parent.Center - direction * spacing;
        NPC.velocity = Vector2.Zero;
        NPC.rotation = direction.ToRotation() + MathHelper.PiOver2;
    }

    public override bool CanHitPlayer(Player target, ref int cooldownSlot)
    {
        if (HeadId < 0 || HeadId >= Main.maxNPCs)
            return false;

        NPC head = Main.npc[HeadId];
        return head != null &&
               head.active &&
               head.ModNPC is FrostBitingGiantWormHead headBehavior &&
               headBehavior.CanSegmentsHitPlayer;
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
        Texture2D texture = ModContent.Request<Texture2D>(Texture).Value;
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
        return false;
    }
}
