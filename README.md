# 《朔雪孤关 / Frontier Bastion》

基于 **Unity 6.7 LTS (`6000.7.0f1`) + URP 17.7** 开发的宋元边塞战略城建 + 动作骑战游戏原型。架构严格遵循 [`Docs/Master_GDD_v2.md`](Docs/Master_GDD_v2.md)：全模块通过强类型 `EventBus` 解耦（零单例强耦合）、数据驱动 JSON/ScriptableObject 配置、支持 3D 资产零代码热插拔（`VisualAssetCatalog.asset`）。

## 核心特性

- **底层模拟与时空系统 (`Scripts/Core` & `Scripts/Simulation`)**
  - `EventBus` 强类型事件总线 + `WorldTimeManager` 十二时辰/四季物候/360天大劫倒计时/实时气温风向。
  - `UnifiedSpatialGrid` 128×128 四层空间影响场（水脉、火险、土壤肥力、寒冬取暖）+ 3D 地表热力投影 Shader。
  - 完整民生城建循环（打井、梯田农垦、望楼、医馆、火盆、伐木与民夫调度）及 12 项多分支宋元叙事抉择（`Events.json`）+ 结局史书判定。
- **战斗与动作骑战 (`Scripts/Combat`)**
  - 三层高低差攻防结算、冰河封冻/天工破冰沉敌、千斤铁闸瓮城、拖拽布阵与阵型切换。
  - `F1` 传奇主将第三人称骑马挥刀冲锋系统 + GPU 运动学骨骼动画 Shader（`AnimatedUnitPBR.shader`）。
- **宋代山谷场景与美术管线 (`Scripts/Editor` & `Tools/BlenderScripts`)**
  - URP 17.7 + SSAO + ACES Filmic 后处理 + 4K/2K 实拍 PureSky HDRI 天空盒 + 折射冰河 Shader。
  - Blender 4.2 自动化雕塑宋式古建（主城楼、石拱桥、旋转水车磨坊、石墙合院、石井、望楼、医馆）。
  - Steam 风格手绘图标 `uGUI Canvas` + 可点击直飞的实时俯视 `RenderTexture` 小地图。
- **自动化验证**：包含 42 项 EditMode 单元测试（全部通过）。

## 在新电脑上运行

1. 克隆仓库（含 Git LFS 混元 3D 角色贴图与全部 7 座 Blender 宋式古建模型）：
   ```powershell
   git lfs install
   git clone git@github.com:xiaoyong1219/FrontierBastion.git
   ```
2. （可选但推荐）一键从 PolyHaven CC0 官方 CDN 拉取 2K 地表/城砖 PBR 贴图、4K 实拍天空盒与扫描巨石/冷杉：
   ```powershell
   node Tools/download_polyhaven_assets.mjs
   # 若电脑为核显/轻薄本，可加 --no-fir 跳过 237MB 高模扫描冷杉以保持高帧率：
   node Tools/download_polyhaven_assets.mjs --no-fir
   ```
3. 使用 **Unity Hub** 打开 `UnityProject/`（推荐 **Unity 6000.7.0f1** 或兼容 Unity 6 LTS 版本，建议使用独立显卡以获得流畅 60fps 体验）。
4. 如不需要本地 MCP 插件，可从 `UnityProject/Packages/manifest.json` 移除 `com.gamelovers.mcp-unity` 一行。
5. 打开场景 `Assets/_Project/Scenes/YanmenPass_Greybox.unity`，点击顶部菜单：
   - `FrontierBastion -> 阶段三 -> 生成三层立体雁门雪关灰盒场景`
6. 按 **Play** 即可试玩：
   - 右键拖拽 360° 旋转视角，WASD/滚轮平移缩放；
   - 点击左下角实时小地图直飞任意坐标；
   - 点击右下角手绘城建图标种田/打井/建塔；
   - 点击中下 **主将骑战 [F1]** 亲临策马挥刀杀敌，按 `H` 切换纯净赏景模式。

## 重新导出 Blender 建筑（可选）

安装 Blender 4.2 LTS 后可执行：

```powershell
blender --background --python Tools/BlenderScripts/build_song_architecture_fbx.py
blender --background --python Tools/BlenderScripts/build_song_valley_landmarks_fbx.py
```
