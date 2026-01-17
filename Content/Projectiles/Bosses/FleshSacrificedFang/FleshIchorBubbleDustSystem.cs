#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.Bosses.FleshSacrificedFang;

public sealed class FleshIchorBubbleDustSystem : ModSystem
{
    private sealed class DustFx
    {
        public int TicksLeft;
        public float VelocityMulPerTick;
        public float ScaleMulPerTick;
        public float ExtraGravityPerTick;

        public DustFx(int ticksLeft, float velocityMulPerTick, float scaleMulPerTick, float extraGravityPerTick)
        {
            TicksLeft = ticksLeft;
            VelocityMulPerTick = velocityMulPerTick;
            ScaleMulPerTick = scaleMulPerTick;
            ExtraGravityPerTick = extraGravityPerTick;
        }
    }

    public static void SetFx(Dust dust, int ticksLeft, float velocityMulPerTick = 1f, float scaleMulPerTick = 1f, float extraGravityPerTick = 0f)
    {
        if (ticksLeft == 0)
        {
            dust.active = false;
            dust.customData = null;
            return;
        }

        float velMul = MathHelper.Clamp(velocityMulPerTick, 0.70f, 1.00f);
        float scaleMul = MathHelper.Clamp(scaleMulPerTick, 0.1f, 1.2f);
        dust.customData = new DustFx(ticksLeft, velMul, scaleMul, extraGravityPerTick);
    }

    public override void PostUpdateDusts()
    {
        if (Main.dedServ)
            return;

        for (int i = 0; i < Main.maxDust; i++)
        {
            Dust d = Main.dust[i];
            if (!d.active)
                continue;

            if (d.customData is not DustFx fx)
                continue;

            if (fx.TicksLeft > 0)
                fx.TicksLeft--;
            if (fx.VelocityMulPerTick != 1f)
                d.velocity *= fx.VelocityMulPerTick;
            if (fx.ExtraGravityPerTick != 0f)
                d.velocity.Y += fx.ExtraGravityPerTick;
            if (fx.ScaleMulPerTick != 1f)
                d.scale *= fx.ScaleMulPerTick;

            if (fx.TicksLeft == 0)
            {
                d.active = false;
                d.customData = null;
            }
        }
    }
}
