using System.Collections.Generic;

namespace FrontierBastion.Core
{
    /// <summary>
    /// 全局资源、好感、科技与剧情标记的只读查询接口。
    /// 通过依赖注入提供给 NarrativeEventEngine、EndingEvaluator 等模块，严禁使用静态单例强耦合。
    /// </summary>
    public interface IGameStateReader
    {
        int CurrentDay { get; }
        int GetResource(ResourceType type);
        bool TryGetResourceByKey(string jsonKey, out int value);
        int GetHeroAffinity(HeroId hero);
        bool HasFlag(string flag);
        bool HasTech(string techId);
        IReadOnlyCollection<string> ActiveFlags { get; }
        IReadOnlyCollection<string> UnlockedTechs { get; }
    }
}
