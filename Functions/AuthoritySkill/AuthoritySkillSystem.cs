using System;
using System.Collections.Generic;
using Luxcinder.Functions.Networking;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;

namespace Luxcinder.Functions.AuthoritySkill;

public sealed class AuthoritySkillSystem : ModSystem
{
    private const string Stone0Path = "Luxcinder/Assets/Textures/AquariusMirusAuthoritySkill/PhantomStone0";
    private const string Stone1Path = "Luxcinder/Assets/Textures/AquariusMirusAuthoritySkill/PhantomStone1";
    private const string Stone2Path = "Luxcinder/Assets/Textures/AquariusMirusAuthoritySkill/PhantomStone2";
    private const string Stone3Path = "Luxcinder/Assets/Textures/AquariusMirusAuthoritySkill/PhantomStone3";
    private const string Stone4Path = "Luxcinder/Assets/Textures/AquariusMirusAuthoritySkill/PhantomStone4";
    private const string TimerBar0Path = "Luxcinder/Assets/Textures/AquariusMirusAuthoritySkill/TimerBar0";
    private const string TimerBar1Path = "Luxcinder/Assets/Textures/AquariusMirusAuthoritySkill/TimerBar1";
    private const string BackgroundPanelPath = "Luxcinder/Assets/Textures/AquariusMirusAuthoritySkill/BackgroundPanel";
    private const string Prompt = "似乎有个声音在指引你...";
    private const int MinimumSequenceLength = 4;
    private const int MaximumSequenceLength = 6;
    private const int DemonstrationStepTicks = 42;
    private const int InputTimeTicks = 600;
    private const int FlashTicks = 24;
    private const int ErrorRevealTicks = 30;

    private static Asset<Texture2D> _inactive;
    private static Asset<Texture2D> _active;
    private static Asset<Texture2D> _clicked;
    private static Asset<Texture2D> _hovered;
    private static Asset<Texture2D> _error;
    private static Asset<Texture2D> _timerEmpty;
    private static Asset<Texture2D> _timerFill;
    private static Asset<Texture2D> _backgroundPanel;
    private enum PuzzleState
    {
        Inactive,
        Demonstrating,
        AwaitingInput,
        Success,
        Failure
    }

    private static readonly byte[] Sequence = new byte[MaximumSequenceLength];
    private static PuzzleState _state;
    private static int _npcWhoAmI = -1;
    private static int _sequenceLength;
    private static int _inputIndex;
    private static int _ticks;
    private static bool _activePuzzle;
    private static bool _mouseWasDown;
    private static bool _pWasDown;
    private static int _flashTicks;
    private static int _errorRevealTicks;
    private static int _errorStoneIndex = -1;
    private static int _lastDemoIndex = -1;
    private static readonly byte[] ClickCounts = new byte[4];

    internal static bool IsActive => _activePuzzle;
    internal static bool IsBlocking => _activePuzzle;
    internal static bool IsActiveForNpc(int npcWhoAmI) => _activePuzzle && (_npcWhoAmI < 0 || _npcWhoAmI == npcWhoAmI);

    public override void OnModLoad()
    {
        if (!Main.dedServ)
        {
            _inactive = ModContent.Request<Texture2D>(Stone0Path, AssetRequestMode.AsyncLoad);
            _active = ModContent.Request<Texture2D>(Stone1Path, AssetRequestMode.AsyncLoad);
            _clicked = ModContent.Request<Texture2D>(Stone2Path, AssetRequestMode.AsyncLoad);
            _hovered = ModContent.Request<Texture2D>(Stone3Path, AssetRequestMode.AsyncLoad);
            _error = ModContent.Request<Texture2D>(Stone4Path, AssetRequestMode.AsyncLoad);
            _timerEmpty = ModContent.Request<Texture2D>(TimerBar0Path, AssetRequestMode.AsyncLoad);
            _timerFill = ModContent.Request<Texture2D>(TimerBar1Path, AssetRequestMode.AsyncLoad);
            _backgroundPanel = ModContent.Request<Texture2D>(BackgroundPanelPath, AssetRequestMode.AsyncLoad);
        }
    }

    public override void OnModUnload()
    {
        _inactive = null;
        _active = null;
        _clicked = null;
        _hovered = null;
        _error = null;
        _timerEmpty = null;
        _timerFill = null;
        _backgroundPanel = null;
        Reset();
    }

