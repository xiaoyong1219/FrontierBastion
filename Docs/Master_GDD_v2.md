# 《朔雪孤关 / Frontier Bastion》v2.0 融合版 Master GDD 与核心技术架构白皮书

> **文档定位**：本白皮书将硬核物理拟真架构（三层立体高差地形 × 四季十二时辰 × 128×128 统一空间热力场 × 《全战》弹簧槽位物理方阵）与强戏剧张力叙事机制（《持械入宋》式限量跨代科技底牌 × 五人传奇将领双栖体系 × 中原驿道朝廷猜忌博弈 × 《这是我的战争》式黄昏人性事件流）完整合流，专为 **1 人 + Antigravity（AI Coding Agent）** 独立开发落地设计。

---

## 第一部分：项目立项与核心体验定调

### 1.1 核心差异化定位（避开 Steam 竞品红海）
* **产品名称**：《朔雪孤关》（英文名：*Frontier Bastion*）
* **目标平台**：PC（Steam 买断制，支持 Steam Workshop 创意工坊）
* **核心体验公式**：
  `《庄园领主》自由圈地城建与后勤 × 《冰汽时代》极寒生态与道德压迫 × 《全面战争》物理方阵与高差地形杀 × 《这是我的战争》群像人性抉择`
* **三大核心破局点**：
  1. **告别平面换皮塔防与无网格大城邦摊大饼**：聚焦于一座**垂直三层立体咽喉雄关**（底层冰河峡谷、中层瓮城与背风关厢、顶层绝壁长城），高差直接转化为真实抛物线射程、滚木势能与冰河破冰物理地形杀。
  2. **跨代/失传科技代差博弈（限量底牌机制）**：开局随身携带前朝墨家秘库遗留的 **3 枚不可再生【上古天工核心】**。危急关头过载使用可打出毁灭级战场逆转，耗尽即毁，逼迫玩家在底牌用尽前通过百工书院破译《天工残卷》实现本土军工量产。
  3. **有血有肉的“兵农合一”与朝堂走钢丝**：民夫平时种田、挖井、防火、煎药，战时敲钟披甲上城墙——战死一人即永久削弱次日生产力；同时需在南朝监军的贪婪猜忌与北境十万铁骑的兵锋之间求生。

---

## 第二部分：三层立体高差战场 × 七大生态地貌

### 2.1 三层高程立体战术法则（高差 = 真实物理战力）

| 地形高程层 | 典型地貌特征 | 核心战术价值与物理交互机制 |
| :--- | :--- | :--- |
| **底层：峡谷与河床层**<br>*(海拔 `0m`)* | 冰河绝谷、冻土古道、枯苇滩 | **季节性河道天险**：春夏秋河水湍急阻敌；当寒潮跌破 `-15°C` 河面彻底封冻变为敌骑强渡通道。<br>**冰面破冰战术**：玩家可用火油罐或震天雷炸裂薄冰，使踏冰而来的敌军重骑整队沉入冰河。 |
| **中层：背风缓坡与瓮城层**<br>*(海拔 `+8m ~ +15m`)* | 盘山石阶道、半圆形瓮城、关内背风梯田 | **中式瓮城“关门打狗”**：先放敌军先锋冲入半圆瓮城广场，立刻拉下外城千斤铁闸断其退路，四周城墙强弩与滚烫火油同时倾泻。<br>**关厢后勤区**：背靠山崖避风，适合铺设梯田、水井、木炭窑、冶铁炉与医馆，减少暴风雪失温。 |
| **顶层：绝壁山脊长城层**<br>*(海拔 `+22m ~ +35m`)* | 鹰嘴绝壁、主关城楼、高台烽火台、悬崖敌楼 | **真实高程物理加成**：居高临下真实抛物线计算，弓弩射程 `+35%`、破甲 `+25%`，视野可穿透谷底暴风雪迷雾。<br>**滚木礌石物理地形杀**：沿盘山陡坡修建滑槽，敌军爬坡时砍断绳索，燃烧的滚木与巨石沿真实坡度翻滚碾压整条山道敌军。 |

