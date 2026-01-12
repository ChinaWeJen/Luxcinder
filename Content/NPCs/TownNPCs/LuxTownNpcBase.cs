#nullable enable
using Luxcinder.Functions.NPCChat.Scripting;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.TownNPCs;

public abstract class LuxTownNpcBase : ModNPC
{
    public const int DefaultFrameCount = 25;

    public abstract string TownNpcId { get; }

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = DefaultFrameCount;
    }

    public override void SetDefaults()
    {
        NPC.width = 40;
        NPC.height = 70;
        NPC.aiStyle = NPCAIStyleID.Passive;
        NPC.damage = 10;
        NPC.defense = 15;
        NPC.lifeMax = 250;
        NPC.HitSound = Terraria.ID.SoundID.NPCHit1;
        NPC.DeathSound = Terraria.ID.SoundID.NPCDeath1;
        NPC.knockBackResist = 0.5f;
        NPC.friendly = true;
        NPC.townNPC = true;
        NPC.noGravity = false;
        NPC.noTileCollide = false;
        NPC.rarity = 1;
        NPC.value = Item.buyPrice(0, 5, 0, 0);
    }

    public override bool CanChat() => true;

    public override string GetChat()
    {
        if (NpcTalkService.TryStartNpcTalk(Mod, NPC, TownNpcId))
            return " ";
        return "...";
    }

    public override void FindFrame(int frameHeight)
    {
        NPC.frameCounter++;
        if (NPC.frameCounter < 6.0)
            return;
        NPC.frameCounter = 0.0;

        if (NPC.ai[1] == 1)
        {
            NPC.frame.Y += frameHeight;
            if (NPC.frame.Y < 1 * frameHeight || NPC.frame.Y >= 10 * frameHeight)
                NPC.frame.Y = 1 * frameHeight;
        }
        else if (NPC.velocity.Y != 0)
        {
            NPC.frame.Y = 0 * frameHeight;
        }
        else if (NPC.velocity.X != 0)
        {
            NPC.frame.Y += frameHeight;
            if (NPC.frame.Y >= 24 * frameHeight)
                NPC.frame.Y = 11 * frameHeight;
            else if (NPC.frame.Y < 11 * frameHeight)
                NPC.frame.Y = 11 * frameHeight;
        }
        else
        {
            NPC.frame.Y = 0;
        }
    }

    public override void AI()
    {
        if (NPC.velocity.X > 0)
            NPC.spriteDirection = -1;
        else if (NPC.velocity.X < 0)
            NPC.spriteDirection = 1;
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor) => true;
}
