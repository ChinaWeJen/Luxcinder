using System;
using System.IO;
using Luxcinder.Functions.AuthoritySkill;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.AquariusMirus;

public sealed class GloomSeaTridentHazard : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";
    public override bool IsLoadingEnabled(Mod mod) => BossContentAvailability.AquariusMirus;
    private bool Wave => Projectile.ai[1] == 0f;
    private int Age => TridentAttackRules.HazardAge(Projectile.timeLeft);
    public override void SetDefaults()
    {
        Projectile.width = 46; Projectile.height = 48;
        Projectile.hostile = true; Projectile.penetrate = -1;
        Projectile.timeLeft = 150; Projectile.tileCollide = false; Projectile.ignoreWater = true;
        Projectile.netImportant = true;
    }
    public override void SendExtraAI(BinaryWriter writer) => writer.Write(Projectile.timeLeft);
    public override void ReceiveExtraAI(BinaryReader reader) => Projectile.timeLeft = reader.ReadInt32();
    public override bool ShouldUpdatePosition() => !Wave && Age >= Projectile.ai[2];
    public override bool? CanDamage() => TridentAttackRules.HazardDanger(Age, (int)Projectile.ai[2], Wave);
    public override void AI()
    {
        int id = (int)Projectile.ai[0] - 1;
        if ((uint)id >= Main.maxNPCs || !Main.npc[id].active || Main.npc[id].ModNPC is not GloomSeaTrident trident
            || trident.IsRemnant || AuthoritySkillSystem.IsActiveForNpc((int)Main.npc[id].ai[0] - 1))
        { Projectile.Kill(); return; }
        if (Age >= Projectile.ai[2] + (Wave ? 30 : 28)) { Projectile.Kill(); return; }
        if (!Wave)
        {
            Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver2;
            if (Age >= Projectile.ai[2])
            {
                Vector2 tip = Projectile.Center + Projectile.velocity.SafeNormalize(Vector2.UnitY) * 120f;
                int steps = Math.Max(1, (int)MathF.Ceiling(Projectile.velocity.Length() / 4f));
                for (int step = 0; step <= steps; step++)
                    if (Collision.SolidCollision(tip + Projectile.velocity * (step / (float)steps) - new Vector2(4f), 8, 8))
                    { Projectile.Kill(); break; }
            }
        }
    }
    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Wave) return projHitbox.Intersects(targetHitbox);
        if (!Collision.CanHitLine(Projectile.Center, 1, 1, targetHitbox.Center.ToVector2(), 1, 1)) return false;
        Vector2 direction = Projectile.velocity.SafeNormalize(Vector2.UnitY);
        float collision = 0f;
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
            Projectile.Center - direction * 120f, Projectile.Center + direction * 120f, 22f, ref collision);
    }
    public override bool PreDraw(ref Color lightColor)
    {
        TridentShaderRenderer.DrawHazard(Projectile, Wave, Age);
        return false;
    }
}