### 2.2 七大可交互生态地貌
1. **河谷肥沃黑土**：支持自由拉点圈地不规则农田，内置土壤肥力热力层，连续种麦会耗尽地力导致减产，需轮作休耕或堆肥恢复。
2. **针叶与红枫山林**：真实树木逐棵砍倒，过度砍伐会导致野鹿绝迹、水土流失及防风林消失，可建“林务棚”人工补种树苗。
3. **花岗岩断崖**：露天采石场开采厚重青石条砖，是升级青砖长城、石基箭塔、青石防火墙与深凿石井的刚需。
4. **深山铁矿 / 石炭脉**：开挖坑道（配木轨矿车），生铁用于铸造明光铠与陌刀；石炭（煤炭）热值与耐烧度为普通木炭的 `2.5` 倍。
5. **活水溪流与地下暗河**：河流提供水车磨坊动力与天然防线；地下隐形水脉热力图决定挖井出水量。
6. **关外草场与中原驿道**：关外草场养殖战马以组建重骑兵；后方峡谷驿道连接中原腹地，每隔 2 天有商队运来精铁、火药与新兵（需派人扫雪清道并防胡骑劫镖）。
7. **险峰山脊与墨家古冢**：天然高程压制点，自由拉线连接绝壁筑城；深山秘境古冢中埋藏《天工残卷》失传书页。

---

## 第三部分：时空双轴与“统一空间热力场”民生防灾体系

### 3.1 四季轮回 × 十二时辰昼夜节律
* **十二时辰昼夜（现实 12 分钟 = 游戏 1 天，支持暂停 / 1x / 2x / 3x）**：
  * **卯时–辰时（清晨）**：山谷起晨雾（降低远程命中率 20%），百姓出屋前往水井打水、伙房用早膳后上工。
  * **巳时–申时（白昼）**：采集、运输、筑城黄金期（效率 `+15%`），互市商队进关，斥候出关侦查。
  * **酉时（黄昏）**：百姓收工汇聚大伙房吃热饭、去医馆换药；守军换岗点燃灯笼与烽火盆；**每日固定触发 1~2 个黄昏网状人性事件卡**。
  * **戌时–寅时（深夜）**：全城灯火与光照视野系统生效，更夫/潜火兵提灯巡夜防失火与细作；北境游骑与精锐最常趁夜色奇袭。
* **四季物候轮回（90 天为一季，360 天为年度历史大劫完整周期）**：
  * **春·解冻春耕（`2°C ~ 12°C`）**：冰河解冻恢复水险，融雪山溪奔涌（水车效率 `+30%`），抢种春麦，收容随春暖南下的流民，警惕春瘟与山洪。
  * **夏·兴工防火（`18°C ~ 32°C`）**：日照最长（建造采集效率 `+25%`），但天干物燥火险飙升，木屋密集区极易自燃走水，敌军夏季骚扰偏爱放火矢烧粮田。
  * **秋·红枫抢收（`6°C ~ 16°C`）**：全年最忙窗口，抢收金麦、砍树烧炭、腌肉酿酒（收晚遇早霜减产 `40%`），同时“秋高马肥”，胡骑攻城频率飙升。
  * **冬·朔雪封河（`-8°C ~ -30°C`）**：农田冰封停产，低于 `-15°C` 河流封冻成敌军大道，浅水井结冰。全城猛烧木炭/石炭防冻伤，迎击第 360 天北境十万大军年度总攻。

### 3.2 高自由度硬核民生与防灾四支柱
1. **水脉勘探与挖井系统**：建造水井时地表显示半透明青蓝色地下水脉热力图。水井提供全城饮水、伙房/医馆用水及救火水源；入冬前必须用石料将普通土井升级为带保温木棚的**深凿石井**以防冻裂停水。
2. **防火系数与潜火消防体系**：
   * 建筑按材质分易燃度（茅草屋 > 原木营房 > 砖木瓦房 > 青石城墙），铁匠铺、木炭窑与伙房自带火星外溢半径。
   * 玩家需通过**下风口分区规划、砌筑青石防火墙（Firebreak）、水井覆盖、建造潜火望楼（古代消防队）**防控火灾；走水时潜火兵提桶奔赴水井扑救，支持紧急拆除相邻木屋隔断火线。
3. **伙房与真实饮食加工链**：
   * 小麦 $\rightarrow$ 水车磨坊磨粉 $\rightarrow$ 伙房制成炊饼/热汤面，搭配猎肉、菜蔬与烧刀子烈酒。
   * 饮食多样性（主食+蔬菜+肉食+热汤齐备）拉满健康度并提升守军 `25%` 体力与抗寒力；夜战期间伙房民夫会冒箭雨挑热汤与烧酒桶上城头补给。
