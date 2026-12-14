# 《朔雪孤关 / Frontier Bastion》

基于 **Unity 6.7 LTS (`6000.7.0f1`) + URP 17.7** 开发的宋元边塞战略城建 + 动作骑战游戏原型。架构严格遵循 [`Docs/Master_GDD_v2.md`](Docs/Master_GDD_v2.md)：全模块通过强类型 `EventBus` 解耦（零单例强耦合）、数据驱动 JSON/ScriptableObject 配置、支持 3D 资产零代码热插拔（`VisualAssetCatalog.asset`）。

---

## 环境要求

| 工具 | 推荐版本 | 说明 |
| :--- | :--- | :--- |
| **Unity Editor** | **6000.7.0f1 (Unity 6 LTS)** | 需安装 Windows Build Support（使用 URP 17.7 + uGUI 2.7） |
| **Git + Git LFS** | Git 2.40+ / Git LFS 3.x | 拉取混元 3D 角色 4K 贴图必须启用 `git lfs` |
| **Node.js** | 20+ / 22+（原生 `fetch`） | 一键拉取 PolyHaven CC0 公共贴图、天空盒与扫描模型 |
| **显卡建议** | 独立显卡（GTX 1660 / RTX 3060 及以上） | 核显轻薄本请使用下方 `--no-fir` 轻量模式 |
| **Blender**（可选） | 4.2 LTS | 仅在需要修改并重新导出宋式古建 FBX 时需要 |

---

## 一、快速上手与启动命令

### 1. 克隆仓库（含全部代码、Blender 古建模型与 Git LFS 混元 3D 贴图）

```powershell
# 首次使用 Git LFS 需先初始化一次
git lfs install

# SSH 方式克隆（推荐）
git clone git@github.com:xiaoyong1219/FrontierBastion.git
cd FrontierBastion

# 或 HTTPS 方式克隆
# git clone https://github.com/xiaoyong1219/FrontierBastion.git
```

> 若克隆后发现 `UnityProject/Assets/_Project/Models/Hunyuan3D/Textures/` 下图片体积只有几百字节（未自动拉取 LFS 实体），补执行一次：
> ```powershell
> git lfs pull
> ```

### 2. 一键同步 PolyHaven CC0 材质、4K 天空盒与扫描模型

```powershell
# 【独显高配电脑】拉齐全部 14 张 2K PBR 贴图 + 4 张 4K/2K PureSky 天空盒 + 扫描巨石 + 237MB 高模扫描冷杉
node Tools/download_polyhaven_assets.mjs

# 【核显/轻薄本推荐】跳过 237MB 高模扫描冷杉，自动使用内置轻量程序化松林，帧率大幅提升
node Tools/download_polyhaven_assets.mjs --no-fir
```

### 3. 处理可选的本地 MCP 插件依赖（首次在新电脑打开前）

本仓库为本地 AI 协同开发保留了 `UnityProject/Packages/manifest.json` 中的本地路径依赖：
```json
"com.gamelovers.mcp-unity": "file:../../Tools/mcp-unity",
```
如果新电脑没有放 `Tools/mcp-unity`，打开 Unity 前可先删除该行（或执行以下 PowerShell 命令一键移除）：

```powershell
(Get-Content UnityProject/Packages/manifest.json) | Where-Object { $_ -notmatch "com\.gamelovers\.mcp-unity" } | Set-Content UnityProject/Packages/manifest.json -Encoding UTF8
```

### 4. 启动 Unity 工程并运行游戏

- **方式 A：通过 Unity Hub 启动（推荐）**
  1. 打开 **Unity Hub** -> 点击 **添加（Add）** -> 选择本仓库内的 `UnityProject` 目录。
  2. 选择 **Unity `6000.7.0f1`** 打开项目，等待首次导入与着色器编译完成。
  3. 在 Project 窗口打开主场景：
     `Assets/_Project/Scenes/YanmenPass_Greybox.unity`
  4. 点击 Unity 顶部菜单一键刷新并绑定全部资产与地貌：
     `FrontierBastion -> 阶段三 -> 生成三层立体雁门雪关灰盒场景`
  5. 点击顶部 **▶ Play** 按钮即可进入游戏！

- **方式 B：PowerShell 命令行直接启动 Unity Editor**
  ```powershell
  # 按本机实际 Unity 安装路径调整 Unity.exe 位置
  & "D:\Unity\Editor\6000.7.0f1\Editor\Unity.exe" -projectPath "$PWD\UnityProject"
  ```

---

## 二、游戏内操作与快捷按键

