using System;
using System.Collections.Generic;
using Luxcinder.Configs;
using Luxcinder.Core.Renderer;
using Luxcinder.Functions.MissionSystem.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.Audio;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Functions.MissionSystem.UI;

/// <summary>
/// 任务提示条：接取/完成时在屏幕左下方弹出，左侧滑入，点击或超时后淡出关闭。
/// </summary>
internal sealed class MissionPromptToastSystem : ModSystem
{
	public override bool IsLoadingEnabled(Mod mod) => !Main.dedServ;

	private enum PromptKind : byte
	{
		Accepted = 0,
		Completed = 1,
		Blueprint = 2,
	}

	private enum PromptState : byte
	{
		Entering = 0,
		Holding = 1,
		Exiting = 2,
	}

	private sealed class Prompt
	{
		public PromptKind Kind;
		public string MissionName = "";
		public float StateTime;
		public float HoldTime;
		public PromptState State;
		public float HoverProgress;
		public float PressProgress;
	}

	// --- 可调参数（你说“最好可调”就把关键位全拎出来） ---
	// 整体缩放：贴图 + 文本一起放大。
	private const float PromptScale = 2.0f;

	private const float TargetXUiPixels = 18f;
	private const float TargetYFromBottomUiPixels = 240f; // 越大越往上
	// “整体再向上移动 50%”：等价于把离底部的距离乘以 1.5
	private const float UpFromBottomMultiplier = 1.5f;

	private const float EnterSeconds = 0.28f;
	private const float ExitSeconds = 0.35f;
	private const float AutoCloseSeconds = 5f; // 5 秒

	private const float MinimumHoldSeconds = 0.8f;
	private const float SlideOffscreenPaddingUiPixels = 24f;
	private const float HoverScaleMultiplier = 1.03f;
	private const float PressScaleMultiplier = 0.97f;
	private const float HoverResponse = 18f;
	private const float PressResponse = 28f;

	// 文本锚点：贴图“中间偏右一点点”
	private const float TextAnchorXFraction = 0.60f;
	private const float TextAnchorYFraction = 0.50f;
	// 文字微调：左移、下移一点
	private static readonly Vector2 TextNudgeUiPixels = new(-8f, 6f);
	// 文字缩小 50%
	private const float TextScale = 0.475f; // 会再乘 PromptScale
	private const float TextMaxWidthFraction = 0.72f;

	// Hover 提示（鼠标移上去显示）
	private const string HoverHintKey = "Mods.Luxcinder.MissionSystem.Acknowledge";
	private const string AcceptedPrefixKey = "Mods.Luxcinder.MissionSystem.Prompt.AcceptedPrefix";
	private const string CompletedPrefixKey = "Mods.Luxcinder.MissionSystem.Prompt.CompletedPrefix";
	private const string BlueprintFormatKey = "Mods.Luxcinder.MissionSystem.Prompt.BlueprintFormat";
	private const float HoverHintScale = 0.82f; // 会再乘 PromptScale
	private const float HoverHintYOffsetUiPixels = -10f;

	private static readonly Color AcceptedColor = new(201, 184, 232);
	private static readonly Color CompletedColor = new(180, 255, 190);
	private static readonly Color BlueprintColor = new(255, 215, 90);

	private static readonly Queue<Prompt> Queue = new();
	private static Prompt _active;

	private static Asset<Texture2D> _bgAsset;

	public override void OnModLoad()
	{
		if (Main.dedServ)
			return;

		_bgAsset = ModContent.Request<Texture2D>(
			MissionAssetPaths.HudMissionPrompt,
			AssetRequestMode.AsyncLoad);
	}

	public override void OnModUnload()
	{
		Queue.Clear();
		_active = null;
		_bgAsset = null;
	}

	public static void ShowAccepted(Mission mission) => Enqueue(PromptKind.Accepted, mission);

	public static void ShowCompleted(Mission mission) => Enqueue(PromptKind.Completed, mission);

	public static void ShowBlueprint(string blueprintName) => Enqueue(PromptKind.Blueprint, blueprintName);

	private static void Enqueue(PromptKind kind, Mission mission)
	{
		if (Main.dedServ || mission == null)
			return;

		string missionName = mission.Name?.Value ?? mission.Id ?? "";
		Enqueue(kind, missionName);
	}