4. **医馆与重伤老兵抢救**：
   * 战场血量归零士兵约 `45%` 进入“重伤濒死”，由担架队抬回医馆消耗金创药救治以保留高星老兵经验；若战后尸骸未及时清理或严重冻伤，会爆发风寒疫病与营啸，需在医馆隔离煎药。

---

## 第四部分：物理方阵战斗 × 跨代天工底牌 × 五将亲临

### 4.1 “什/队”物理编制方阵与四大阵型
* **编制与渲染**：每队 `12–24` 名士兵 + 旗手 + 队正，支持《全面战争》式**鼠标右键拖拽自由拉宽/加厚阵线与指定朝向**。
* **四大物理阵型**：
  1. **圆盾拒马阵 (`Hold Ground`)**：前排蹲身立大盾、后排长戟 `45°` 斜刺，物理挡停冲锋敌骑并触发高额反冲锋穿刺伤害，侧后极脆、移速极慢。
  2. **楔形凿阵 (`Wedge Charge`)**：重骑/陌刀队排成尖锥冲锋，按助跑距离与下坡坡度实时计算动能，撞飞前排撕裂敌阵。
  3. **雁行齐射阵 (`Volley`)**：三段轮射（前排蹲射、中排瞄准、后排装填），支持手动框选“火矢覆盖区”。
  4. **疏散矢阵 (`Loose`)**：拉大士兵间距，降低 `50%` 敌方投石机与箭雨溅射伤亡。
* **真实士气与严寒失温**：侧翼被包抄、断粮、严重失温或城门被破会猛扣士气导致溃败逃命；`-18°C` 寒夜下离火盆过远会累积冻伤，需安排方阵回篝火轮换烤火或分发烧刀子烈酒（90秒免疫严寒且士气锁定不溃，酒醒后疲惫）。

### 4.2 三大边军流派 × 【天工核心】跨代底牌
* **三大边军流派**：**镇北守备军**（重甲陌刀/神臂强弩/瓮城火油）、**羽林铁骑营**（玄甲重骑/白马义从弓骑/关外劫粮）、**玄甲墨工司**（连发三弓床弩/悬崖滚木滑槽/火龙出水火箭车）。
* **【天工核心】不可再生底牌**：开局仅拥有 **3 枚上古墨家天工核心**。危急时刻消耗 1 枚可激活毁灭级战场技能（如全城连弩超载齐射或引爆冰河暗雷），使用后永久损毁，迫使玩家在底牌耗尽前通过百工书院研读《天工残卷》实现本土替代量产。

### 4.3 五位传奇将领与 `F1–F5` 亲临跟拍操作
战时按 `Space` 开启战术慢动作微操，按 `F1–F5` 一键切入对应将领低角跟拍视角，亲自挥刀劈阵或操控城头重型床弩/震天雷瞄准击发：

| 快捷键 | 传奇将领身份 | 内政驻守加成 | 亲临战场主动绝技 |
| :--- | :--- | :--- | :--- |
| **`F1`** | **主将（墨家传人）** | 驻守**镇守府/书院**：《天工残卷》破译速度 `+35%` | **【天工过载】**：激活天工核心，使操控的城防重器射速翻倍并附带破甲爆裂伤害 |
| **`F2`** | **重甲陌刀将** | 驻守**兵营/城防司**：城墙耐久上限 `+25%`，维修耗材降低 | **【不动如山】**：劈出扇形气浪击退敌军，并在身前架起绝对防御玄铁盾墙 |
| **`F3`** | **神机火器娘** | 驻守**火药司/锻造坊**：精钢与火药产量 `+30%` | **【暴雨梨花】**：架设便携式多管连弩倾泻箭雨，对密集步兵造成毁灭性压制 |
| **`F4`** | **鬼谷毒医** | 驻守**医馆**：杜绝瘟疫爆发，重伤老兵恢复速度翻倍 | **【五毒瘴雾】**：投掷毒烟罐大范围致盲敌方弓手，并持续削弱重甲单位护甲 |
| **`F5`** | **暗夜密探** | 驻守**胡汉互市/望火楼**：提前预警敌军兵种，延缓朝廷猜忌 | **【飞檐绝杀】**：发射钩索飞跃障碍突进敌方后排，秒杀萨满祭司或破坏投石机 |

---

## 第五部分：网状叙事、朝堂博弈与五大结局矩阵

