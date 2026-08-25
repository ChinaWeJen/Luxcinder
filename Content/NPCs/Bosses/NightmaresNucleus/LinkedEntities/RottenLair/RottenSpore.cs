using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Functions.Networking;
using Luxcinder.Common;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.LinkedEntities;

public sealed class RottenSpore : ModNPC
{
    private const int StateFruit = 0;
    private const int StateEmpty = 1;
    private const float InteractionRangePixels = 3f * 16f;
    private const int DefaultSize = 32;
    private bool _rightMouseWasDown;
    private int _observedState = -1;

    public override string Texture => "Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/LinkedEntities/RottenLair/RottenSpore1";

    private int State
    {
        get => (int)NPC.ai[0];
        set => NPC.ai[0] = value;
    }

    private int ParentId
    {
        get => (int)NPC.ai[1];
        set => NPC.ai[1] = value;
    }

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = 1;
    }

    public override void SetDefaults()
    {
        NPC.width = DefaultSize;
        NPC.height = DefaultSize;
        NPC.lifeMax = 1;
        NPC.damage = 0;
        NPC.defense = 0;
        NPC.knockBackResist = 0f;
        NPC.noGravity = true;
        NPC.noTileCollide = true;
        NPC.dontTakeDamage = true;
        NPC.aiStyle = -1;
    }

    public override void AI()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient && NPC.localAI[0] == 0f)
        {
            if (TrySnapToGround())
            {
                NPC.localAI[0] = 1f;
                NPC.netUpdate = true;
            }
        }

        if (!HasAliveParent())
        {
            NPC.active = false;
            return;
        }

        NPC.velocity = Vector2.Zero;

        if (Main.netMode == NetmodeID.Server)
            return;

        UpdateInteractionFeedback();

        bool rightPressed = Main.mouseRight && !_rightMouseWasDown;
        _rightMouseWasDown = Main.mouseRight;

        if (State != StateFruit)
            return;

        Player player = Main.LocalPlayer;
        if (player == null || !player.active || player.dead)
            return;

        if (Vector2.Distance(player.Center, NPC.Center) > InteractionRangePixels)
            return;

        Point mouse = Main.MouseWorld.ToPoint();
        if (!NPC.Hitbox.Contains(mouse))
            return;

        if (!rightPressed)
            return;

        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            SetEmpty();
        }
        else
        {
            LuxNet.RequestRottenSporeToggle(ModContent.GetInstance<Luxcinder>(), NPC.whoAmI);
        }
    }

    public override bool? CanBeHitByItem(Player player, Item item) => false;

    public override bool? CanBeHitByProjectile(Projectile projectile) => false;

    public override bool? DrawHealthBar(byte hbPosition, ref float scale, ref Vector2 position) => false;

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        string path = State == StateFruit
            ? "Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/LinkedEntities/RottenLair/RottenSpore1"
            : "Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/LinkedEntities/RottenLair/RottenSpore2";
        Texture2D texture = ModContent.Request<Texture2D>(path).Value;
        Vector2 origin = new Vector2(texture.Width, texture.Height) * 0.5f;
        Vector2 pos = NPC.Center - screenPos;
        spriteBatch.Draw(texture, pos, null, NPC.GetAlpha(drawColor), NPC.rotation, origin, NPC.scale, SpriteEffects.None, 0f);
        return false;
    }

    internal bool TryInteract(Player player)
    {
        if (player == null || !player.active || player.dead)
            return false;

        if (State != StateFruit)
            return false;

        if (Vector2.Distance(player.Center, NPC.Center) > InteractionRangePixels)
            return false;

        SetEmpty();
        return true;
    }

    internal void SetFruit()
    {
        if (State == StateFruit)
            return;
        State = StateFruit;
        NPC.netUpdate = true;
    }

    internal void SetEmpty()
    {
        if (State == StateEmpty)
            return;
        State = StateEmpty;
        NPC.netUpdate = true;
    }

    private bool HasAliveParent()
    {
        if (ParentId < 0 || ParentId >= Main.maxNPCs)
            return false;
        NPC parent = Main.npc[ParentId];
        return parent != null && parent.active && parent.type == ModContent.NPCType<RottenLair>();
    }

    private bool TrySnapToGround()
    {
        return GroundSnapper.TrySnapToGround(NPC, 800);
    }

    private void UpdateInteractionFeedback()
    {
        if (_observedState < 0)
        {
            _observedState = State;
            return;
        }

        if (_observedState == StateFruit && State == StateEmpty)
        {
            SoundEngine.PlaySound(
                SoundID.NPCHit1 with { Volume = 0.65f, Pitch = -0.35f, PitchVariance = 0.08f },
                NPC.Center);
        }

        _observedState = State;
    }
}
