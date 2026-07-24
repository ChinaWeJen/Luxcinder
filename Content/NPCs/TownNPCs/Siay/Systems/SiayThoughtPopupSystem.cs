#nullable enable
using System;
using System.Linq;
using Luxcinder.Functions.MissionSystem.Core;
using Luxcinder.Functions.MissionSystem.UI;
using Luxcinder.Functions.NPCChat2.Runtime;
using Luxcinder.Functions.NPCChat2.UI.Portraits;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.Localization;
using Terraria.UI.Chat;

namespace Luxcinder.Content.NPCs.TownNPCs.Siay;

/// <summary>
/// 希娅（Siay）头顶的“自言自语”文本：在对话结束后延迟 1~2 秒出现，并停留更久。
/// </summary>
internal sealed class SiayThoughtPopupSystem : ModSystem
{
	private sealed class Pending
	{
		public int NpcWhoAmI;
		public int NpcType;
		public string Text = string.Empty;
		public Color Color;
		public int DelayMinTicks;
		public int DelayMaxTicks;
		public bool WaitForDialogueEnd;
	}

	private sealed class Popup
	{
		public int NpcWhoAmI;
		public int NpcType;
		public string Text = string.Empty;
		public string WrappedText = string.Empty;
		public Color Color;
		public int AgeTicks;
		public int TotalTicks;
		public int DelayTicks;

		public float BaseScale;
		public float MaxWidth;
	}

	private static Pending? _pending;
	private static Popup? _active;

	private const float DelayMinSeconds = 1.0f;
	private const float DelayMaxSeconds = 2.0f;

	private const float FadeInSeconds = 0.18f;
	private const float HoldSeconds = 3.40f;
	private const float FadeOutSeconds = 0.78f;

	private const float BaseScale = 1.0f;
	private const float MaxWidthPixels = 360f;
	private const float HeadOffsetWorldPixels = 32f;

	private static readonly Color ThoughtColor = new(201, 184, 232);
	private const string ThoughtTextKey = "Mods.Luxcinder.NPCs.Siay.ThoughtPopup";

	public override void Load()
	{
		MissionAcceptanceEvents.OnConfirmed += OnMissionAccepted;
		DialogueAPI.OnDialogueEnd += OnDialogueEnd;
	}

	public override void Unload()
	{
		MissionAcceptanceEvents.OnConfirmed -= OnMissionAccepted;
		DialogueAPI.OnDialogueEnd -= OnDialogueEnd;
		_pending = null;
		_active = null;
	}

	private static void OnMissionAccepted(Mission mission)
	{
		if (mission == null || mission.Id != SiayMissions.Help)
			return;

		NPC npc = DialogueAPI.TargetNPC;
			string? scriptSourcePath = DialogueAPI.State?.Script?.SourcePath;
		bool isSiayContext = string.Equals(PortraitResolver.ResolveProfile(npc, scriptSourcePath)?.Id, nameof(Siay), StringComparison.Ordinal);

		int npcType = ModContent.NPCType<Siay>();
		int npcWhoAmI = -1;
		bool waitForDialogueEnd = false;

		if (isSiayContext && npc != null && npc.active)
		{
			npcType = npc.type;
			npcWhoAmI = npc.whoAmI;
			waitForDialogueEnd = DialogueAPI.IsActive;
		}

		_pending = new Pending
		{
			NpcWhoAmI = npcWhoAmI,
			NpcType = npcType,
			Text = GetThoughtText(),
			Color = ThoughtColor,
			DelayMinTicks = SecondsToTicks(DelayMinSeconds),
			DelayMaxTicks = SecondsToTicks(DelayMaxSeconds),
			WaitForDialogueEnd = waitForDialogueEnd,
		};

		if (!_pending.WaitForDialogueEnd)
			StartPopupFromPending();
	}

	private static void OnDialogueEnd()
	{
		if (_pending == null)
			return;

		if (!_pending.WaitForDialogueEnd)
			return;

		StartPopupFromPending();
	}

	private static void StartPopupFromPending()
	{
		if (_pending == null)
			return;

		int min = Math.Max(0, _pending.DelayMinTicks);
		int max = Math.Max(min, _pending.DelayMaxTicks);
		int delay = (min == max) ? min : Main.rand.Next(min, max + 1);

		int totalTicks = SecondsToTicks(FadeInSeconds + HoldSeconds + FadeOutSeconds);

		_active = new Popup
		{
			NpcWhoAmI = _pending.NpcWhoAmI,
			NpcType = _pending.NpcType,
			Text = _pending.Text,
			WrappedText = Wrap(_pending.Text, MaxWidthPixels, BaseScale),
			Color = _pending.Color,
			AgeTicks = 0,
			TotalTicks = totalTicks,
			DelayTicks = delay,
			BaseScale = BaseScale,
			MaxWidth = MaxWidthPixels,
		};

		_pending = null;
	}

	private static string GetThoughtText()
	{
		string value = Language.GetTextValue(ThoughtTextKey);
		if (string.IsNullOrWhiteSpace(value) || string.Equals(value, ThoughtTextKey, StringComparison.Ordinal))
			return "What should I do now?";
		return value;
	}