### 5.1 五大终局通关路线（第 360 天总攻结算）
1. **【孤忠擎天】（忠臣救国线）**：`民心 >= 80` 且 `朝廷猜忌 <= 45`，守住第 360 天总攻。终战时全城百姓自发登城助战，苦守七日七夜后南朝援军终至，史书尊为“北疆柱石”。
2. **【另立新朝】（铁血割据线）**：`朝廷猜忌 >= 80` 触发第 300 天朝廷平叛军与北境铁骑“前后夹击战”，击溃或招降禁军后斩北境大汗王旗，于镇北关祭天立旗争霸天下。
3. **【机关永夜】（极端机械线）**：`民心 <= 25` 且耗尽全部 3 枚天工核心，解锁全套【玄甲墨工司】顶级重器。牺牲民生榨干资源打造冰冷机械死城，以纯自动化火力绞杀十万大军。
4. **【火种西迁】（隐世传承线）**：城防危急时启动【密道突围】，转为夜间护送战，保护携带《天工残卷》与百姓的车队撤入昆仑秘境，**下周目继承全部已破译科技蓝图与核心将领**。
5. **【身死道消】（历史尘埃线）**：城破、民心归零爆发全城哗变，或猜忌满值时交出兵权入京被赐死。

### 5.2 核心人性博弈事件剧本规范（JSON 驱动）
所有黄昏事件均通过外部 JSON 配置表驱动，支持**前置指标判定、门客好感度增减、全局状态标记（Flags）与延时后续事件链**：

