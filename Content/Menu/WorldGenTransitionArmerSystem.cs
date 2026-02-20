using System;
using System.Reflection;
using Luxcinder.Common.Hooking;
using Terraria;
using Terraria.GameContent.UI.States;
using Terraria.ModLoader;

namespace Luxcinder.Content.Menu
{
    // 通过菜单状态链路区分“创建世界->生成世界”与“加载已有世界”：
    // - 只有从 UIWorldCreation 离开并随后进入 WorldGen.gen 的流程才会被 Armed。
    public class WorldGenTransitionArmerSystem : ModSystem
    {
        private static bool _installed;
        private static MethodInfo _updateMenuMethod;
        private static Action<Action> _hookUpdateMenuDelegate;

        public override void OnModLoad()
        {
            if (Main.dedServ || _installed)
                return;

            try
            {
                MethodInfo updateMenu = typeof(Main).GetMethod(
                    "UpdateMenu",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                if (updateMenu == null)
                {
                    Mod.Logger.Warn("[WorldGenArmer] hook skipped: Main.UpdateMenu not found.");
                    return;
                }

                _updateMenuMethod = updateMenu;
                _hookUpdateMenuDelegate = Hook_UpdateMenu;
                MonoModHooks.Add(updateMenu, _hookUpdateMenuDelegate);
                _installed = true;
            }
            catch (Exception ex)
            {
                Mod.Logger.Error("[WorldGenArmer] hook failed", ex);
            }
        }

        public override void OnModUnload()
        {
            if (_installed)
                MonoModHookLifecycle.TryRemove(_updateMenuMethod, _hookUpdateMenuDelegate, Mod, "WorldGenArmer: Main.UpdateMenu");

            _installed = false;
            _updateMenuMethod = null;
            _hookUpdateMenuDelegate = null;
        }

        private static void Hook_UpdateMenu(Action orig)
        {
            Type prevState = Main.MenuUI?.CurrentState?.GetType();        
            bool prevWorldGen = WorldGen.gen;

            orig();

            Type nowState = Main.MenuUI?.CurrentState?.GetType();
            bool nowWorldGen = WorldGen.gen;

            // 只要玩家进入过“创建世界”界面，就进入“等待 worldgen 开始”的窗口期。
            // 这样可以覆盖一些路径：WorldGen.gen 可能在别的线程/稍后才变 true，导致本次 UpdateMenu
            // 里看不到 false->true 的跃迁。
            if (IsWorldCreationState(nowState))
                WorldGenSplashState.ArmingFromWorldCreation = true;

            // 离开创建世界 UI：进入“将要生成世界”的窗口期
            if (IsWorldCreationState(prevState) && !IsWorldCreationState(nowState))
                WorldGenSplashState.ArmingFromWorldCreation = true;     

            // 世界生成开始：仅当来自创建世界路径才 Armed
            if (!prevWorldGen && nowWorldGen)
            {
                // 一些版本/路径下，WorldGen.gen 置 true 时可能仍停留在 UIWorldCreation（未先“离开”该状态），
                // 因此需要同时检查 prev/now state 是否属于 UIWorldCreation。
                bool fromCreation =
                    WorldGenSplashState.ArmingFromWorldCreation ||
                    IsWorldCreationState(prevState) ||
                    IsWorldCreationState(nowState);

                if (fromCreation)
                {
                    WorldGenSplashState.Armed = true;
                    WorldGenSplashState.ArmingFromWorldCreation = false;
                }
                else
                {
                    // 非创建世界路径（例如加载已有世界）不启用
                    WorldGenSplashState.Armed = false;
                }
            }

            // 离开菜单：若仍未进入 worldgen，则清理窗口期
            if (!Main.gameMenu && !nowWorldGen)
                WorldGenSplashState.ArmingFromWorldCreation = false;
        }

        private static bool IsWorldCreationState(Type stateType)
        {
            if (stateType == null)
                return false;

            return typeof(UIWorldCreation).IsAssignableFrom(stateType);
        }
    }
}