	public override void PostUpdateNPCs()
	{
		if (_active == null)
			return;

		if (_active.DelayTicks > 0)
		{
			_active.DelayTicks--;
			return;
		}

		_active.AgeTicks++;
		if (_active.AgeTicks >= _active.TotalTicks)
			_active = null;
	}

	public override void PostDrawInterface(SpriteBatch spriteBatch)
	{
		if (_active == null || _active.DelayTicks > 0)
			return;

		NPC? npc = ResolveNpc(_active);
		if (npc == null || !npc.active)
			return;

		float t = _active.AgeTicks / 60f;
		float alpha = ComputeAlpha(t, FadeInSeconds, HoldSeconds, FadeOutSeconds);
		if (alpha <= 0.001f)
			return;

		float totalSeconds = MathF.Max(0.001f, (FadeInSeconds + HoldSeconds + FadeOutSeconds));
		float life01 = MathHelper.Clamp(t / totalSeconds, 0f, 1f);

		float popT = MathF.Min(1f, t / 0.22f);
		float pop01 = SmootherStep01(popT);

		float bounceY = -MathF.Sin(pop01 * MathF.PI) * 10f;
		float driftY = -6f * life01;
		float wobbleX = MathF.Sin((t + 0.15f) * 3.2f) * (1f - life01) * 2.0f;
		float scale = _active.BaseScale * (1f + 0.08f * MathF.Sin(pop01 * MathF.PI));

		Vector2 worldPos = npc.Top + new Vector2(0f, -HeadOffsetWorldPixels);
		Vector2 uiPos = WorldToUi(worldPos);
		uiPos += new Vector2(wobbleX, 2f + bounceY + driftY);

		DynamicSpriteFont font = FontAssets.MouseText.Value;
		string drawText = _active.WrappedText;
		Vector2 size = ChatManager.GetStringSize(font, drawText, Vector2.One) * scale;

		Vector2 pos = uiPos - new Vector2(size.X * 0.5f, size.Y);

		var color = _active.Color * alpha;
		var shadow = new Color(0, 0, 0, (byte)(200 * alpha));

		TextSnippet[] snippets = ChatManager.ParseMessage(drawText, color).ToArray();
		ChatManager.ConvertNormalSnippets(snippets);

		ChatManager.DrawColorCodedStringShadow(
			spriteBatch,
			font,
			snippets,
			pos,
			shadow,
			0f,
			Vector2.Zero,
			new Vector2(scale),
			-1f,
			1.5f);

		ChatManager.DrawColorCodedString(
			spriteBatch,
			font,
			snippets,
			pos,
			color,
			0f,
			Vector2.Zero,
			new Vector2(scale),
			out _,
			-1f);
	}

	private static NPC? ResolveNpc(Popup popup)
	{
		if ((uint)popup.NpcWhoAmI < (uint)Main.maxNPCs)
		{
			NPC n = Main.npc[popup.NpcWhoAmI];
			if (n != null && n.active && n.type == popup.NpcType)
				return n;
		}

		NPC? best = null;
		float bestDistSq = 1600f * 1600f;
		Vector2 near = Main.LocalPlayer?.Center ?? Vector2.Zero;

		for (int i = 0; i < Main.maxNPCs; i++)
		{
			NPC n = Main.npc[i];
			if (!n.active || n.type != popup.NpcType)
				continue;

			float d = Vector2.DistanceSquared(n.Center, near);
			if (d >= bestDistSq)
				continue;

			bestDistSq = d;
			best = n;
		}

		return best;
	}

	private static Vector2 WorldToUi(Vector2 worldPos)
	{
		Vector2 screen = worldPos - Main.screenPosition;
		Vector2 zoomed = Vector2.Transform(screen, Main.GameViewMatrix.ZoomMatrix);
		return Vector2.Transform(zoomed, Matrix.Invert(Main.UIScaleMatrix));
	}

	private static float ComputeAlpha(float t, float fadeIn, float hold, float fadeOut)
	{
		if (t < 0f)
			return 0f;

		if (fadeIn > 0f && t < fadeIn)
			return SmootherStep01(t / fadeIn);

		float endHold = fadeIn + hold;
		if (t <= endHold)
			return 1f;

		float end = endHold + fadeOut;
		if (fadeOut > 0f && t < end)
			return 1f - SmootherStep01((t - endHold) / fadeOut);

		return 0f;
	}

	private static float SmootherStep01(float x)
	{
		x = MathHelper.Clamp(x, 0f, 1f);
		return x * x * x * (x * (x * 6f - 15f) + 10f);
	}

	private static int SecondsToTicks(float seconds)
		=> (int)MathF.Ceiling(MathF.Max(0f, seconds) * 60f);

	private static string Wrap(string text, float maxWidthPixels, float scale)
	{
		if (string.IsNullOrEmpty(text))
			return string.Empty;

		DynamicSpriteFont font = FontAssets.MouseText.Value;
		float width = MathF.Max(1f, maxWidthPixels / MathF.Max(0.01f, scale));
		return font.CreateWrappedText(text, width);
	}
}