```json
[
  {
    "event_id": "EVT_001_SNOW_KNOCK",
    "title": "寒夜敲门声",
    "description": "风雪交加，三十余名衣衫褴褛的逃难百姓跪在吊桥外哭喊求救，其中多是妇孺与染病老人。此时城内余粮仅够守军吃五天，一旦开城，不仅粮食见底，还可能混入北境细作。",
    "trigger_conditions": {
      "day_range": [8, 25],
      "max_food": 150,
      "forbidden_flags": ["EVT_001_DONE"]
    },
    "choices": [
      {
        "choice_id": "C1_OPEN_GATE",
        "label": "开城全数收容，分食军粮",
        "resource_delta": { "food": -80, "morale": 18, "population": 15 },
        "hero_affinity_delta": { "HERO_GENERAL": 10, "HERO_SPY": -5 },
        "set_flags": ["EVT_001_DONE", "REFUGEES_ACCEPTED"],
        "schedule_delayed_event": {
          "event_id": "EVT_001B_SPY_ARSON",
          "delay_days": 3,
          "probability": 0.3
        }
      },
      {
        "choice_id": "C2_ONLY_CRAFTSMEN",
        "label": "只放青壮年工匠入关，老弱拒之门外",
        "resource_delta": { "morale": -15, "population": 6 },
        "hero_affinity_delta": { "HERO_GENERAL": -12 },
        "set_flags": ["EVT_001_DONE"]
      },
      {
        "choice_id": "C3_DRIVE_AWAY",
        "label": "鸣镝驱离，紧闭关门",
        "resource_delta": { "morale": -25 },
        "set_flags": ["EVT_001_DONE"]
      }
    ]
  },
  {
    "event_id": "EVT_002_IMPERIAL_ENVOY",
    "title": "钦差索图",
    "description": "京城派来的监军太监在工坊见识了改良连发神臂弩的威力，当晚暗示若献上图纸与精钢便为你请功；否则参你一本“私造禁器、意图不轨”。",
    "trigger_conditions": {
      "min_day": 20,
      "min_suspicion": 35,
      "required_tech": "TECH_REPEATING_CROSSBOW",
      "forbidden_flags": ["EVT_002_DONE"]
    },
    "choices": [
      {
        "choice_id": "C1_GIVE_REAL_BLUEPRINT",
        "label": "交出真图纸与两箱精钢",
        "resource_delta": { "refined_steel": -50, "suspicion": -20, "morale": -10 },
        "set_flags": ["EVT_002_DONE", "ENEMY_HAS_CROSSBOW_TECH"]
      },
      {
        "choice_id": "C2_FAKE_BLUEPRINT_BRIBE",
        "label": "奉上重金与暗藏缺陷的假图纸",
        "resource_delta": { "silver": -400, "suspicion": -10 },
        "hero_affinity_delta": { "HERO_SPY": 15 },
        "set_flags": ["EVT_002_DONE"]
      },
      {
        "choice_id": "C3_DETAIN_ENVOY",
        "label": "严词拒绝，软禁监军",
        "resource_delta": { "suspicion": 30, "morale": 12 },
        "hero_affinity_delta": { "HERO_ARTIFICER": 15 },
        "set_flags": ["EVT_002_DONE", "ENVOY_DETAINED"]
      }
    ]
  },
  {
    "event_id": "EVT_003_MEDICINE_TRIAL",
    "title": "试药之痛",
    "description": "关内爆发军营热病，现有草药已尽。鬼谷毒医拿出一份来自《天工残卷》的以毒攻毒猛药方，但未经人体试药。监牢里正好关着十名北境俘虏。",
    "trigger_conditions": {
      "min_day": 35,
      "min_wounded": 10,
      "forbidden_flags": ["EVT_003_DONE"]
    },
    "choices": [
      {
        "choice_id": "C1_PRISONER_TRIAL",
        "label": "用北境俘虏活体试药",
        "resource_delta": { "morale": -10, "wounded": -10 },
        "hero_affinity_delta": { "HERO_GENERAL": -15, "HERO_DOCTOR": 10 },
        "set_flags": ["EVT_003_DONE"]
      },
      {
        "choice_id": "C2_DOCTOR_SELF_TRIAL",
        "label": "毒医亲自以身试药（重伤卧床10天）",
        "resource_delta": { "wounded": -10 },
        "hero_affinity_delta": { "HERO_DOCTOR": 20, "HERO_GENERAL": 15 },
        "set_flags": ["EVT_003_DONE", "DOCTOR_INJURED_10D"]
      }
    ]
  },
  {
    "event_id": "EVT_004_AMP_SURGERY",
    "title": "断臂求生",
    "description": "重甲陌刀将为死守瓮城缺口左臂重伤坏疽。鬼谷毒医表示：若立刻斩断左臂可保命但再也举不起玄铁盾；若消耗1枚【上古天工核心】重塑机关义肢，或可逆天改命。",
    "trigger_conditions": {
      "post_battle": true,
      "required_flags": ["GENERAL_CRITICAL_INJURY"],
      "forbidden_flags": ["EVT_004_DONE"]
    },
    "choices": [
      {
        "choice_id": "C1_USE_CORE_PROSTHETIC",
        "label": "消耗1枚【天工核心】为其重塑机关铁臂",
        "resource_delta": { "cores_left": -1 },
        "hero_affinity_delta": { "HERO_GENERAL": 30 },
        "set_flags": ["EVT_004_DONE", "GENERAL_MECHANICAL_ARM"]
      },
      {
        "choice_id": "C2_AMPUTATE",
        "label": "含泪断臂保命（转职为兵营教头）",
        "hero_affinity_delta": { "HERO_GENERAL": 5 },
        "set_flags": ["EVT_004_DONE", "GENERAL_AMPUTATED"]
      }
    ]
  },
  {
    "event_id": "EVT_005_SCORCHED_EARTH",
    "title": "绝境焚城计",
    "description": "第330天，北境十万铁骑已过黑水河。关内粮草火油见底，神机火器娘提议将中层天工坊与下游民居灌满猛火油，诱敌深入后引爆整座外城同归于尽。",
    "trigger_conditions": {
      "day_range": [330, 330],
      "forbidden_flags": ["EVT_005_DONE"]
    },
    "choices": [
      {
        "choice_id": "C1_BURN_OUTER_CITY",
        "label": "批准焦土焚城计（摧毁外城，决战直接炸毁40%敌军）",
        "resource_delta": { "morale": -35 },
        "set_flags": ["EVT_005_DONE", "OUTER_CITY_SCORCHED"]
      },
      {
        "choice_id": "C2_OVERLOAD_ALL_CORES",
        "label": "拒绝焚城，决战启动全部剩余【天工核心】超载",
        "resource_delta": { "morale": 15 },
        "set_flags": ["EVT_005_DONE", "ALL_CORES_OVERLOAD_READY"]
      },
      {
        "choice_id": "C3_WESTWARD_EXODUS",
        "label": "启动【火种西迁】撤离准备",
        "set_flags": ["EVT_005_DONE", "EXODUS_ROUTE_ACTIVE"]
      }
    ]
  }
]
```

---

## 第六部分：单人 + AI 工程落地架构规范（Unity 6 URP）