	private static void Enqueue(PromptKind kind, string subjectName)
	{
		if (Main.dedServ)
			return;

		subjectName = subjectName?.Trim() ?? "";
		if (subjectName.Length == 0)
			return;

		Queue.Enqueue(new Prompt
		{
			Kind = kind,
			MissionName = subjectName,
			State = PromptState.Entering,
			StateTime = 0f,
			HoldTime = 0f,
		});

		// 关键体验：新的提示到来时，不要被“上一条 5 分钟”卡死。
		// 这里让当前提示进入淡出，下一条会很快接上。
	}

	public override void UpdateUI(GameTime gameTime)
	{
		if (Main.dedServ)
			return;

		// 只在游戏内工作（菜单里不弹）
		if (Main.gameMenu)
			return;

		if (Main.LocalPlayer == null)
			return;

		float dt = 1f / 60f;
		try { dt = (float)gameTime.ElapsedGameTime.TotalSeconds; } catch { dt = 1f / 60f; }
		dt = MathHelper.Clamp(dt, 0f, 0.25f);

		if (_active == null && Queue.Count > 0)
		{
			_active = Queue.Dequeue();
			TryPlayPromptSound(_active.Kind);
		}

		if (_active == null)
			return;

		UpdateInteraction(dt);

		_active.StateTime += dt;

		switch (_active.State)
		{
			case PromptState.Entering:
				if (_active.StateTime >= EnterSeconds)
					SwitchState(PromptState.Holding);
				break;

			case PromptState.Holding:
				_active.HoldTime += dt;
				if (_active.HoldTime >= AutoCloseSeconds ||
					(Queue.Count > 0 && _active.HoldTime >= MinimumHoldSeconds))
					BeginExit();
				break;

			case PromptState.Exiting:
				if (_active.StateTime >= ExitSeconds)
					_active = null;
				break;
		}
	}

	private static void UpdateInteraction(float dt)
	{
		if (_active == null || _bgAsset?.Value == null)
			return;

		GetBaseLayout(_active, _bgAsset.Value, out Vector2 position, out _, out Vector2 size);
		Rectangle hitbox = new((int)position.X, (int)position.Y, (int)size.X, (int)size.Y);
		Vector2 mouseUi = Main.MouseScreen / Math.Max(0.01f, Main.UIScale);
		bool hovered = _active.State != PromptState.Exiting && hitbox.Contains(mouseUi.ToPoint());
		bool pressed = hovered && Main.mouseLeft;

		_active.HoverProgress = ApproachExp(_active.HoverProgress, hovered ? 1f : 0f, HoverResponse, dt);
		_active.PressProgress = ApproachExp(_active.PressProgress, pressed ? 1f : 0f, PressResponse, dt);

		if (!hovered)
			return;

		Main.LocalPlayer.mouseInterface = true;
		if (_active.State == PromptState.Holding && Main.mouseLeft && Main.mouseLeftRelease)
			BeginExit();
	}

	private static void TryPlayPromptSound(PromptKind kind)
	{
		// 菜单里不响（也避免切后台时刷声）
		if (Main.gameMenu)
			return;

		var cfg = LuxcinderClientConfig.Instance;
		float volMul = MathHelper.Clamp(cfg?.MissionPromptSoundVolume ?? 1f, 0f, 1.5f);

		MissionPromptSoundPreset preset = kind == PromptKind.Completed
			? (cfg?.MissionPromptCompletedSound ?? MissionPromptSoundPreset.Vanilla_Item4)
			: (cfg?.MissionPromptAcceptedSound ?? MissionPromptSoundPreset.Vanilla_MenuOpen);

		SoundStyle style;
		switch (preset)
		{
			case MissionPromptSoundPreset.None:
				return;
			case MissionPromptSoundPreset.Vanilla_MenuTick:
				style = SoundID.MenuTick with { Volume = 0.70f * volMul, Pitch = -0.10f };
				break;
			case MissionPromptSoundPreset.Vanilla_Tink:
				style = SoundID.Tink with { Volume = 0.75f * volMul, Pitch = -0.15f };
				break;
			case MissionPromptSoundPreset.Vanilla_Item4:
				style = SoundID.Item4 with { Volume = 0.80f * volMul, Pitch = 0.10f };
				break;
			case MissionPromptSoundPreset.Vanilla_MenuOpen:
			default:
				style = SoundID.MenuOpen with { Volume = 0.75f * volMul, Pitch = -0.12f };
				break;
		}

		SoundEngine.PlaySound(style);
	}

