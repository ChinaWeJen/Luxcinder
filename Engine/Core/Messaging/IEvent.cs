namespace Luxcinder.Engine.Core.Messaging
{
    /// <summary>
    /// 事件标记接口，所有事件类都必须实现此接口
    /// </summary>
    public interface IEvent
    {
        // 这是一个标记接口，不包含任何成员
        // 所有具体的事件类都将实现此接口以获得类型约束
    }
}
