using System;
using System.Collections.Generic;
using System.Reflection;
using Luxcinder.Common.Hooking;
using Terraria;
using Terraria.GameContent.UI;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Content.Menu
{
    // 仅在“创建世界 -> 世界生成”阶段，临时用我们的 tip 列表替换 Main.gameTips 的候选池，
    // 但仍然完全使用原版 GameTipsDisplay 的绘制与动画。
    public class WorldGenGameTipsOverrideSystem : ModSystem
    {
        private static bool _installed;
        private static FieldInfo _allTipsField;
        private static MethodInfo _updateMethod;
        private static Action<Action<GameTipsDisplay>, GameTipsDisplay> _hookUpdateDelegate;

        private static bool _active;
        private static List<GameTipData> _savedAllTips;
        private static List<GameTipData> _ourAllTips;

        public override void OnModLoad()
        {
            if (Main.dedServ || _installed)
                return;

            try
            {
                _allTipsField = typeof(GameTipsDisplay).GetField("allTips", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (_allTipsField == null)
                {
                    Mod.Logger.Warn("[WorldGenTips] hook skipped: GameTipsDisplay.allTips not found.");
                    return;
                }

                MethodInfo update = typeof(GameTipsDisplay).GetMethod("Update", BindingFlags.Instance | BindingFlags.Public);
                if (update == null)
                {
                    Mod.Logger.Warn("[WorldGenTips] hook skipped: GameTipsDisplay.Update not found.");
                    return;
                }

                _updateMethod = update;
                _hookUpdateDelegate = Hook_GameTipsUpdate;
                MonoModHooks.Add(update, _hookUpdateDelegate);
                _installed = true;
            }
            catch (Exception ex)
            {
                Mod.Logger.Error("[WorldGenTips] hook failed", ex);
            }
        }

        public override void OnModUnload()
        {
            if (_installed)
                MonoModHookLifecycle.TryRemove(_updateMethod, _hookUpdateDelegate, Mod, "WorldGenTips: GameTipsDisplay.Update");

            try
            {
                if (_active && Main.gameTips != null && _savedAllTips != null)
                {
                    TrySetAllTips(Main.gameTips, _savedAllTips);
                    TryClearCurrentTips(Main.gameTips);
                }
            }
            catch
            {
            }

            _installed = false;
            _allTipsField = null;
            _updateMethod = null;
            _hookUpdateDelegate = null;
            _active = false;
            _savedAllTips = null;
            _ourAllTips = null;
        }

        private static void Hook_GameTipsUpdate(Action<GameTipsDisplay> orig, GameTipsDisplay self)
        {
            if (self == null)
                return;

            if (!ReferenceEquals(self, Main.gameTips))
            {
                orig(self);
                return;
            }

            bool shouldOverride = ShouldOverrideTips();

            try
            {
                if (shouldOverride)
                {
                    EnsureOurTipsBuilt();

                    if (!_active)
                    {
                        _active = true;
                        _savedAllTips = TryGetAllTips(self);
                        TrySetAllTips(self, _ourAllTips);
                        TryClearCurrentTips(self);
                    }
                    else
                    {
                        // 保障被别处重置后仍维持覆写状态。
                        TrySetAllTips(self, _ourAllTips);
                    }
                }
                else if (_active)
                {
                    _active = false;
                    if (_savedAllTips != null)
                        TrySetAllTips(self, _savedAllTips);
                    TryClearCurrentTips(self);
                    _savedAllTips = null;
                }
            }
            catch
            {
            }

            orig(self);
        }

        private static bool ShouldOverrideTips()
        {
            // 与背景层相同：只覆盖“创建世界 -> 世界生成”路径，避免影响加载已有世界等流程。
            return WorldGen.gen && WorldGenSplashState.Armed && Main.gameMenu;
        }

        private static void EnsureOurTipsBuilt()
        {
            if (_ourAllTips != null)
                return;

            Mod mod = ModContent.GetInstance<Luxcinder>();
            string modName = mod.Name;

            // Key 必须存在于 Language，否则 GameTipsDisplay 会回退到 UI.Back。
            string[] keys =
            {
                $"Mods.{modName}.GameTips.WorldGen01",
                $"Mods.{modName}.GameTips.WorldGen02",
                $"Mods.{modName}.GameTips.WorldGen03",
                $"Mods.{modName}.GameTips.WorldGen04",
                $"Mods.{modName}.GameTips.WorldGen05",
            };

            var list = new List<GameTipData>(keys.Length);
            foreach (string key in keys)
            {
                LocalizedText text = Language.GetText(key);
                list.Add(new GameTipData(text, mod));
            }

            _ourAllTips = list;
        }

        private static List<GameTipData> TryGetAllTips(GameTipsDisplay self)
        {
            try { return _allTipsField?.GetValue(self) as List<GameTipData>; } catch { return null; }
        }

        private static void TrySetAllTips(GameTipsDisplay self, List<GameTipData> value)
        {
            try { _allTipsField?.SetValue(self, value); } catch { }
        }

        private static void TryClearCurrentTips(GameTipsDisplay self)
        {
            try { self.ClearTips(); } catch { }
        }
    }
}