    public override void OnWorldUnload() => Reset();

    public override void UpdateUI(GameTime gameTime)
    {
        if (Main.gameMenu || Main.LocalPlayer == null)
        {
            _mouseWasDown = false;
            _pWasDown = false;
            return;
        }

        bool pDown = Main.keyState.IsKeyDown(Keys.P);
        if (pDown && !_pWasDown && !_activePuzzle)
            RequestStart();
        _pWasDown = pDown;

        if (_flashTicks > 0)
            _flashTicks--;

        if (_errorRevealTicks > 0)
        {
            _errorRevealTicks--;
            if (_errorRevealTicks == 0)
            {
                if (Main.netMode == NetmodeID.SinglePlayer)
                    CompleteFailure();
                else
                {
                    _flashTicks = FlashTicks;
                    Reset();
                }
            }
            return;
        }

        if (!_activePuzzle)
            return;

        _ticks++;
        int demonstrationTicks = _sequenceLength * DemonstrationStepTicks;
        if (Main.netMode == NetmodeID.SinglePlayer && _ticks >= demonstrationTicks + InputTimeTicks)
        {
            Main.LocalPlayer.statLife = Math.Max(0, Main.LocalPlayer.statLife - 50);
            Main.LocalPlayer.AddBuff(BuffID.Darkness, 300);
            SoundEngine.PlaySound(SoundID.DD2_WitherBeastCrystalImpact);
            _flashTicks = FlashTicks;
            Reset();
            return;
        }
        if (_ticks >= demonstrationTicks)
        {
            _state = PuzzleState.AwaitingInput;
            bool mouseDown = Main.mouseLeft;
            if (mouseDown && !_mouseWasDown)
            {
                int index = HitTest(Main.mouseX, Main.mouseY);
                if (index >= 0)
                    SendClick((byte)index);
            }
            _mouseWasDown = mouseDown;
        }
        else
        {
            int demoIndex = _ticks / DemonstrationStepTicks;
            if (demoIndex != _lastDemoIndex && demoIndex < _sequenceLength)
            {
                _lastDemoIndex = demoIndex;
                PlayStoneTone(Sequence[demoIndex]);
            }
            _mouseWasDown = Main.mouseLeft;
        }
    }

    public override void PostUpdatePlayers()
    {
        if (Main.netMode == NetmodeID.Server && _activePuzzle && _errorRevealTicks > 0)
        {
            _errorRevealTicks--;
            if (_errorRevealTicks == 0)
                CompleteFailure();
            return;
        }

        if (Main.netMode == NetmodeID.Server && _activePuzzle)
        {
            _ticks++;
            if (_ticks >= _sequenceLength * DemonstrationStepTicks + InputTimeTicks)
            {
                ApplyFailurePenalty();
                LuxNet.SendAuthoritySkillResult(ModContent.GetInstance<Luxcinder>(), 0);
                Reset();
            }
        }
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int cursor = layers.FindIndex(layer => layer.Name.Equals("Vanilla: Mouse Text"));
        var layer = new LegacyGameInterfaceLayer("Luxcinder: Authority Skill", () =>
        {
            DrawOverlay(Main.spriteBatch);
            return true;
        }, InterfaceScaleType.None);
        if (cursor >= 0)
            layers.Insert(cursor, layer);
        else
            layers.Add(layer);
    }

    internal static void ReceiveStart(short npcWhoAmI, byte[] sequence)
    {
        if (sequence == null || sequence.Length is < MinimumSequenceLength or > MaximumSequenceLength)
            return;
        Array.Copy(sequence, Sequence, sequence.Length);
        _npcWhoAmI = npcWhoAmI;
        _sequenceLength = sequence.Length;
        _inputIndex = 0;
        _ticks = 0;
        _activePuzzle = true;
        _state = PuzzleState.Demonstrating;
        _mouseWasDown = false;
        _flashTicks = 0;
        _lastDemoIndex = -1;
        Array.Clear(ClickCounts, 0, ClickCounts.Length);
    }

