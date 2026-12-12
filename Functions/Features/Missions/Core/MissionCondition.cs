using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Luxcinder.Functions.UI.Core;
using Luxcinder.Functions.UI.Components;
using Luxcinder.Functions.UI.Layout;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;
using Terraria.ModLoader.IO;
using Terraria.Localization;

namespace Luxcinder.Functions.Features.Missions.Core;
public abstract class MissionCondition
{
	public abstract bool IsAccomplished(Player player);

	public abstract void Save(TagCompound tag);

	public abstract void Load(TagCompound tag);

	public virtual bool NeedUIRepresentation => true; // 是否需要UI显示进度

	public virtual LuxUIContainer GetProgressUI(Player player)
	{
		return new LuxUIContainer();
	}
}

// 获得物品条件
public class ItemCollectCondition : MissionCondition
{
	public int ItemType;
	public int Amount;

	// 一定要有一个默认无参构造函数，用于动态创建类型
	public ItemCollectCondition()
	{
	}
	public ItemCollectCondition(int itemType, int amount)
	{
		ItemType = itemType;
		Amount = amount;
	}

	public override bool IsAccomplished(Player player)
	{
		int count = 0;
		foreach (var item in player.inventory)
			if (item.type == ItemType)
				count += item.stack;
		return count >= Amount;
	}

	public override void Load(TagCompound tag)
	{
	}
	public override void Save(TagCompound tag)
	{
	}

	public override LuxUIContainer GetProgressUI(Player player)
	{
		return new ItemCollectProgressUI(ItemType, Amount, player);
	}

	private sealed class ItemCollectProgressUI : LuxUIRow
	{
		private readonly int _itemType;
		private readonly int _amount;
		private readonly Player _player;

		private LuxUICheckBox _checkBox;
		private LuxUIText _uiText;
		private int _lastCount = -1;
		private bool _lastDone;
		private int _nextRecalcTick;
		private string _itemName = "";

		public ItemCollectProgressUI(int itemType, int amount, Player player)
		{
			_itemType = itemType;
			_amount = amount;
			_player = player;

			Width.Set(0, 1f);
			Height.SetAuto(true);
			MaxWidth.Set(0, 1f);
		}

		public override void OnInitialize()
		{
			_checkBox = new LuxUICheckBox();
			_checkBox.Width.Set(16, 0);
			_checkBox.Height.Set(16, 0);

			Item target = new Item();
			target.SetDefaults(_itemType);
			_itemName = target.Name ?? $"Item:{_itemType}";

			_uiText = new LuxUIText("");
			_uiText.TextLayout = TextLayout.AutoWrap;

			var uiItemSlot = new LuxUIItemSlot(target, 0.75f);

			const float gap = 12f;
			float slotW = LuxUIItemSlot.defaultBackgroundTexture.Value.Width * 0.75f;
			float slotH = LuxUIItemSlot.defaultBackgroundTexture.Value.Height * 0.75f;

			_checkBox.Left.Set(0f, 0f);
			_checkBox.Top.Set(-8f, 0.5f);

			uiItemSlot.Left.Set(-slotW, 1f);
			uiItemSlot.Top.Set(-slotH * 0.5f, 0.5f);

			float leftReserve = 16f + gap;
			float rightReserve = slotW + gap;
			_uiText.Left.Set(leftReserve, 0f);
			_uiText.Width.Set(-(leftReserve + rightReserve), 1f);

			AddChild(_checkBox);
			AddChild(_uiText);
			AddChild(uiItemSlot);

			_lastCount = -1;
			_lastDone = false;
			_nextRecalcTick = 0;
			RecalcAndApply();
		}

		public override void Update(Microsoft.Xna.Framework.GameTime gameTime)
		{
			base.Update(gameTime);

			if (Main.GameUpdateCount < (uint)_nextRecalcTick)
				return;

			_nextRecalcTick = (int)Main.GameUpdateCount + 10;
			RecalcAndApply();
		}

		private void RecalcAndApply()
		{
			int count = 0;
			if (_player != null && _player.active)
			{
				foreach (var item in _player.inventory)
					if (item != null && item.type == _itemType && item.stack > 0)
						count += item.stack;
			}

			bool done = count >= _amount;
			if (count == _lastCount && done == _lastDone)
				return;

			_lastCount = count;
			_lastDone = done;

			_checkBox.SetChecked(done);

			string textKey = "Mods.Luxcinder.MissionSystem.Conditions.ItemCollect";
			string uiString = Language.Exists(textKey)
				? Language.GetTextValue(textKey, _itemName, _amount, count)
				: $"Collect and turn in {_itemName} x{_amount} ({count}/{_amount})";
			_uiText.SetText(uiString);
		}
	}
}