	private static void BeginExit()
	{
		if (_active == null || _active.State == PromptState.Exiting)
			return;
		SwitchState(PromptState.Exiting);
	}

	private static void SwitchState(PromptState next)
	{
		_active.State = next;
		_active.StateTime = 0f;
	}

	public override void PostDrawInterface(SpriteBatch spriteBatch)
	{
		if (Main.dedServ || spriteBatch == null)
			return;

		if (Main.gameMenu)
			return;

		if (_active == null)
			return;

		Texture2D bg = _bgAsset?.Value;
		if (bg == null)
			return;

		GetBaseLayout(_active, bg, out Vector2 basePos, out float alpha, out Vector2 baseSize);
		float hoverScale = MathHelper.Lerp(1f, HoverScaleMultiplier, _active.HoverProgress);
		float interactionScale = MathHelper.Lerp(hoverScale, PressScaleMultiplier, _active.PressProgress);
		Vector2 scaledSize = baseSize * interactionScale;
		Vector2 pos = basePos + (baseSize - scaledSize) * 0.5f;
		float drawScale = PromptScale * interactionScale;

		// 强制 PointClamp：像素风 UI 不要被线性滤镜糊掉。
		SpriteBatchX sbx = new SpriteBatchX(spriteBatch);
		sbx.PushWithSamplerState(SamplerState.PointClamp);

		try
		{
			sbx.Draw(bg, pos, null, Color.White * alpha, 0f, Vector2.Zero, drawScale, SpriteEffects.None, 0f);

			bool isZh = Language.ActiveCulture.Name.StartsWith("zh");
			string text = BuildPromptText(_active, isZh);

			DynamicSpriteFont font = FontAssets.MouseText.Value;
			float textScale = TextScale * drawScale;
			float maxTextW = scaledSize.X * TextMaxWidthFraction;
			text = EllipsisToFit(font, text, maxTextW, textScale);

			Vector2 anchor = pos +
				new Vector2(scaledSize.X * TextAnchorXFraction, scaledSize.Y * TextAnchorYFraction) +
				(TextNudgeUiPixels * drawScale);
			Vector2 origin = font.MeasureString(text) * 0.5f;

			Color promptColor = GetPromptColor(_active.Kind);
			if (_active.Kind == PromptKind.Blueprint && _active.State == PromptState.Holding)
			{
				float pulse = 0.5f + 0.5f * MathF.Sin(_active.HoldTime * 4.2f);
				promptColor = Color.Lerp(promptColor, Color.White, pulse * 0.08f);
			}
			Color main = promptColor * alpha;
			Color shadow = Color.Black * (0.55f * alpha);
			Utils.DrawBorderStringFourWay(spriteBatch, font, text, anchor.X, anchor.Y, main, shadow, origin, textScale);

			// hover 时显示“已知晓”
			if (_active.HoverProgress > 0.01f && _active.State != PromptState.Exiting)
			{
				string hint = GetLocalizedOrFallback(HoverHintKey, isZh ? "已知晓" : "Got it");
				float hintScale = HoverHintScale * drawScale;
				Vector2 hintPos = pos + new Vector2(scaledSize.X * 0.5f, scaledSize.Y * 0.5f + (HoverHintYOffsetUiPixels * drawScale));
				Vector2 hintOrigin = font.MeasureString(hint) * 0.5f;
				float hintAlpha = alpha * _active.HoverProgress;
				Color hintColor = new Color(210, 205, 255) * (0.95f * hintAlpha);
				Color hintShadow = Color.Black * (0.60f * hintAlpha);
				Utils.DrawBorderStringFourWay(spriteBatch, font, hint, hintPos.X, hintPos.Y, hintColor, hintShadow, hintOrigin, hintScale);
			}
		}
		finally
		{
			sbx.Pop();
		}
	}

