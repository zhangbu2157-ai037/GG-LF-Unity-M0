> 2026-12-24 更新：UI Toolkit 界面已改接 Canonical 模拟（卡池/资源/备战席/仓库改造/检查器/结算统计），旧 M1 数据接口删除。

# GG-LF 原版 UI 复刻（Unity 原生 UI Toolkit）

决策（2026-12-24）：移动端未来要支持，弃 WebView 与 IMGUI 路线，
全部界面用原生 UI Toolkit 重做，战场保持 3D 模型 + 透视投影。
来源：`gg-lf-github/index.html`、`styles.css`、`src/data.js`、`src/icons.js`。

实现：`Assets/Game/ToolkitUi.cs`（界面）+ `GameBootstrap.cs`（模拟推进、
模型同步、战场标签层、命令转发）。模拟命令接口与背景投影参数未改。

## 实现选择
- 运行时代码构建：`UIDocument` + `PanelSettings` 全部代码创建，不用
  UXML/USS 资产，避免资产引用与 .meta 同步问题；样式走代码 style。
- 战场点击：UI Toolkit 全屏透明层捕获 `PointerDownEvent`，按现有透视
  投影逆换算格子；面板都在该层之上先收到事件，战场区域点击不被拦截。
  触摸与鼠标统一指针事件。
- 单位/敌人标签与血条保留 IMGUI 绘制层（只画不点）：每帧跟随投影
  坐标即时绘制；迁 Toolkit 需每帧改 transform 且元素随敌人增减，收益低。
- 卡牌库为 `ScrollView`：混合模式 16 张卡全部可滚动到达，不截断
  （保留 IMGUI 版卡牌库滚动修复的语义）。

## 移动端预留
- `PanelSettings` ScaleWithScreenSize：参考分辨率 1600×900，
  MatchWidthOrHeight、match 0.5。
- 按钮最小触控高度 44（参考分辨率单位），卡牌行高 56。
- 根容器按 `Screen.safeArea` 换算 padding（刘海/手势条占位）。
- 竖屏布局未做：当前布局按横屏设计，竖屏需另排（hero/协议卡上下堆叠、
  卡牌库改底部横滑），留待移动端立项时处理。

## 已复刻
- 开始界面：GG 品牌标、GUI 风格/显示方向（静态文案）、守备者档案 chip、
  hero「基因齿轮 草坪碎片 / GENEGEAR : LAWN FRAGMENTS」、原版描述、
  hero facts、主按钮「以X协议开始」随选中协议变文案、玩法简报、
  四张协议卡（符文字形/名称/tag/style/tagline/brief/选中边框）、
  生存协议说明、页脚。
- 对局界面：顶栏（GG 标、能量/核心/灰腐资源块、零件/E/备战席、波次、
  暂停/速度 1×2×4×8/?/返回标题）、右侧可滚动卡牌库（图标/卡名/冷却/
  费用/选中高亮）、改造齿轮区、回收重部署、左下备战席 5 槽、教练条、
  检查器（点单位）、暂停弹窗「时间冻结」、结算（✓/✕、SECTOR
  SECURED/LOST、Review 复盘可滚动、再守一次/更换起点）、玩法简报 01–08。
- 配色严格原版：bg #070A0B、panel #11171A/#171F23、line #263238、
  text #ECF0F4、dim #96A0AE、plant #5FD07A、human #62A8FF、
  third #B58CFF、chaos #F2C14E、danger #E05A4F。

## 与原版差异（未复刻/简化）
- 45° 等距菱形草坪、滚轮缩放/中键拖动/双指手势未复刻，沿用透视投影草坪。
- 卡牌分类切换、分页、小地图未复刻；卡池一列滚动（16 张，非原版 40 张）。
- 守备者多存档弹窗、继续未完成战斗、腐化协议入口/标题腐化动画未复刻。
- GUI 风格竖屏与显示方向旋转未生效（静态文案）。
- 卡牌详情浮层、信息流队列、波次 HUD/布防倒计时/提前开战未复刻；
  教练条只显示最近一条事件。
- 字体为 Unity 默认，未嵌入原版 Bahnschrift/等宽字体；符文用字形
  （◎/▣/△/◇）近似原版 SVG 线条符文。
- 音效按钮未复刻。

## 验证状态
- 模拟层 Headless 全 PASS（见交付汇报）。
- UI Toolkit 代码经 Unity API 桩编译做语法自查；未经 Unity 编辑器
  编译/运行验证的部分：PanelSettings 代码创建后的默认主题表现、
  UIDocument 与 IMGUI 标签层的叠放次序、指针事件与战场层命中、
  ScrollView 触摸滚动手感——需在编辑器 Refresh 后确认。