// 世界共享交付物品条件：满足由世界 Flag 决定（不绑定玩家背包持有，避免“丢物品回退阶段”）
public class WorldFlagItemTurnInCondition : MissionCondition
{
	public string FlagName;
	public int ItemType;
	public int Amount;
	private readonly Func<Player, string> _hint;

	private System.Reflection.FieldInfo _flagField;
	private bool _flagFieldResolved;

	public WorldFlagItemTurnInCondition()
	{
	}

	public WorldFlagItemTurnInCondition(string flagName, int itemType, int amount, Func<Player, string> hint = null)
	{
		FlagName = flagName;
		ItemType = itemType;
		Amount = amount;
		_hint = hint;
	}

	public override bool IsAccomplished(Player player)
	{
		if (string.IsNullOrWhiteSpace(FlagName))
			return false;

		if (!_flagFieldResolved)
		{
			_flagFieldResolved = true;
			_flagField = typeof(LuxcinderWorld).GetField(
				FlagName,
				System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public);
		}

		var field = _flagField;
		if (field == null || field.FieldType != typeof(bool))
			return false;

		return (bool)field.GetValue(null);
	}

	public override void Load(TagCompound tag)
	{
		_flagField = null;
		_flagFieldResolved = false;
	}

	public override void Save(TagCompound tag)
	{
	}

	public override LuxUIContainer GetProgressUI(Player player)
	{
		return new WorldFlagItemTurnInProgressUI(this, player);
	}

	private sealed class WorldFlagItemTurnInProgressUI : LuxUIRow
	{
		private readonly WorldFlagItemTurnInCondition _condition;
		private readonly Player _player;

		private LuxUICheckBox _checkBox;
		private LuxUIText _uiText;
		private bool _lastDone;
		private string _lastHint;
		private int _nextRecalcTick;
		private string _itemName = "";

		public WorldFlagItemTurnInProgressUI(WorldFlagItemTurnInCondition condition, Player player)
		{
			_condition = condition;
			_player = player;

			Width.Set(0, 1f);
			Height.SetAuto(true);
			MaxWidth.Set(0, 1f);
		}

		public override void OnInitialize()
		{
			_checkBox = new LuxUICheckBox();
			_checkBox.Width.Set(16, 0);
			_checkBox.Height.Set(16, 0);

			Item target = new Item();
			target.SetDefaults(_condition.ItemType);
			_itemName = target.Name ?? $"Item:{_condition.ItemType}";

			_uiText = new LuxUIText("");
			_uiText.TextLayout = TextLayout.AutoWrap;

			var uiItemSlot = new LuxUIItemSlot(target, 0.75f);

			const float gap = 12f;
			float slotW = LuxUIItemSlot.defaultBackgroundTexture.Value.Width * 0.75f;
			float slotH = LuxUIItemSlot.defaultBackgroundTexture.Value.Height * 0.75f;

			_checkBox.Left.Set(0f, 0f);
			_checkBox.Top.Set(-8f, 0.5f);

			uiItemSlot.Left.Set(-slotW, 1f);
			uiItemSlot.Top.Set(-slotH * 0.5f, 0.5f);

			float leftReserve = 16f + gap;
			float rightReserve = slotW + gap;
			_uiText.Left.Set(leftReserve, 0f);
			_uiText.Width.Set(-(leftReserve + rightReserve), 1f);

			AddChild(_checkBox);
			AddChild(_uiText);
			AddChild(uiItemSlot);

			_lastDone = false;
			_nextRecalcTick = 0;
			RecalcAndApply();
		}

		public override void Update(Microsoft.Xna.Framework.GameTime gameTime)
		{
			base.Update(gameTime);

			if (Main.GameUpdateCount < (uint)_nextRecalcTick)
				return;

			_nextRecalcTick = (int)Main.GameUpdateCount + 10;
			RecalcAndApply();
		}