	private static void GetBaseLayout(Prompt prompt, Texture2D background, out Vector2 position, out float alpha, out Vector2 size)
	{
		float screenHUi = Main.screenHeight / Math.Max(0.01f, Main.UIScale);
		size = background.Size() * PromptScale;
		float targetX = TargetXUiPixels;
		float yFromBottom = TargetYFromBottomUiPixels * UpFromBottomMultiplier;
		float targetY = MathHelper.Clamp(screenHUi - yFromBottom, 20f, screenHUi - size.Y - 20f);
		float offscreenX = -size.X - SlideOffscreenPaddingUiPixels;
		float x = targetX;
		alpha = 1f;

		if (prompt.State == PromptState.Entering)
		{
			float t = EnterSeconds <= 0f ? 1f : MathHelper.Clamp(prompt.StateTime / EnterSeconds, 0f, 1f);
			x = MathHelper.Lerp(offscreenX, targetX, EaseOutCubic(t));
			alpha = MathHelper.Clamp(t * 1.05f, 0f, 1f);
		}
		else if (prompt.State == PromptState.Exiting)
		{
			float t = ExitSeconds <= 0f ? 1f : MathHelper.Clamp(prompt.StateTime / ExitSeconds, 0f, 1f);
			x = MathHelper.Lerp(targetX, offscreenX, EaseInCubic(t));
			alpha = 1f - EaseOutQuad(t);
		}

		position = new Vector2(x, targetY);
	}

	private static float ApproachExp(float current, float target, float response, float dt)
	{
		return MathHelper.Lerp(current, target, 1f - MathF.Exp(-response * dt));
	}

	private static string BuildPromptText(Prompt prompt, bool isZh)
	{
		if (prompt.Kind == PromptKind.Blueprint)
		{
			string format = GetLocalizedOrFallback(
				BlueprintFormatKey,
				isZh ? "获得「{0}」蓝图" : "Blueprint acquired: {0}");
			return string.Format(format, prompt.MissionName);
		}

		string prefixKey = prompt.Kind == PromptKind.Completed ? CompletedPrefixKey : AcceptedPrefixKey;
		string prefix = GetLocalizedOrFallback(prefixKey, prompt.Kind == PromptKind.Completed
			? (isZh ? "完成：" : "Completed: ")
			: (isZh ? "接取：" : "Accepted: "));
		return prefix + prompt.MissionName;
	}

	private static Color GetPromptColor(PromptKind kind)
	{
		return kind switch
		{
			PromptKind.Completed => CompletedColor,
			PromptKind.Blueprint => BlueprintColor,
			_ => AcceptedColor,
		};
	}

	private static string GetLocalizedOrFallback(string key, string fallback)
	{
		if (string.IsNullOrWhiteSpace(key))
			return fallback ?? string.Empty;

		string value = Language.GetTextValue(key);
		if (string.IsNullOrWhiteSpace(value) || string.Equals(value, key, StringComparison.Ordinal))
			return fallback ?? string.Empty;

		return value;
	}

	private static string EllipsisToFit(DynamicSpriteFont font, string text, float maxWidth, float scale)
	{
		if (string.IsNullOrEmpty(text))
			return "";

		Vector2 size = font.MeasureString(text) * scale;
		if (size.X <= maxWidth)
			return text;

		const string ellipsis = "…";
		int lo = 0;
		int hi = Math.Max(0, text.Length);
		while (lo < hi)
		{
			int mid = (lo + hi + 1) / 2;
			string candidate = text.Substring(0, mid) + ellipsis;
			if (font.MeasureString(candidate).X * scale <= maxWidth)
				lo = mid;
			else
				hi = mid - 1;
		}
		return text.Substring(0, lo) + ellipsis;
	}

	private static float EaseOutCubic(float t)
	{
		t = MathHelper.Clamp(t, 0f, 1f);
		float p = 1f - t;
		return 1f - p * p * p;
	}

	private static float EaseInCubic(float t)
	{
		t = MathHelper.Clamp(t, 0f, 1f);
		return t * t * t;
	}

	private static float EaseOutQuad(float t)
	{
		t = MathHelper.Clamp(t, 0f, 1f);
		return 1f - (1f - t) * (1f - t);
	}
}
