namespace FrontierBastion.Core
{
    /// <summary>
    /// 强类型全局事件标记接口。
    /// 约定所有事件必须使用 readonly struct 实现，避免发布时产生 GC 装箱分配。
    /// </summary>
    public interface IGameEvent
    {
    }
}