		private void RecalcAndApply()
		{
			bool done = _condition.IsAccomplished(_player);
			string hint = done ? null : _condition._hint?.Invoke(_player);
			if (done == _lastDone && hint == _lastHint && _uiText != null && _uiText.Text.Length > 0)
				return;

			_lastDone = done;
			_lastHint = hint;
			_checkBox.SetChecked(done);

			int turnedIn = done ? _condition.Amount : 0;
			string textKey = "Mods.Luxcinder.MissionSystem.Conditions.ItemTurnIn";
			string uiString = Language.Exists(textKey)
				? Language.GetTextValue(textKey, _itemName, _condition.Amount, turnedIn)
				: $"Turn in {_itemName} x{_condition.Amount} ({turnedIn}/{_condition.Amount})";
			if (!string.IsNullOrEmpty(hint))
				uiString += "\n" + hint;
			_uiText.SetText(uiString);
		}
	}
}

public class DeathCountCondition : MissionCondition
{
	private int _deathCount = 0;
	private int _maxDeathCount = 5;

	public DeathCountCondition()
	{
	}

	public DeathCountCondition(int maxDeathCount)
	{
		_maxDeathCount = maxDeathCount;
	}

	public override bool IsAccomplished(Player player)
	{
		return _deathCount >= _maxDeathCount;
	}

	public override void Load(TagCompound tag)
	{
		_deathCount = tag.GetInt("deathCount");
		_maxDeathCount = tag.GetInt("maxDeathCount");
	}
	public override void Save(TagCompound tag)
	{
		tag["deathCount"] = _deathCount;
		tag["maxDeathCount"] = _maxDeathCount;
	}
}

public class WorldFlagCondition : MissionCondition
{
	public string FlagName;
	public string DescriptionKey; // Key for localization or raw text

	public WorldFlagCondition() { }
	
	public WorldFlagCondition(string flagName, string descriptionKey = "")
	{
		FlagName = flagName;
		DescriptionKey = descriptionKey;
	}

	public override bool IsAccomplished(Player player)
	{
		var field = typeof(LuxcinderWorld).GetField(FlagName, System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public);
		if (field != null)
		{
			return (bool)field.GetValue(null);
		}
		return false;
	}

	public override void Load(TagCompound tag)
	{
		FlagName = tag.GetString("FlagName");
		DescriptionKey = tag.GetString("DescriptionKey");
	}

	public override void Save(TagCompound tag)
	{
		tag["FlagName"] = FlagName;
		tag["DescriptionKey"] = DescriptionKey;
	}

	public override LuxUIContainer GetProgressUI(Player player)
	{
		var checkBox = new LuxUICheckBox();
		checkBox.Width.Set(16, 0);
		checkBox.Height.Set(16, 0);
		checkBox.SetChecked(IsAccomplished(player));

		var uiText = new LuxUIText(string.IsNullOrEmpty(DescriptionKey) ? FlagName : Terraria.Localization.Language.GetTextValue(DescriptionKey));
		uiText.TextLayout = TextLayout.AutoWrap;
		uiText.MarginLeft = 12f;
		uiText.Width.Set(360, 0);

		var uiAlign = new LuxUIHorizontalAlign(true);
		uiAlign.Width.Set(0, 1f);
		uiAlign.Height.SetAuto(true);
		uiAlign.AddChild(checkBox);
		uiAlign.AddChild(uiText);
		return uiAlign;
	}
}

/// <summary>
/// 按世界邪恶类型（腐化/猩红）选择不同 WorldFlag 的条件。
/// 用于“二选一 Boss”这类任务：同一个任务 ID，在不同世界里完成路径不同。
/// </summary>
public sealed class WorldEvilWorldFlagCondition : MissionCondition
{
	public string CorruptionFlagName;
	public string CrimsonFlagName;
	public string DescriptionKey; // Key for localization or raw text

	public WorldEvilWorldFlagCondition() { }

	public WorldEvilWorldFlagCondition(string corruptionFlagName, string crimsonFlagName, string descriptionKey = "")
	{
		CorruptionFlagName = corruptionFlagName;
		CrimsonFlagName = crimsonFlagName;
		DescriptionKey = descriptionKey;
	}

	public override bool IsAccomplished(Player player)
	{
		string flagName = WorldGen.crimson ? CrimsonFlagName : CorruptionFlagName;
		if (string.IsNullOrWhiteSpace(flagName))
			return false;

		var field = typeof(LuxcinderWorld).GetField(flagName, System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public);
		if (field == null || field.FieldType != typeof(bool))
			return false;

		return (bool)field.GetValue(null);
	}

