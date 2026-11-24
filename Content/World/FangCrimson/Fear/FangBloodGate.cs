using System;
using Luxcinder.Content.NPCs.Bosses;
using Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.FangCrimson.Fear;

/// <summary>Weapon target and authoritative player barrier share the same NPC lifetime.</summary>
public sealed class FangBloodGate : ModNPC
{
    internal int Sequence => (int)NPC.ai[0];
    internal int Segment => (int)NPC.ai[1];
    private bool initialized;
    internal bool Crumbling => NPC.localAI[0] > 0;
    public override bool IsLoadingEnabled(Mod mod) => BossContentAvailability.FleshSacrificedFang;
    public override string Texture => FangFearArt.Root + "BloodGate";
    public override void SetStaticDefaults() { NPCID.Sets.NPCBestiaryDrawModifiers modifiers = new() { Hide = true }; NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, modifiers); }
    public override void SetDefaults()
    {
        NPC.width = 256; NPC.height = 48; NPC.damage = 0; NPC.defense = 0; NPC.lifeMax = 180;
        NPC.noGravity = NPC.noTileCollide = true; NPC.knockBackResist = 0; NPC.aiStyle = -1;
        NPC.npcSlots = 0; NPC.dontCountMe = true; NPC.HitSound = SoundID.NPCHit1; NPC.value = 0;
    }
    public override void AI()
    {
        if (!FangFearSystem.Running) { NPC.active = false; return; }
        if (!initialized) { NPC.life = NPC.lifeMax = FangPursuitRules.GateLife(Sequence, Segment); initialized = true; }
        Rectangle bounds = FangPursuitRules.GateBounds(Sequence, Segment, FangFearSystem.ShiftPixels);
        NPC.width = bounds.Width;
        NPC.position = new Vector2(bounds.X, bounds.Y); NPC.velocity = Vector2.Zero; NPC.timeLeft = 600;
        NPC.chaseable = !Crumbling && bounds.Top >= Main.LocalPlayer.Bottom.Y - 64 && bounds.Top < Main.LocalPlayer.Bottom.Y + 192;
        if (FangFearSystem.Boss is NPC boss && Main.LocalPlayer.Top.Y > bounds.Bottom + 96 &&
            boss.Center.Y + FangFearEncounter.MouthReach > bounds.Top - 24)
        {
            NPC.dontTakeDamage = true;
            if (++NPC.localAI[0] >= 20) FangFearSystem.EraseResidual(this);
        }
    }
    public override bool CanHitPlayer(Player target, ref int cooldownSlot) => false;
    public override bool CheckDead() { FangFearSystem.Open(this); NPC.active = false; return false; }
    internal void Tear() { if (FangFearSystem.Running) { FangFearSystem.Open(this); NPC.active = false; } }
    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        Texture2D texture = FangFearArt.Gate;
        if (texture == null) return false;
        int frame = NPC.life > NPC.lifeMax * .66f ? 0 : NPC.life > NPC.lifeMax * .33f ? 1 : 2;
        Rectangle source = new(0, frame * texture.Height / 3, texture.Width, texture.Height / 3);
        Color surface = FangFearLighting.Surface(NPC.Center, new Color(87, 66, 68));
        if (Crumbling) surface *= 1 - NPC.localAI[0] / 20f;
        FangFearSprites.Membrane(spriteBatch, texture, NPC.position - screenPos, source, NPC.width, surface);
        if (!Crumbling && Segment == FangPursuitRules.WeakSegment(Sequence))
        {
            Color crack = surface * .7f;
            Vector2 p = NPC.position - screenPos + new Vector2(NPC.width * .5f, 4);
            for (int i = 0; i < 4; i++)
                spriteBatch.Draw(TextureAssets.MagicPixel.Value, p + new Vector2(i % 2 == 0 ? -3 : 2, i * 9), new Rectangle(0, 0, 1, 1),
                    crack, i % 2 == 0 ? .28f : -.28f, Vector2.Zero, new Vector2(2, 11), SpriteEffects.None, 0);
        }
        if (NPC.life < NPC.lifeMax)
        {
            Vector2 bar = NPC.position - screenPos + new Vector2(12, -9);
            float width = NPC.width - 24;
            spriteBatch.Draw(TextureAssets.MagicPixel.Value, bar, new Rectangle(0, 0, 1, 1), new Color(45, 25, 30), 0, Vector2.Zero, new Vector2(width, 3), SpriteEffects.None, 0);
            spriteBatch.Draw(TextureAssets.MagicPixel.Value, bar, new Rectangle(0, 0, 1, 1), new Color(220, 170, 120), 0, Vector2.Zero, new Vector2(width * NPC.life / NPC.lifeMax, 3), SpriteEffects.None, 0);
        }
        return false;
    }
}

/// <summary>A temporary, visible extension of the boss; normal weapon damage is forwarded by realLife.</summary>
public sealed class FangBloodNerve : ModNPC
{
    public override bool IsLoadingEnabled(Mod mod) => BossContentAvailability.FleshSacrificedFang;
    public override string Texture => FangFearArt.Root + "BloodNerve";
    public override void SetStaticDefaults() { NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, new() { Hide = true }); }
    public override void SetDefaults()
    {
        NPC.width = 56; NPC.height = 320; NPC.damage = 0;
        NPC.defense = FleshSacrificedFang.ClassicDefense; NPC.lifeMax = FleshSacrificedFang.ClassicLife;
        NPC.noGravity = NPC.noTileCollide = true; NPC.knockBackResist = 0; NPC.aiStyle = -1;
        NPC.npcSlots = 0; NPC.dontCountMe = true; NPC.value = 0;
    }
    public override void AI()
    {
        NPC.realLife = (int)NPC.ai[0]; NPC.velocity = Vector2.Zero;
        if (!FangFearSystem.Running || (uint)NPC.realLife >= Main.maxNPCs || !Main.npc[NPC.realLife].active || ++NPC.ai[1] > 132)
        { NPC.active = false; return; }
        NPC boss = Main.npc[NPC.realLife];
        NPC.life = boss.life; NPC.lifeMax = boss.lifeMax; NPC.defense = boss.defense; NPC.timeLeft = 600;
    }
    public override bool CanHitPlayer(Player target, ref int cooldownSlot) => false;
    public override bool? CanBeHitByProjectile(Projectile projectile) => FangFearSystem.SharedHit(projectile) ? null : false;
    public override bool? CanBeHitByItem(Player player, Item item) => FangFearSystem.SharedMelee(player) ? null : false;
    public override void ModifyHitByProjectile(Projectile projectile, ref NPC.HitModifiers modifiers) => modifiers.FinalDamage *= 1.5f;
    public override void ModifyHitByItem(Player player, Item item, ref NPC.HitModifiers modifiers) => modifiers.FinalDamage *= 1.5f;
    public override void OnHitByProjectile(Projectile projectile, NPC.HitInfo hit, int damageDone) => FangFearSystem.NoteSharedHit(projectile);
    public override void OnHitByItem(Player player, Item item, NPC.HitInfo hit, int damageDone) => FangFearSystem.NoteSharedMelee(player);
    public override bool PreKill() => false;
    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        Texture2D texture = FangFearArt.Nerve;
        if (texture != null) FangFearSprites.Nerve(spriteBatch, texture, NPC.position - screenPos, NPC.height,
            FangFearLighting.Surface(NPC.Center, new Color(140, 117, 103)) * Math.Min(1f, (132 - NPC.ai[1]) / 18f));
        return false;
    }
}
