using Luxcinder.Engine.Core.AI.Intents;

// 假设我们有一个 Component 基类，暂时先这么写
// using Luxcinder.Engine.Components.Base;

namespace Luxcinder.Engine.Components.AI
{
    public class AIComponent //: Component
    {
        public IIntent CurrentIntent { get; set; }
    }
}
