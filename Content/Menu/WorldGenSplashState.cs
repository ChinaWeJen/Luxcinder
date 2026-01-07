namespace Luxcinder.Content.Menu
{
    // 仅用于区分“创建世界->生成世界”和“加载已有世界”的共享状态。
    internal static class WorldGenSplashState
    {
        // 当确认世界生成是由“创建世界”流程触发时置为 true。
        public static bool Armed;

        // 在离开 UIWorldCreation 后短暂置为 true，等待 WorldGen.gen 变为 true。
        public static bool ArmingFromWorldCreation;

        public static void Reset()
        {
            Armed = false;
            ArmingFromWorldCreation = false;
        }
    }
}