### 6.1 推荐工程目录结构
```text
Assets/
├── _Project/
│   ├── Configs/               # JSON 静态配置表（Events.json, TechTree.json, WaveConfigs.json）
│   ├── Scripts/
│   │   ├── Core/              # EventBus, WorldTimeManager (四季/十二时辰/子弹时间), ResourceManager
│   │   ├── Spatial/           # UnifiedSpatialGrid (128x128水脉/防火/肥力/温度场与热力图生成)
│   │   ├── Simulation/        # 自由圈地农田、水井/太平缸/伙房/医馆状态机、兵农转换调度
│   │   ├── Combat/            # SquadFormationController (弹簧槽位方阵), 拖拽拉阵, F1-F5亲临操炮控制器
│   │   ├── Narrative/         # NarrativeEventEngine (JSON条件解析与延时事件队列)
│   │   └── UI/                # 纯视图层 (MVP模式，订阅 EventBus 刷新 HUD)
│   └── Shaders/               # 宋元岩彩风格化 Shader、地形热力图叠加 Shader、冰河裂纹 Shader
```

### 6.2 核心底层模块 1：`UnifiedSpatialGrid.cs`（统一 `128×128` 空间热力场）
```csharp
using UnityEngine;

namespace FrontierBastion.Spatial
{
    public enum GridLayerType
    {
        WaterVein,      // 地下水脉层 (0~100)
        FireHazard,     // 火险与温度热力层 (0~100, >70易自燃)
        SoilFertility,  // 土壤肥力层 (0~100, 耕作消耗/休耕恢复)
        WarmthCoverage  // 寒冬火盆/建筑取暖覆盖层 (-30°C ~ +30°C)
    }

    public class UnifiedSpatialGrid : MonoBehaviour
    {
        public static UnifiedSpatialGrid Instance { get; private set; }

        [Header("网格配置")]
        public int gridSize = 128;
        public float cellSize = 2.0f;
        public Vector3 gridOrigin = Vector3.zero;

        private float[,] _waterVeinLayer;
        private float[,] _fireHazardLayer;
        private float[,] _soilFertilityLayer;
        private float[,] _warmthLayer;

        private Texture2D _heatmapTexture;
        private Color[] _pixelBuffer;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            InitializeLayers();
        }

        private void InitializeLayers()
        {
            _waterVeinLayer = new float[gridSize, gridSize];
            _fireHazardLayer = new float[gridSize, gridSize];
            _soilFertilityLayer = new float[gridSize, gridSize];
            _warmthLayer = new float[gridSize, gridSize];

            _heatmapTexture = new Texture2D(gridSize, gridSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            _pixelBuffer = new Color[gridSize * gridSize];

            for (int x = 0; x < gridSize; x++)
            {
                for (int z = 0; z < gridSize; z++)
                {
                    float noise = Mathf.PerlinNoise(x * 0.08f, z * 0.08f);
                    _waterVeinLayer[x, z] = Mathf.Clamp(noise * 100f, 5f, 100f);
                    _soilFertilityLayer[x, z] = Mathf.Clamp((1f - noise * 0.5f) * 85f, 20f, 100f);
                    _fireHazardLayer[x, z] = 10f;
                    _warmthLayer[x, z] = 0f;
                }
            }
        }

        public Vector2Int WorldToGrid(Vector3 worldPos)
        {
            int x = Mathf.FloorToInt((worldPos.x - gridOrigin.x) / cellSize);
            int z = Mathf.FloorToInt((worldPos.z - gridOrigin.z) / cellSize);
            return new Vector2Int(Mathf.Clamp(x, 0, gridSize - 1), Mathf.Clamp(z, 0, gridSize - 1));
        }

        public float GetValue(GridLayerType layer, Vector3 worldPos)
        {
            Vector2Int coord = WorldToGrid(worldPos);
            return GetLayerArray(layer)[coord.x, coord.y];
        }

        public void ApplyRadialInfluence(GridLayerType layer, Vector3 worldCenter, float worldRadius, float deltaCenterValue)
        {
            float[,] targetLayer = GetLayerArray(layer);
            Vector2Int center = WorldToGrid(worldCenter);
            int cellRadius = Mathf.CeilToInt(worldRadius / cellSize);

            for (int dx = -cellRadius; dx <= cellRadius; dx++)
            {
                for (int dz = -cellRadius; dz <= cellRadius; dz++)
                {
                    int gx = center.x + dx;
                    int gz = center.y + dz;
                    if (gx < 0 || gx >= gridSize || gz < 0 || gz >= gridSize) continue;

                    float dist = Mathf.Sqrt(dx * dx + dz * dz) * cellSize;
                    if (dist <= worldRadius)
                    {
                        float falloff = 1f - (dist / worldRadius);
                        targetLayer[gx, gz] = Mathf.Clamp(targetLayer[gx, gz] + deltaCenterValue * falloff, -50f, 100f);
                    }
                }
            }
        }

        public Texture2D UpdateAndGetHeatmapTexture(GridLayerType layer)
        {
            float[,] data = GetLayerArray(layer);
            for (int z = 0; z < gridSize; z++)
            {
                for (int x = 0; x < gridSize; x++)
                {
                    float normalized = Mathf.Clamp01(data[x, z] / 100f);
                    Color col = layer switch
                    {
                        GridLayerType.WaterVein => Color.Lerp(new Color(0.8f, 0.2f, 0.1f, 0.35f), new Color(0.1f, 0.6f, 1f, 0.55f), normalized),
                        GridLayerType.FireHazard => Color.Lerp(new Color(0.2f, 0.8f, 0.3f, 0.3f), new Color(1f, 0.2f, 0.05f, 0.65f), normalized),
                        GridLayerType.SoilFertility => Color.Lerp(new Color(0.6f, 0.5f, 0.2f, 0.3f), new Color(0.2f, 0.85f, 0.2f, 0.55f), normalized),
                        GridLayerType.WarmthCoverage => Color.Lerp(new Color(0.1f, 0.4f, 0.9f, 0.45f), new Color(1f, 0.5f, 0.1f, 0.55f), normalized),
                        _ => Color.clear
                    };
                    _pixelBuffer[z * gridSize + x] = col;
                }
            }
            _heatmapTexture.SetPixels(_pixelBuffer);
            _heatmapTexture.Apply();
            return _heatmapTexture;
        }

        private float[,] GetLayerArray(GridLayerType layer)
        {
            return layer switch
            {
                GridLayerType.WaterVein => _waterVeinLayer,
                GridLayerType.FireHazard => _fireHazardLayer,
                GridLayerType.SoilFertility => _soilFertilityLayer,
                GridLayerType.WarmthCoverage => _warmthLayer,
                _ => _waterVeinLayer
            };
        }
    }
}
```

