using System;
#nullable enable
using System.IO;
using Luxcinder.Content.Effects;
using Luxcinder.Content.Items.Debug;
using Luxcinder.Functions.Net;
using Luxcinder.Functions.NPCChat2.Runtime;
using Luxcinder.Functions.UISystem;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.TownNPCs.Siay
{
    [AutoloadHead]
    public class Siay : ModNPC
    {
        private const string ChatFallbackKey = "Mods.Luxcinder.NPCs.Siay.ChatFallback";

        public override string HeadTexture => SiayAssetPaths.Head;

        private static int _headFlipIndex = -1;
        private static ITownNPCProfile? _townProfile;
        private bool _portalEjectionActive;
        private int _portalEjectionTicks;

        internal const float PortalEjectionStartScale = 0.90f;
        internal const float PortalEjectionStartRotation = -0.31415927f;
        internal static readonly Vector2 PortalEjectionVelocity = new(-9.2f, -8.4f);
        internal bool IsPortalEjectionActive => _portalEjectionActive;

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
            NPC.noGravity = false;
            NPC.noTileCollide = false;
            NPC.rarity = 1;
            NPC.value = Item.buyPrice(0, 5, 0, 0);
        }

        public const string NPCInternalName = nameof(Siay);

        public override bool CanChat() => !_portalEjectionActive;

        public override bool CheckActive() => false;

        public override ITownNPCProfile TownNPCProfile() => _townProfile ??= new DirectionalHeadTownNpcProfile(Texture);

        public override bool CanBeHitByNPC(NPC attacker)
        {
            if (attacker == null || !attacker.active)
                return true;

            // 只屏蔽敌对生物（接触伤害）。环境伤害、脚本杀等不在这里处理。
            if (!attacker.friendly && !attacker.townNPC && attacker.damage > 0)
                return false;

            return true;
        }

        public override bool? CanBeHitByProjectile(Projectile projectile)
        {
            if (projectile == null || !projectile.active)
                return null;

            // 屏蔽敌对生物的投射物伤害（大多数怪物子弹都是 hostile=true）。
            if (projectile.hostile && !projectile.friendly)
                return false;

            return null;
        }

        public override string GetChat()
        {
            // 调试器：手持调试道具时打开脚本选择 UI
            if (Main.LocalPlayer.HeldItem?.type == ModContent.ItemType<DialogueScriptDebugger>())
            {
                var layer = LuxUISystem.GetUI<DebugDialogueLayer>();
                layer.SetNPC(NPC);
                LuxUISystem.SetActive<DebugDialogueLayer>(true);
                Main.CloseNPCChatOrSign();
                return " ";
            }

            // Multiplayer: server decides (turn-in + stage), client only requests.
            if (Main.netMode == NetmodeID.MultiplayerClient)
            {
                LuxNet.RequestSiayDialogue(ModContent.GetInstance<Luxcinder>(), NPC.whoAmI);
                return " ";
            }

            // Singleplayer: auto turn-in before selecting script.
            SiayHelpBooksTurnIn.TryAutoTurnInAndMaybeComplete(Main.LocalPlayer, out _);

            // 根据任务状态选择脚本
            string scriptPath = SiayDialogueSelector.GetDialogueScriptPath(Main.LocalPlayer);

            if (DialogueAPI.Start(scriptPath, NPC))
                return " ";

            // 回退到默认消息
            string fallback = Language.GetTextValue(ChatFallbackKey);
            if (string.IsNullOrWhiteSpace(fallback) || string.Equals(fallback, ChatFallbackKey, StringComparison.Ordinal))
                fallback = Language.ActiveCulture.Name.StartsWith("zh") ? "（希娅沉默不语）" : "(Siay stays silent.)";
            Main.npcChatText = fallback;
            return " ";
        }

        internal void BeginPortalEjection(Vector2 velocity)
        {
            _portalEjectionActive = true;
            _portalEjectionTicks = 0;
            NPC.velocity = velocity;
            NPC.noGravity = true;
            NPC.noTileCollide = true;
            NPC.dontTakeDamage = true;
            NPC.scale = PortalEjectionStartScale;
            NPC.rotation = PortalEjectionStartRotation;
            NPC.direction = -1;
            NPC.spriteDirection = 1;
            NPC.netUpdate = true;
        }

        public override bool PreAI()
        {
            if (!_portalEjectionActive)
                return true;

            _portalEjectionTicks++;
            NPC.noGravity = true;
            NPC.noTileCollide = _portalEjectionTicks <= 14;
            float launchBlend = MathHelper.Clamp((_portalEjectionTicks - 1f) / 18f, 0f, 1f);
            NPC.scale = MathHelper.Lerp(PortalEjectionStartScale, 1f, launchBlend);
            NPC.velocity.Y = Math.Min(12.5f, NPC.velocity.Y + 0.34f);
            float ballisticRotation = MathHelper.WrapAngle(NPC.velocity.ToRotation() + MathHelper.Pi) * 0.22f;
            NPC.rotation = MathHelper.Lerp(PortalEjectionStartRotation, ballisticRotation, SmoothStep(launchBlend));
            NPC.direction = -1;
            NPC.spriteDirection = 1;

            bool grounded = _portalEjectionTicks > 20 &&
                NPC.velocity.Y >= 0f &&
                (NPC.collideY || Collision.SolidCollision(new Vector2(NPC.position.X, NPC.Bottom.Y), NPC.width, 4));
            if (grounded || _portalEjectionTicks >= 210)
                FinishPortalEjection(grounded);

            return false;
        }

        private void FinishPortalEjection(bool landed)
        {
            _portalEjectionActive = false;
            NPC.noGravity = false;
            NPC.noTileCollide = false;
            NPC.dontTakeDamage = false;
            NPC.scale = 1f;
            NPC.rotation = 0f;
            if (landed)
                NPC.velocity = Vector2.Zero;

            if (Main.netMode != NetmodeID.Server && landed)
            {
                ScreenShakeSystem.ShakeAt(NPC.Bottom, 4.8f, 1050f);
                SoundEngine.PlaySound(SoundID.Item10 with { Volume = 0.52f, Pitch = -0.18f }, NPC.Bottom);
            }

            if (Main.netMode != NetmodeID.MultiplayerClient)
                NPC.netUpdate = true;
        }

        public override void SendExtraAI(BinaryWriter writer)
        {
            writer.Write(_portalEjectionActive);
            writer.Write((ushort)Math.Clamp(_portalEjectionTicks, 0, ushort.MaxValue));
        }

        public override void ReceiveExtraAI(BinaryReader reader)
        {
            _portalEjectionActive = reader.ReadBoolean();
            _portalEjectionTicks = reader.ReadUInt16();
        }

        private static float SmoothStep(float value)
        {
            value = MathHelper.Clamp(value, 0f, 1f);
            return value * value * (3f - 2f * value);
        }

        public override void FindFrame(int frameHeight)
        {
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

                // Terraria 的绘制通常在 spriteDirection == 1 时进行水平翻转。
                // 假定 SiayHead.png 为“未翻转”的朝向，SiayHead_Flip.png 为其水平镜像。
                return npc.spriteDirection == 1 ? _headFlipIndex : normalIndex;
            }
        }
    }
}

