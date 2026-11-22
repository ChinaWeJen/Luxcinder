using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Luxcinder.Functions.Networking;
using Luxcinder.Common;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.LinkedEntities;

public sealed class RottenSpore : ModNPC
{
    private const int StateFruit = 0;
    private const int StateEmpty = 1;
    private const float InteractionRangePixels = 6f * 16f;
    private const int DefaultSize = 32;
    private const int HoverHitboxInflate = 8;
    private bool _rightMouseWasDown;
    private bool _showHoverHint;
    private float _visualTimer;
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
            NPC.velocity = Vector2.Zero;
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                NPC.active = false;
                if (Main.netMode == NetmodeID.Server)
                    NetMessage.SendData(MessageID.SyncNPC, number: NPC.whoAmI);
            }
            return;
        }

        NPC.velocity = Vector2.Zero;

        if (Main.netMode == NetmodeID.Server)
            return;

        UpdateFruitVisuals();
        UpdateInteractionFeedback();

        bool rightPressed = Main.mouseRight && !_rightMouseWasDown;
        _rightMouseWasDown = Main.mouseRight;
        _showHoverHint = false;

        if (State != StateFruit)
            return;

        Player player = Main.LocalPlayer;
        if (player == null || !player.active || player.dead || player.ghost)
            return;

        Rectangle hoverBox = NPC.Hitbox;
        hoverBox.Inflate(HoverHitboxInflate, HoverHitboxInflate);
        bool hovering = Vector2.Distance(player.Center, NPC.Center) <= InteractionRangePixels
            && hoverBox.Contains(Main.MouseWorld.ToPoint());
        _showHoverHint = hovering;

        if (!hovering || !rightPressed)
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
        if (State == StateFruit)
        {
            drawColor = new Color(Math.Max((int)drawColor.R, 105), Math.Max((int)drawColor.G, 112), Math.Max((int)drawColor.B, 94));
            Color rim = new Color(130, 161, 76, 0) * (_showHoverHint ? 0.65f : 0.35f);
            spriteBatch.Draw(texture, pos, null, rim, NPC.rotation, origin, NPC.scale * 1.08f, SpriteEffects.None, 0f);
        }
        spriteBatch.Draw(texture, pos, null, NPC.GetAlpha(drawColor), NPC.rotation, origin, NPC.scale, SpriteEffects.None, 0f);

        if (_showHoverHint)
        {
            string hint = Language.GetTextValue("Mods.Luxcinder.NightmaresNucleus.LairHints.SporeHover");
            float bob = MathF.Sin(Main.GlobalTimeWrappedHourly * 5f) * 3f;
            Vector2 hintPos = pos + new Vector2(0f, -texture.Height * 0.5f * NPC.scale - 22f + bob);
            Utils.DrawBorderString(spriteBatch, hint, hintPos, new Color(215, 175, 255), 0.85f);
        }
        return false;
    }

    internal bool TryInteract(Player player)
    {
        if (player == null || !player.active || player.dead || player.ghost)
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
            ShowEmptiedCountText();
        }

        _observedState = State;
    }

    private void UpdateFruitVisuals()
    {
        if (State != StateFruit)
            return;

        _visualTimer += 1f;
        float pulse = 0.6f + 0.25f * MathF.Sin(_visualTimer * 0.09f);
        Lighting.AddLight(NPC.Center, new Vector3(0.5f * pulse, 0.14f * pulse, 0.78f * pulse));

        if (!Main.rand.NextBool(18))
            return;

        Dust dust = Dust.NewDustDirect(NPC.position, NPC.width, NPC.height, DustID.Corruption);
        dust.velocity *= 0.3f;
        dust.velocity.Y -= 0.55f;
        dust.noGravity = true;
        dust.fadeIn = 1.15f;
        dust.alpha = 100;
    }

    private void ShowEmptiedCountText()
    {
        int sporeType = ModContent.NPCType<RottenSpore>();
        int total = 0;
        int emptied = 0;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.type != sporeType || (int)npc.ai[1] != ParentId)
                continue;

            total++;
            if ((int)npc.ai[0] == StateEmpty)
                emptied++;
        }

        string text = Language.GetTextValue(
            "Mods.Luxcinder.NightmaresNucleus.LairHints.SporeEmptied",
            emptied,
            Math.Max(total, 4));
        CombatText.NewText(NPC.Hitbox, new Color(190, 140, 255), text);
    }
}
