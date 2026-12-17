using System;
using Luxcinder.Common.Systems;
#nullable enable
using Luxcinder.Functions.Networking;
using Luxcinder.Content.MainDialogueSystem.Runtime;
using Luxcinder.Content.DialogueSystem.RaniaDialogue;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.TownNPCs.Rania
{
    [AutoloadHead]
    public partial class Rania : ModNPC
    {
        private const string ChatFallbackKey = "Mods.Luxcinder.NPCs.Rania.ChatFallback";

        public override string HeadTexture => RaniaAssetPaths.Head;

        private static int _headFlipIndex = -1;
        private static ITownNPCProfile? _townProfile;
        internal static void SetHeadFlipIndex(int headFlipIndex) => _headFlipIndex = headFlipIndex;

        public override void SetStaticDefaults()
        {
            Main.npcFrameCount[Type] = 25;
            if (!Main.dedServ)
                _townProfile ??= new DirectionalHeadTownNpcProfile(Texture);
        }

        public override void SetDefaults()
        {
            NPC.width = 40;
            NPC.height = 70;
            NPC.aiStyle = NPCAIStyleID.Passive;
            NPC.damage = 10;
            NPC.defense = 15;
            NPC.lifeMax = 9999;
            NPC.HitSound = SoundID.NPCHit1;
            NPC.DeathSound = SoundID.NPCDeath1;
            NPC.knockBackResist = 0.5f;
            NPC.friendly = true;
            NPC.townNPC = true;
            // Her sanctuary home is managed separately from the town NPC housing queue.
            TownNPCStayingHomeless = true;
            NPC.noGravity = false;
            NPC.noTileCollide = false;
            NPC.rarity = 1;
            NPC.value = Item.buyPrice(0, 5, 0, 0);
        }

        public const string NPCInternalName = nameof(Rania);

        public override bool CanChat() => !IsPortalEjectionActive;

        public override bool CheckActive() => false;

        public override ITownNPCProfile TownNPCProfile() => _townProfile ??= new DirectionalHeadTownNpcProfile(Texture);

        public override bool CanBeHitByNPC(NPC attacker)
        {
            if (attacker == null || !attacker.active)
                return true;

            if (!attacker.friendly && !attacker.townNPC && attacker.damage > 0)
                return false;

            return true;
        }

        public override bool? CanBeHitByProjectile(Projectile projectile)
        {
            if (projectile == null || !projectile.active)
                return null;

            if (projectile.hostile && !projectile.friendly)
                return false;

            return null;
        }

        public override string GetChat()
        {

            if (Main.netMode == NetmodeID.MultiplayerClient)
            {
                LuxNet.RequestRaniaDialogue(ModContent.GetInstance<Luxcinder>(), NPC.whoAmI);
                return " ";
            }

            string scriptPath = RaniaDialogueService.PrepareDialogue(Main.LocalPlayer);

            if (DialogueAPI.Start(scriptPath, NPC))
                return " ";

            string fallback = Language.GetTextValue(ChatFallbackKey);
            if (string.IsNullOrWhiteSpace(fallback) || string.Equals(fallback, ChatFallbackKey, StringComparison.Ordinal))
                fallback = LuxcinderLanguageSystem.CultureName.StartsWith("zh") ? "（冉妮娅沉默不语）" : "(Rania stays silent.)";
            Main.npcChatText = fallback;
            return " ";
        }

        public override void FindFrame(int frameHeight)
        {
            if (IsPortalEjectionActive)
            {
                NPC.frameCounter = 0;
                NPC.frame.Y = 0;
                return;
            }
            NPC.frameCounter++;
            if (NPC.frameCounter >= 6.0)
            {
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
        }

        public override void AI()
        {
            if (DialogueAPI.IsActive && DialogueAPI.TargetNPC?.whoAmI == NPC.whoAmI && Main.LocalPlayer.active)
            {
                bool playerOnRight = Main.LocalPlayer.Center.X > NPC.Center.X;
                NPC.spriteDirection = playerOnRight ? -1 : 1;
                return;
            }

            if (NPC.velocity.X > 0)
                NPC.spriteDirection = -1;
            else if (NPC.velocity.X < 0)
                NPC.spriteDirection = 1;
        }

        private sealed class DirectionalHeadTownNpcProfile : ITownNPCProfile
        {
            private readonly Asset<Texture2D> _npcTexture;

            public DirectionalHeadTownNpcProfile(string npcTexturePath)
            {
                _npcTexture = ModContent.Request<Texture2D>(npcTexturePath);
            }

            public int RollVariation() => 0;

            public string GetNameForVariant(NPC npc) => npc.GivenOrTypeName;

            public Asset<Texture2D> GetTextureNPCShouldUse(NPC npc) => _npcTexture;

            public int GetHeadTextureIndex(NPC npc)
            {
                int normalIndex = NPC.TypeToDefaultHeadIndex(npc.type);
                if (normalIndex < 0 || _headFlipIndex < 0)
                    return normalIndex;

                return npc.spriteDirection == 1 ? _headFlipIndex : normalIndex;
            }
        }
    }
}