    internal static void ServerStart(Mod mod)
    {
        if (Main.netMode != NetmodeID.Server || _activePuzzle)
            return;
        byte[] sequence = CreateSequence(4);
        ReceiveStart(-1, sequence);
        LuxNet.SendAuthoritySkillStart(mod, -1, sequence);
    }

    /// <summary>
    /// Starts the shared authority puzzle from server-side gameplay logic.
    /// Unlike the player shortcut, this also supports single-player worlds.
    /// </summary>
    internal static void StartForBoss(Mod mod, int npcWhoAmI, int sequenceLength)
    {
        if (_activePuzzle || mod == null)
            return;

        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            ReceiveStart((short)npcWhoAmI, CreateSequence(sequenceLength));
            return;
        }

        if (Main.netMode == NetmodeID.Server)
        {
            byte[] sequence = CreateSequence(sequenceLength);
            ReceiveStart((short)npcWhoAmI, sequence);
            LuxNet.SendAuthoritySkillStart(mod, (short)npcWhoAmI, sequence);
        }
    }

    internal static void ReceiveResult(byte result)
    {
        if (!_activePuzzle)
            return;
        if (result == 0)
        {
            _flashTicks = FlashTicks;
            _state = PuzzleState.Failure;
            Reset();
            return;
        }
        _state = PuzzleState.Success;
        Reset();
    }

    internal static void ReceiveClickFeedback(byte stoneIndex, byte clickCount)
    {
        if (stoneIndex < ClickCounts.Length)
            ClickCounts[stoneIndex] = clickCount;
    }

    internal static void ReceiveErrorFeedback(byte stoneIndex)
    {
        if (!_activePuzzle || stoneIndex >= 4)
            return;
        _errorStoneIndex = stoneIndex;
        _errorRevealTicks = ErrorRevealTicks;
        _state = PuzzleState.Failure;
    }

    internal static bool TryHandleClick(int whoAmI, byte stoneIndex)
    {
        if (Main.netMode != NetmodeID.Server || !_activePuzzle || stoneIndex >= 4)
            return false;
        if (_ticks < _sequenceLength * DemonstrationStepTicks)
            return false;
        _state = PuzzleState.AwaitingInput;

        if (stoneIndex != Sequence[_inputIndex])
        {
            _errorStoneIndex = stoneIndex;
            _errorRevealTicks = ErrorRevealTicks;
            _state = PuzzleState.Failure;
            LuxNet.SendAuthoritySkillErrorFeedback(ModContent.GetInstance<Luxcinder>(), stoneIndex);
            return true;
        }

        _inputIndex++;
        PlayStoneTone(stoneIndex);
        RegisterClickFeedback(stoneIndex);
        if (_inputIndex >= _sequenceLength)
        {
            ApplySuccessEffect();
            LuxNet.SendAuthoritySkillResult(ModContent.GetInstance<Luxcinder>(), 1);
            Reset();
        }
        return true;
    }

    private static void RequestStart()
    {
        Luxcinder mod = ModContent.GetInstance<Luxcinder>();
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            ReceiveStart(-1, CreateSequence(4));
            return;
        }

        ModPacket packet = mod.GetPacket();
        packet.Write((byte)LuxPacketId.AuthoritySkill_RequestStart);
        packet.Send();
    }

    private static void SendClick(byte index)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            TryHandleLocalClick(index);
            return;
        }
        ModPacket packet = ModContent.GetInstance<Luxcinder>().GetPacket();
        packet.Write((byte)LuxPacketId.AuthoritySkill_Click);
        packet.Write(index);
        packet.Send();
    }

    private static void TryHandleLocalClick(byte index)
    {
        if (index != Sequence[_inputIndex])
        {
            _errorStoneIndex = index;
            _errorRevealTicks = ErrorRevealTicks;
            _state = PuzzleState.Failure;
            return;
        }
        _inputIndex++;
        PlayStoneTone(index);
        RegisterClickFeedback(index);
        if (_inputIndex >= _sequenceLength)
        {
            ApplySuccessEffect();
            SoundEngine.PlaySound(SoundID.MenuOpen with { Pitch = 0.25f });
            Reset();
        }
    }

    private static void ApplyFailurePenalty()
    {
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player player = Main.player[i];
            if (player == null || !player.active)
                continue;
            player.statLife = Math.Max(0, player.statLife - 50);
            player.AddBuff(BuffID.Darkness, 300);
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.SyncPlayer, -1, -1, null, i);
        }
        SoundEngine.PlaySound(SoundID.DD2_WitherBeastCrystalImpact);
    }

    private static void CompleteFailure()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        ApplyFailurePenalty();
        _flashTicks = FlashTicks;
        if (Main.netMode == NetmodeID.Server)
            LuxNet.SendAuthoritySkillResult(ModContent.GetInstance<Luxcinder>(), 0);
        Reset();
    }

    private static void ApplySuccessEffect()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || _npcWhoAmI < 0 || _npcWhoAmI >= Main.maxNPCs)
            return;

        NPC npc = Main.npc[_npcWhoAmI];
        if (npc == null || !npc.active)
            return;

        int damage = Math.Max(1, (int)MathF.Ceiling(npc.lifeMax * 0.10f));
        npc.life = Math.Max(0, npc.life - damage);
        npc.HitEffect(0, damage);
        npc.netUpdate = true;
        if (npc.life <= 0)
            npc.checkDead();
    }

    private static byte[] CreateSequence(int length)
    {
        byte[] sequence = new byte[length];
        for (int i = 0; i < sequence.Length; i++)
            sequence[i] = (byte)Main.rand.Next(4);
        return sequence;
    }

    private static void PlayStoneTone(byte stoneIndex)
    {
        float pitch = stoneIndex switch
        {
            0 => -0.35f,
            1 => -0.12f,
            2 => 0.12f,
            _ => 0.35f
        };
        SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = pitch, Volume = 0.8f });
    }

    private static void RegisterClickFeedback(byte stoneIndex)
    {
        if (stoneIndex >= ClickCounts.Length)
            return;

        byte clickCount = (byte)Math.Min(byte.MaxValue, ClickCounts[stoneIndex] + 1);
        ClickCounts[stoneIndex] = clickCount;
        if (Main.netMode == NetmodeID.Server)
            LuxNet.SendAuthoritySkillClickFeedback(ModContent.GetInstance<Luxcinder>(), stoneIndex, clickCount);
    }

    private static void Reset()
    {
        _activePuzzle = false;
        _state = PuzzleState.Inactive;
        _npcWhoAmI = -1;
        _sequenceLength = 0;
        _inputIndex = 0;
        _ticks = 0;
        _mouseWasDown = false;
        _lastDemoIndex = -1;
        Array.Clear(ClickCounts, 0, ClickCounts.Length);
        _errorRevealTicks = 0;
        _errorStoneIndex = -1;
    }

    private static int HitTest(int mouseX, int mouseY)
    {
        Rectangle[] bounds = GetStoneBounds();
        for (int i = 0; i < bounds.Length; i++)
            if (bounds[i].Contains(mouseX, mouseY))
                return i;
        return -1;
    }

    private static Rectangle[] GetStoneBounds()
    {
        Rectangle panel = GetPanelBounds();
        int size = Math.Max(64, (int)Math.Min(panel.Width * 0.29f, panel.Height * 0.25f));
        int gap = Math.Max(18, size / 10);
        int left = panel.Center.X - size - gap / 2;
        int top = panel.Center.Y - size - gap / 2 - panel.Height / 20;
        return new[]
        {
            new Rectangle(left, top, size, size),
            new Rectangle(left + size + gap, top, size, size),
            new Rectangle(left, top + size + gap, size, size),
            new Rectangle(left + size + gap, top + size + gap, size, size)
        };
    }

    private static void DrawOverlay(SpriteBatch spriteBatch)
    {
        if ((!_activePuzzle && _flashTicks <= 0) || spriteBatch == null || _inactive?.Value == null || _active?.Value == null ||
            _clicked?.Value == null || _hovered?.Value == null || _error?.Value == null ||
            _timerEmpty?.Value == null || _timerFill?.Value == null || _backgroundPanel?.Value == null)
            return;

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        spriteBatch.Draw(pixel, new Rectangle(0, 0, Main.screenWidth, Main.screenHeight), Color.Black * 0.92f);

        Rectangle panel = GetPanelBounds();
        if (_activePuzzle)
            spriteBatch.Draw(_backgroundPanel.Value, panel, new Rectangle(0, 0, _backgroundPanel.Value.Width, _backgroundPanel.Value.Height), Color.White);

        if (!_activePuzzle)
        {
            float flashOpacity = 0.28f + 0.32f * (_flashTicks / (float)FlashTicks);
            spriteBatch.Draw(pixel, new Rectangle(0, 0, Main.screenWidth, Main.screenHeight), Color.Red * flashOpacity);
            return;
        }

        Rectangle[] bounds = GetStoneBounds();
        int demonstrationTicks = _sequenceLength * DemonstrationStepTicks;
        int lit = _ticks < demonstrationTicks
            ? Sequence[Math.Min(_sequenceLength - 1, _ticks / DemonstrationStepTicks)]
            : -1;
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        for (int i = 0; i < bounds.Length; i++)
        {
            Texture2D texture;
            if (_state == PuzzleState.Failure && i == _errorStoneIndex)
                texture = _error.Value;
            else if (i == lit)
                texture = _active.Value;
            else if (_state == PuzzleState.AwaitingInput && ClickCounts[i] > 0)
                texture = _clicked.Value;
            else if (_state == PuzzleState.AwaitingInput && bounds[i].Contains(Main.mouseX, Main.mouseY))
                texture = _hovered.Value;
            else
                texture = _inactive.Value;
            Rectangle source = new(0, 0, texture.Width, texture.Height);
            spriteBatch.Draw(texture, bounds[i], source, Color.White);

            if (_state == PuzzleState.AwaitingInput && ClickCounts[i] >= 2)
            {
                string countText = ClickCounts[i].ToString();
                Vector2 countSize = font.MeasureString(countText) * 1.65f;
                Vector2 countPosition = new(bounds[i].Center.X - countSize.X / 2f, bounds[i].Center.Y - countSize.Y / 2f);
                Utils.DrawBorderString(spriteBatch, countText, countPosition, Color.White, 1.65f);
            }
        }

        Vector2 textSize = font.MeasureString(Prompt);
        Vector2 position = new(Main.screenWidth / 2f - textSize.X / 2f,
            bounds[2].Bottom + Math.Max(14, panel.Height / 36f));
        Utils.DrawBorderString(spriteBatch, Prompt, position, Color.White, 1.15f);

        DrawTimerBar(spriteBatch, panel, bounds[2].Bottom + Math.Max(48, (int)(panel.Height / 12f)));

        if (_flashTicks > 0)
        {
            float opacity = 0.28f + 0.32f * (_flashTicks / (float)FlashTicks);
            spriteBatch.Draw(pixel, new Rectangle(0, 0, Main.screenWidth, Main.screenHeight), Color.Red * opacity);
        }
    }

    private static Rectangle GetPanelBounds()
    {
        int width = Math.Min((int)(Main.screenWidth * 0.78f), 980);
        int height = Math.Min((int)(Main.screenHeight * 0.86f), 760);
        width = Math.Max(360, width);
        height = Math.Max(360, height);
        return new Rectangle(Main.screenWidth / 2 - width / 2, Main.screenHeight / 2 - height / 2, width, height);
    }

    private static void DrawTimerBar(SpriteBatch spriteBatch, Rectangle panel, int y)
    {
        int width = (int)(panel.Width * 0.68f);
        int height = Math.Max(12, (int)(width * _timerEmpty.Value.Height / (float)_timerEmpty.Value.Width));
        Rectangle bar = new(panel.Center.X - width / 2, y, width, height);
        spriteBatch.Draw(_timerEmpty.Value, bar, new Rectangle(0, 0, _timerEmpty.Value.Width, _timerEmpty.Value.Height), Color.White);

        int demonstrationTicks = _sequenceLength * DemonstrationStepTicks;
        float remaining = MathHelper.Clamp(1f - (_ticks - demonstrationTicks) / (float)InputTimeTicks, 0f, 1f);
        int fillWidth = (int)(bar.Width * remaining);
        if (fillWidth <= 0)
            return;

        Rectangle destination = new(bar.X, bar.Y, fillWidth, bar.Height);
        Rectangle source = new(0, 0, Math.Max(1, (int)(_timerFill.Value.Width * remaining)), _timerFill.Value.Height);
        spriteBatch.Draw(_timerFill.Value, destination, source, Color.White);
    }
}