| 功能分类 | 操作方式 | 说明 |
| :--- | :--- | :--- |
| **战略视角** | `W / A / S / D` 或中键拖拽 | 平移山谷地图 |
| **360° 旋转** | **鼠标右键拖拽** | 自由环绕旋转俯仰视角 |
| **缩放视距** | 鼠标滚轮 | 远景全景 ↔ 近景街巷建筑无缝缩放 |
| **实时小地图** | **点击或拖拽左下角舆图** | 镜头直接飞往山谷任意位置 |
| **关厢城建** | 点击右下角手绘图标 → 左键地面落址 | 建造梯田农垦、深掘石井、望楼箭亭、济世医馆、青铜火盆（右键取消） |
| **伐木与民夫** | 左键点击林间树木 / 按 `B` 敲警钟 | 砍伐松木获取木材，敲响警钟集结民夫 |
| **排兵布阵** | 左键选中方阵后拖拽地面 / `1~4` 键 | 切换圆盾固守 / 楔形突击 / 神臂齐射 / 疏散防炮 |
| **主将亲临骑战** | 按 `F1`（或点击中下**主将立绘卡**） | 切入第三人称骑马视角：`WASD` 策马、`Shift` 疾驰、`空格` 战马突刺、左键挥刀、`E` 绝技、`Esc` 返回俯视 |
| **英雄锚点速切** | `F1` ~ `F5` | 快速切换主将 / 陌刀 / 强弩 / 医馆 / 桥头密探视角 |
| **四季与时速** | 顶部栏按钮 | 切换 **金秋 / 残阳 / 寒冬** 天光及 `停 / 1x / 2x / +时` |
| **3D 热力与机关** | 小地图右侧按钮 | 投影水脉 / 火险 / 取暖 3D 热力圈、起落千斤铁闸、触发黄昏抉择 |
| **赏景与音效** | 按 `H` / 按 `M` | `H` 隐藏全部 UI 进入纯净摄影模式；`M` 静音/恢复边塞声景 |

---

## 三、开发、测试与资产管线命令

### 1. 运行全部 42 项自动化单元测试（EditMode）

- **Unity 内运行**：菜单 `Window -> General -> Test Runner -> EditMode -> Run All`（预期结果：**42/42 Passed**）。
- **命令行无头运行**：
  ```powershell
  & "D:\Unity\Editor\6000.7.0f1\Editor\Unity.exe" -batchmode -projectPath "$PWD\UnityProject" -runTests -testPlatform EditMode -testResults "$PWD\test-results.xml"
  ```

### 2. Blender 4.2 自动化重导出宋式古建 FBX（可选）

安装 Blender 4.2 LTS 后可执行，自动导出至 `UnityProject/Assets/_Project/Models/BlenderArch/`：

```powershell
# 导出石井、望楼亭子、医馆、重檐主城楼
blender --background --python Tools/BlenderScripts/build_song_architecture_fbx.py

# 导出宋式石拱桥、旋转水车磨坊、宋式石墙合院民居
blender --background --python Tools/BlenderScripts/build_song_valley_landmarks_fbx.py
```

### 3. 混元 3D 批量出模脚本（可选，需自有腾讯云 API Key）

```powershell
$env:HUNYUAN3D_API_KEY = "你的_sk_密钥"
node Tools/generate_hunyuan3d_batch.mjs --only Hero_MountedGeneral
```
导出后在 Unity 中执行菜单 `FrontierBastion -> 混元3D -> 一键同步导入并热换装全场景` 即可自动减面烘焙并绑定至 [`VisualAssetCatalog.asset`](UnityProject/Assets/_Project/Configs/VisualAssetCatalog.asset)。

---

## 四、核心架构与目录概览

- `Docs/Master_GDD_v2.md`：总策划白皮书与技术红线规范
- `Tools/`：Blender 古建建模脚本、PolyHaven 资源同步脚本、混元 3D 出模脚本
- `UnityProject/Assets/_Project/`：
  - `Scripts/Core/`：`EventBus`、`WorldTimeManager`、`ResourceManager`、`VisualAssetCatalog`
  - `Scripts/Simulation/`：`UnifiedSpatialGrid`、`CivilBuildingSimulator`、`DynamicAtmosphereController`、`WaterwheelRotator`、`PeasantWorkerSystem`
  - `Scripts/Combat/`：`HeroMountedController`、`SquadFormationController`、`FrontierBattlefieldController`、`WaveDirector`、`TacticalCameraController`、`BattlefieldVfxController`
  - `Scripts/Narrative/`：`NarrativeEventEngine`、`EndingEvaluator`
  - `Scripts/UI/`：`FrontierSteamUICanvas`（Steam 风格 uGUI + 实时小地图）、`MinimapClickController`
  - `Shaders/`：8 套自定义 URP 着色器（宋元写实光照、折射冰河、GPU 骨骼动画、风吹战旗、立体烽火、柔羽雪花、地表热力投影）
  - `Tests/Editor/`：42 项 EditMode 核心单元测试