	public override void Load(TagCompound tag)
	{
		CorruptionFlagName = tag.GetString("CorruptionFlagName");
		CrimsonFlagName = tag.GetString("CrimsonFlagName");
		DescriptionKey = tag.GetString("DescriptionKey");
	}

	public override void Save(TagCompound tag)
	{
		tag["CorruptionFlagName"] = CorruptionFlagName ?? string.Empty;
		tag["CrimsonFlagName"] = CrimsonFlagName ?? string.Empty;
		tag["DescriptionKey"] = DescriptionKey ?? string.Empty;
	}

	public override LuxUIContainer GetProgressUI(Player player)
	{
		var checkBox = new LuxUICheckBox();
		checkBox.Width.Set(16, 0);
		checkBox.Height.Set(16, 0);
		checkBox.SetChecked(IsAccomplished(player));

		string descriptionKey = DescriptionKey;
		if (!string.IsNullOrEmpty(descriptionKey))
		{
			// Per-world translations are optional. Keep the saved generic key as a fallback.
			string worldKey = descriptionKey + (WorldGen.crimson ? ".Crimson" : ".Corruption");
			if (Language.Exists(worldKey))
				descriptionKey = worldKey;
		}
		string text = string.IsNullOrEmpty(descriptionKey)
			? (WorldGen.crimson ? CrimsonFlagName : CorruptionFlagName)
			: Language.GetTextValue(descriptionKey);
		var uiText = new LuxUIText(text);
		uiText.TextLayout = TextLayout.AutoWrap;
		uiText.MarginLeft = 12f;
		uiText.Width.Set(360, 0);

		var uiAlign = new LuxUIHorizontalAlign(true);
		uiAlign.Width.Set(0, 1f);
		uiAlign.Height.SetAuto(true);
		uiAlign.AddChild(checkBox);
		uiAlign.AddChild(uiText);
		return uiAlign;
	}
}

public class BiomeCondition : MissionCondition
{
	public string BiomeName; // "Shimmer", "Corruption", etc.

	public BiomeCondition() { }

	public BiomeCondition(string biomeName)
	{
		BiomeName = biomeName;
	}

	public override bool IsAccomplished(Player player)
	{
		switch (BiomeName)
		{
			case "Shimmer": return player.ZoneShimmer;
			case "Corruption": return player.ZoneCorrupt;
			case "Crimson": return player.ZoneCrimson;
			case "Hallow": return player.ZoneHallow;
			case "Jungle": return player.ZoneJungle;
			case "Snow": return player.ZoneSnow;
			case "Desert": return player.ZoneDesert;
			case "Glowshroom": return player.ZoneGlowshroom;
			case "Meteor": return player.ZoneMeteor;
			case "Dungeon": return player.ZoneDungeon;
			case "Beach": return player.ZoneBeach;
			case "Underworld": return player.ZoneUnderworldHeight;
			case "Granite": return player.ZoneGranite;
			case "Marble": return player.ZoneMarble;
			case "Spider": return player.ZoneDirtLayerHeight && player.ZonePurity; // 蜘蛛洞较难直接判断，通常用背景墙，这里暂且保留
			case "Temple": return player.ZoneLihzhardTemple;
			default: return false;
		}
	}

	public override void Load(TagCompound tag)
	{
		BiomeName = tag.GetString("BiomeName");
	}

	public override void Save(TagCompound tag)
	{
		tag["BiomeName"] = BiomeName;
	}

	public override LuxUIContainer GetProgressUI(Player player)
	{
		var checkBox = new LuxUICheckBox();
		checkBox.Width.Set(16, 0);
		checkBox.Height.Set(16, 0);
		checkBox.SetChecked(IsAccomplished(player));

		string biomeKey = $"Mods.Luxcinder.MissionSystem.Biomes.{BiomeName}";
		string biomeDisplay = Language.Exists(biomeKey) ? Language.GetTextValue(biomeKey) : BiomeName;
		var uiText = new LuxUIText(Language.GetTextValue("Mods.Luxcinder.MissionSystem.Conditions.Biome", biomeDisplay));
		uiText.MarginLeft = 12f;
		
		var uiAlign = new LuxUIHorizontalAlign(true);
		uiAlign.Width.Set(0, 1f);
		uiAlign.Height.SetAuto(true);
		uiAlign.AddChild(checkBox);
		uiAlign.AddChild(uiText);
		return uiAlign;
	}
}