### 6.3 核心底层模块 2：`SquadFormationController.cs`（弹簧槽位物理方阵）
```csharp
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace FrontierBastion.Combat
{
    public enum FormationStance
    {
        HoldGround,   // 圆盾拒马阵
        WedgeCharge,  // 楔形凿阵
        Volley,       // 雁行齐射阵
        Loose         // 疏散矢阵
    }

    [RequireComponent(typeof(NavMeshAgent))]
    public class SquadFormationController : MonoBehaviour
    {
        [Header("编制参数")]
        public int unitCount = 24;
        public int columns = 6;
        public float unitSpacing = 1.1f;
        public FormationStance currentStance = FormationStance.HoldGround;

        [Header("物理弹簧阻尼")]
        public float slotSpringSpeed = 8.0f;
        public float rotationSmoothSpeed = 10.0f;

        [Header("战场士气与严寒状态")]
        [Range(0f, 100f)] public float morale = 100f;
        [Range(0f, 100f)] public float hypothermia = 0f;
        public bool isRouting = false;

        private NavMeshAgent _anchorAgent;
        private readonly List<Transform> _soldierTransforms = new List<Transform>();
        private Vector3[] _localSlotOffsets;
        private Vector3 _targetFacingDirection;

        private void Awake()
        {
            _anchorAgent = GetComponent<NavMeshAgent>();
            _targetFacingDirection = transform.forward;
            _localSlotOffsets = new Vector3[unitCount];
            RecalculateFormationSlots(columns, unitSpacing);
        }

        public void RegisterSoldiers(List<Transform> soldiers)
        {
            _soldierTransforms.Clear();
            _soldierTransforms.AddRange(soldiers);
        }

        public void CommandMoveAndForm(Vector3 targetCenter, Vector3 facingDir, int newColumns)
        {
            if (isRouting) return;
            columns = Mathf.Clamp(newColumns, 3, 12);
            _targetFacingDirection = facingDir.sqrMagnitude > 0.01f ? facingDir.normalized : transform.forward;
            RecalculateFormationSlots(columns, currentStance == FormationStance.Loose ? unitSpacing * 1.6f : unitSpacing);
            _anchorAgent.SetDestination(targetCenter);
        }

        public void SetStance(FormationStance newStance)
        {
            currentStance = newStance;
            float spacing = (newStance == FormationStance.Loose) ? unitSpacing * 1.6f : unitSpacing;
            RecalculateFormationSlots(columns, spacing);
        }

        private void RecalculateFormationSlots(int cols, float spacing)
        {
            int rows = Mathf.CeilToInt((float)unitCount / cols);
            for (int i = 0; i < unitCount; i++)
            {
                int r = i / cols;
                int c = i % cols;
                float offsetX = (c - (cols - 1) * 0.5f) * spacing;
                float offsetZ = ((rows - 1) * 0.5f - r) * spacing;

                if (currentStance == FormationStance.WedgeCharge)
                {
                    offsetZ -= Mathf.Abs(offsetX) * 0.65f;
                }
                _localSlotOffsets[i] = new Vector3(offsetX, 0f, offsetZ);
            }
        }

        private void Update()
        {
            UpdateAnchorRotation();
            UpdateSoldierSpringPositions();
        }

        private void UpdateAnchorRotation()
        {
            if (_anchorAgent.velocity.sqrMagnitude > 0.2f)
            {
                Quaternion moveRot = Quaternion.LookRotation(_anchorAgent.velocity.normalized);
                transform.rotation = Quaternion.Slerp(transform.rotation, moveRot, Time.deltaTime * rotationSmoothSpeed);
            }
            else if (_targetFacingDirection.sqrMagnitude > 0.01f)
            {
                Quaternion targetRot = Quaternion.LookRotation(_targetFacingDirection);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * rotationSmoothSpeed);
            }
        }

        private void UpdateSoldierSpringPositions()
        {
            int count = Mathf.Min(_soldierTransforms.Count, _localSlotOffsets.Length);
            for (int i = 0; i < count; i++)
            {
                Transform soldier = _soldierTransforms[i];
                if (soldier == null || !soldier.gameObject.activeSelf) continue;

                Vector3 desiredWorldPos = transform.TransformPoint(_localSlotOffsets[i]);
                if (Physics.Raycast(desiredWorldPos + Vector3.up * 10f, Vector3.down, out RaycastHit hit, 25f, LayerMask.GetMask("Terrain")))
                {
                    desiredWorldPos.y = hit.point.y;
                }

                soldier.position = Vector3.Lerp(soldier.position, desiredWorldPos, Time.deltaTime * slotSpringSpeed);
                soldier.rotation = Quaternion.Slerp(soldier.rotation, transform.rotation, Time.deltaTime * rotationSmoothSpeed);
            }
        }

        public void ApplyMoraleDamage(float amount)
        {
            if (isRouting) return;
            morale = Mathf.Clamp(morale - amount, 0f, 100f);
            if (morale <= 0f)
            {
                isRouting = true;
                _anchorAgent.speed *= 1.35f;
            }
        }
    }
}
```

---

## 第七部分：三阶段务实交付路线图（防烂尾红线）

* **阶段 1 · 新品节免费 Demo（第 1–6 个月）**：
  * 完成 `UnifiedSpatialGrid`、`WorldTimeManager`、`SquadFormationController` 与 `NarrativeEventEngine` 核心闭环。
  * 精雕 **1 座三层立体雪关（雁门雪关）** + **镇北守备军**流派 + **3 枚天工核心** + 完整的春夏秋冬四季循环与 5 天生死守关体验，目标冲刺 Steam `20,000+` 愿望单。
* **阶段 2 · Steam Early Access 抢先体验（第 7–11 个月）**：
  * 开放**朔北征戍大地图（首发 5 座地貌迥异名关）** + **三大边军流派** + **五位传奇将领 `F1–F5` 亲临系统** + **永冬无尽模式**，定价 `$19.99 / ¥68–¥78` 正式发售回血。
* **阶段 3 · 1.0 正式版与创意工坊长尾（发售后 6 个月）**：
  * 补齐全部 **12 座名关**、**10 个名战残局剧本** 与 **筑关工坊（Steam Workshop 关隘高程与波次编辑器）**，延展 3–5 年生命周期。