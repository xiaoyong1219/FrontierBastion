using FrontierBastion.Core;

namespace FrontierBastion.Narrative
{
    public readonly struct EndingEvaluationResult
    {
        public readonly EndingType Ending;
        public readonly string Title;
        public readonly string Summary;

        public EndingEvaluationResult(EndingType ending, string title, string summary)
        {
            Ending = ending;
            Title = title;
            Summary = summary;
        }
    }

    /// <summary>
    /// 五大终局通关路线判定器（严格对齐 Master GDD v2.0 第 5.1 节条件矩阵）。
    /// </summary>
    public static class EndingEvaluator
    {
        public static EndingEvaluationResult Evaluate(IGameStateReader state, bool isGateBreached = false)
        {
            if (state == null)
            {
                return new EndingEvaluationResult(EndingType.None, "未结算", "缺少全局状态读取器");
            }

            int morale = state.GetResource(ResourceType.Morale);
            int suspicion = state.GetResource(ResourceType.Suspicion);
            int coresLeft = state.GetResource(ResourceType.CoresLeft);

            // 1. 失败结局：【身死道消】城破、民心归零哗变或交出兵权入京被赐死
            if (isGateBreached || morale <= 0 || state.HasFlag("GATE_BREACHED") || state.HasFlag("SURRENDERED_TO_COURT"))
            {
                return new EndingEvaluationResult(
                    EndingType.FallenIntoDust,
                    "【身死道消】",
                    "雄关失守或军民哗变，百年边镇化作大雪中的历史尘埃。");
            }

            // 2. 传承结局：【火种西迁】启动密道突围撤入昆仑秘境
            if (state.HasFlag("EXODUS_ROUTE_ACTIVE"))
            {
                return new EndingEvaluationResult(
                    EndingType.WestwardExodus,
                    "【火种西迁】",
                    "暗夜护送《天工残卷》与百姓车队撤入昆仑秘境，下周目将继承全部已破译科技蓝图与核心将领。");
            }

            // 3. 极端机械线：【机关永夜】民心 <= 25 且耗尽全部 3 枚天工核心
            if (morale <= 25 && coresLeft <= 0)
            {
                return new EndingEvaluationResult(
                    EndingType.MechanicalEternalNight,
                    "【机关永夜】",
                    "榨干民生与全部上古天工核心，以冰冷的玄甲机械死城绞杀十万北境铁骑。");
            }

            // 4. 铁血割据线：【另立新朝】朝廷猜忌 >= 80
            if (suspicion >= 80)
            {
                return new EndingEvaluationResult(
                    EndingType.NewDynasty,
                    "【另立新朝】",
                    "前后击溃南朝平叛禁军与北境大汗铁骑，于镇北关祭天立旗争霸天下。");
            }

            // 5. 忠臣救国线：【孤忠擎天】民心 >= 80 且朝廷猜忌 <= 45
            if (morale >= 80 && suspicion <= 45)
            {
                return new EndingEvaluationResult(
                    EndingType.LoyalPillar,
                    "【孤忠擎天】",
                    "全城百姓自发登城助战，苦守七日七夜后南朝援军终至，史书尊为“北疆柱石”。");
            }

            // 默认守关存活但未触发极端分支：按阵营倾向归档
            return suspicion >= 60
                ? new EndingEvaluationResult(
                    EndingType.NewDynasty,
                    "【另立新朝】",
                    "虽守住第360天大劫，但朝廷忌惮日深，边军唯有拥兵自重以求存续。")
                : new EndingEvaluationResult(
                    EndingType.LoyalPillar,
                    "【孤忠擎天】",
                    "历经四季严寒血战守住北疆咽喉，虽伤亡惨重仍保住孤关火种。");
        }
    }
}
