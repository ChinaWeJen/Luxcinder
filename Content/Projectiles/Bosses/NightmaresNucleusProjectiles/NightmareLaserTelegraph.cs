using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Common.Graphics.Vfx;
using Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

namespace Luxcinder.Content.Projectiles.Bosses.NightmaresNucleusProjectiles
{
    public class NightmareLaserTelegraph : ModProjectile
    {
        private const int TelegraphTicks = 60; // 1 second
        private const float LaserMaxLength = 3600f;
        private int _sourceBossId = -1;
        private bool _isDecoy;
        private int _initialTimeLeft;
        private int _trackingTicks;

        public override string Texture => "Luxcinder/Content/Projectiles/Bosses/NightmaresNucleusProjectiles/NightmareLaser1";

        public override void SetStaticDefaults()
        {
            ProjectileID.Sets.DontAttachHideToAlpha[Type] = true;
        }

        public bool IsOwnedBy(int bossId) => _sourceBossId == bossId;
        public bool IsDecoy => _isDecoy;

        private int Age => Math.Max(0, _initialTimeLeft - Projectile.timeLeft);
        private bool IsLocked => !_isDecoy && Age >= _trackingTicks;

        public void BindToBoss(int bossId, bool isDecoy = false, int trackingTicks = 0)
        {
            _sourceBossId = bossId;
            _isDecoy = isDecoy;
            _initialTimeLeft = Projectile.timeLeft;
            _trackingTicks = trackingTicks;
            Projectile.netUpdate = true;
        }

        public override void SetDefaults()
        {
            Projectile.width = 16;
            Projectile.height = 16;
            Projectile.hostile = false;
            Projectile.friendly = false;
            Projectile.tileCollide = false;
            Projectile.penetrate = -1;
            Projectile.ignoreWater = true;
            Projectile.timeLeft = TelegraphTicks;
            Projectile.aiStyle = 0;
            Projectile.hide = true;
        }

        public override void SendExtraAI(BinaryWriter writer)
        {
            writer.Write((short)_sourceBossId);
            writer.Write(_isDecoy);
            writer.Write(_initialTimeLeft);
            writer.Write(Projectile.timeLeft);
            writer.Write((byte)_trackingTicks);
        }

        public override void ReceiveExtraAI(BinaryReader reader)
        {
            _sourceBossId = reader.ReadInt16();
            _isDecoy = reader.ReadBoolean();
            _initialTimeLeft = reader.ReadInt32();
            Projectile.timeLeft = reader.ReadInt32();
            _trackingTicks = reader.ReadByte();
        }

        public override bool ShouldUpdatePosition() => false;

        public override void AI()
        {
            if (Main.netMode != NetmodeID.MultiplayerClient && !HasActiveSourceBoss())
            {
                Projectile.Kill();
                return;
            }

            Projectile.rotation = Projectile.ai[0];
            Projectile.localAI[1] = LaserMaxLength;
        }

        private bool HasActiveSourceBoss()
        {
            if (_sourceBossId < 0 || _sourceBossId >= Main.maxNPCs)
                return false;

            NPC boss = Main.npc[_sourceBossId];
            return boss.active && boss.type == ModContent.NPCType<NightmaresNucleus>();
        }

        internal float GetTelegraphAlpha()
        {
            if (_isDecoy)
                return MathHelper.Lerp(0.18f, 0.39f, MathHelper.Clamp(Age / 12f, 0f, 1f));

            float cueStrength = MathHelper.Lerp(0.50f, 0.74f, MathHelper.Clamp(Age / 10f, 0f, 1f));
            float release = MathHelper.Clamp((16f - Projectile.timeLeft) / 16f, 0f, 1f);
            return cueStrength + (IsLocked ? release * 0.20f : 0f);
        }

        internal float GetTelegraphVisibleLength(float length)
        {
            return _isDecoy ? length * 0.54f : length;
        }

        public override bool PreDraw(ref Color lightColor)
        {
            float length = GetTelegraphVisibleLength(Projectile.localAI[1]);
            if (length <= 0f)
                return false;

            Vector2 start = Projectile.Center - Main.screenPosition;
            Vector2 direction = Projectile.rotation.ToRotationVector2();
            float alpha = GetTelegraphAlpha();
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            if (_isDecoy)
            {
                Color echo = new Color(180, 105, 213) * alpha;
                for (float distance = 0f; distance < length; distance += 52f)
                    DrawLine(pixel, start + direction * distance, Math.Min(22f, length - distance), 2f, echo);
                return false;
            }

            Color outline = new Color(65, 22, 85) * 0.92f;
            Color core = (IsLocked ? new Color(255, 221, 246) : new Color(220, 173, 255)) * alpha;
            DrawLine(pixel, start, length, IsLocked ? 7f : 5f, outline);
            DrawLine(pixel, start, length, IsLocked ? 3f : 2f, core);
            if (IsLocked)
            {
                float markerAlpha = 0.66f * VfxSystem.Settings.FlashGain;
                for (float distance = 40f; distance < length; distance += 96f)
                    DrawLine(pixel, start + direction * distance, Math.Min(13f, length - distance), 6f, core * markerAlpha);
            }
            return false;
        }

        public override void DrawBehind(int index, System.Collections.Generic.List<int> behindNPCsAndTiles, System.Collections.Generic.List<int> behindNPCs, System.Collections.Generic.List<int> behindProjectiles, System.Collections.Generic.List<int> overPlayers, System.Collections.Generic.List<int> overWiresUI)
        {
            // Tile-piercing attacks must remain visible across solid arena decorations.
            behindProjectiles.Add(index);
        }

        private void DrawLine(Texture2D pixel, Vector2 start, float length, float width, Color color)
            => Main.spriteBatch.Draw(pixel, start, new Rectangle(0, 0, 1, 1), color, Projectile.rotation,
                new Vector2(0f, 0.5f), new Vector2(length, width), SpriteEffects.None, 0f);
    }
}
